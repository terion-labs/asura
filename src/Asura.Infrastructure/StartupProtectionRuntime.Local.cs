using System.Security.Cryptography;
using System.Text.Json;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.Infrastructure;

public sealed partial class StartupProtectionRuntime
{
    private ProtectionFile? ReadLocal()
    {
        try
        {
            var file = JsonSerializer.Deserialize(File.ReadAllBytes(_path), StartupProtectionJsonContext.Default.ProtectionFile);
            if (file is not { Version: 3, Iterations: Iterations, Salt.Length: 32, WrappedVaultKey.Length: 120 })
            {
                throw new InvalidDataException("The local vault header is damaged.");
            }
            return file;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            var directory = Path.GetDirectoryName(_path)!;
            if (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any(entry =>
                !Path.GetFileName(entry).StartsWith(".pending-header-", StringComparison.Ordinal)))
            {
                throw new InvalidDataException("The local vault header is missing.", error);
            }
            return null;
        }
    }

    private void WriteLocal(ProtectionFile state, bool overwrite)
    {
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = Path.Combine(directory.FullName, ".pending-header-" + Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state, StartupProtectionJsonContext.Default.ProtectionFile);
                stream.Flush(true);
            }
            File.Move(temporary, _path, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private async ValueTask<string?> OpenLocalAsync(string passphrase, bool enroll, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _openingLocalVault, 1) != 0)
        {
            return SettingsText.SecurityVaultAlreadyOpening;
        }
        try
        {
            if (enroll != NeedsEnrollment || RetryDelaySeconds > 0)
            {
                return SettingsText.SecurityVaultLocked;
            }
            if (enroll && passphrase.Trim().Length < IStartupProtection.MinimumLocalVaultPassphraseLength)
            {
                return SettingsText.SecurityPassphraseTooShort(IStartupProtection.MinimumLocalVaultPassphraseLength);
            }

            var error = await Task.Run(() => VerifyLocalPassphrase(passphrase), cancellationToken).ConfigureAwait(false);
            if (error is not null)
            {
                return error;
            }

            if (!_localReady && _encryption is not null)
            {
                await _encryption.InitializeAsync(false, cancellationToken).ConfigureAwait(false);
                if (_encryption.StartupError is { } startupError)
                {
                    return startupError;
                }
            }
            lock (_gate)
            {
                _localReady = true;
                _locked = false;
            }
            return null;
        }
        finally
        {
            Volatile.Write(ref _openingLocalVault, 0);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private string? VerifyLocalPassphrase(string passphrase)
    {
        lock (_gate)
        {
            var state = _state;
            var salt = state is null ? RandomNumberGenerator.GetBytes(16) : Convert.FromHexString(state.Salt);
            var wrappingKey = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA512, 32);
            byte[]? masterKey = null;
            try
            {
                using var cipher = new AesGcm(wrappingKey, 16);
                if (state is null)
                {
                    masterKey = RandomNumberGenerator.GetBytes(32);
                    var wrapped = LocalVaultKey.Seal(cipher, masterKey, "Asura local vault v1"u8);
                    state = new ProtectionFile(3, Convert.ToHexStringLower(salt), Iterations, string.Empty,
                        300, 0, null, WrappedVaultKey: Convert.ToHexStringLower(wrapped));
                    WriteLocal(state, overwrite: false);
                    _state = state;
                }
                else
                {
                    try
                    {
                        masterKey = LocalVaultKey.Unseal(cipher, Convert.FromHexString(state.WrappedVaultKey!), "Asura local vault v1"u8);
                    }
                    catch (AuthenticationTagMismatchException)
                    {
                        RecordMiss(state);
                        return SettingsText.SecurityPassphraseRefused;
                    }
                    if (state.FailedAttempts != 0)
                    {
                        var reset = state with { FailedAttempts = 0, RetryAfterUtc = null };
                        WriteLocal(reset, overwrite: true);
                        _state = reset;
                    }
                }
                _localKey!.Open(masterKey);
                return null;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(wrappingKey);
                if (masterKey is not null)
                {
                    CryptographicOperations.ZeroMemory(masterKey);
                }
            }
        }
    }
}
