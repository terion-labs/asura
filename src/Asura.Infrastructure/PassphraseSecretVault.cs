using System.Security.Cryptography;
using System.Text;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.Infrastructure;

/// <summary>The passphrase opens a random profile key. Its two file vaults share the key
/// and authenticate their directory and filename with each encrypted record.</summary>
public sealed class LocalVaultKey : IDisposable
{
    public const string DirectoryName = "local-vault";
    private readonly object _gate = new();
    private AesGcm? _cipher;

    internal bool IsUnlocked
    {
        get { lock (_gate) { return _cipher is not null; } }
    }

    internal void Open(byte[] key)
    {
        lock (_gate)
        {
            _cipher ??= new AesGcm(key, 16);
        }
    }

    internal byte[] Transform(bool encrypt, byte[] value, byte[] context)
    {
        lock (_gate)
        {
            var cipher = _cipher ?? throw new CryptographicException("The local vault is locked.");
            return encrypt ? Seal(cipher, value, context) : Unseal(cipher, value, context);
        }
    }

    internal static byte[] Seal(AesGcm cipher, byte[] value, ReadOnlySpan<byte> context)
    {
        var envelope = new byte[28 + value.Length];
        RandomNumberGenerator.Fill(envelope.AsSpan(0, 12));
        cipher.Encrypt(envelope.AsSpan(0, 12), value, envelope.AsSpan(28), envelope.AsSpan(12, 16), context);
        return envelope;
    }

    internal static byte[] Unseal(AesGcm cipher, byte[] envelope, ReadOnlySpan<byte> context)
    {
        if (envelope.Length < 28)
        {
            throw new CryptographicException("Incomplete local vault record.");
        }

        var value = new byte[envelope.Length - 28];
        cipher.Decrypt(envelope.AsSpan(0, 12), envelope.AsSpan(28), envelope.AsSpan(12, 16), value, context);
        return value;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _cipher?.Dispose();
            _cipher = null;
        }
    }
}

public sealed class PassphraseSecretVault(string directory, LocalVaultKey key, ISecretAccessPolicy? policy = null)
    : FileSecretVault(directory, policy)
{
    internal LocalVaultKey Key { get; } = key;

    public override SecretVaultAvailability Availability { get; } = new(
        SecretVaultAvailabilityState.Available, SecretVaultPersistenceKind.PassphraseProtectedPersistent,
        SecretVaultCapabilities.All, "local-vault", "passphrase_protected", SettingsText.VaultPassphraseStatus);

    private protected override bool IsUnlocked => Key.IsUnlocked;

    // The entire record, including scope and label, is encrypted before the temporary file is written.
    private protected override byte[] ProtectValue(byte[] value) => [.. value];
    private protected override byte[] UnprotectValue(byte[] value) => [.. value];

    private protected override byte[] EncodeRecord(string path, byte[] bytes) => Key.Transform(true, bytes, Context(path));
    private protected override byte[] DecodeRecord(string path, byte[] bytes) => Key.Transform(false, bytes, Context(path));

    private static byte[] Context(string path) =>
        Encoding.UTF8.GetBytes(Path.GetFileName(Path.GetDirectoryName(path)) + "/" + Path.GetFileName(path));
}
