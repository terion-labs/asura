using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Unicode;
using Asura.Application;

namespace Asura.Infrastructure;

/// <summary>
/// Discovery returns picker metadata only. Secret reads require a separate,
/// explicitly selected field. CLI prompts and errors stay out of diagnostics.
/// </summary>
public sealed partial class CredentialFieldReader : ICredentialFieldReader, ICredentialDirectory
{
    private const int OnePasswordIdLength = 26;
    private const int MaxUnlockLength = 4096;
    private const long MaxDatabaseLength = 128 * 1024 * 1024;
    private readonly Func<CredentialFieldProvider, string?> _findExecutable;
    private readonly TimeSpan _timeout;

    public CredentialFieldReader()
        : this(CredentialTool.Find, TimeSpan.FromSeconds(60))
    {
    }

    internal CredentialFieldReader(Func<CredentialFieldProvider, string?> findExecutable, TimeSpan timeout)
    {
        _findExecutable = findExecutable;
        _timeout = timeout;
    }

    public bool IsInstalled(CredentialFieldProvider provider) => _findExecutable(provider) is not null;

    public bool IsAvailable(CredentialFieldProvider provider) =>
        provider == CredentialFieldProvider.Bitwarden || IsInstalled(provider);

    public bool CanRead(CredentialFieldRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Field is not (CredentialFieldKind.Password or CredentialFieldKind.OneTimeCode)
            || string.IsNullOrWhiteSpace(request.Source)
            || string.IsNullOrWhiteSpace(request.Entry))
        {
            return false;
        }

        return request.Provider switch
        {
            CredentialFieldProvider.OnePassword =>
                IsId(request.Source)
                && request.Entry.Length == (2 * OnePasswordIdLength) + 1
                && request.Entry[OnePasswordIdLength] == '/'
                && IsId(request.Entry.AsSpan(0, OnePasswordIdLength))
                && IsId(request.Entry.AsSpan(OnePasswordIdLength + 1)),
            CredentialFieldProvider.KeePassXc =>
                IsDatabasePath(request.Source) && IsEntryPath(request.Entry),
            CredentialFieldProvider.KeePassBrowser =>
                IsBrowserSource(request.Source) && IsBrowserEntry(request.Entry)
                && (request.Origin is null || IsExactOrigin(request.Origin)),
            CredentialFieldProvider.Bitwarden =>
                BitwardenItemLink.Create(request.Source, request.Entry) is not null
                || (BitwardenAccount.TryParse(request.Source, out _, out _)
                    && request.Entry.Length == 36 && Guid.TryParseExact(request.Entry, "D", out var item)
                    && item != Guid.Empty),
            _ => false,
        };
    }

    public async ValueTask<SecretMaterial?> ReadAsync(
        CredentialFieldRequest request,
        SecretMaterial? unlock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(request))
        {
            return null;
        }

        byte[] input = [];
        try
        {
            if (request.Provider == CredentialFieldProvider.KeePassBrowser)
            {
                return unlock is not null && IsExactOrigin(request.Origin)
                    ? await ReadBrowserAsync(request, unlock, cancellationToken).ConfigureAwait(false)
                    : null;
            }

            if (request.Provider == CredentialFieldProvider.Bitwarden)
            {
                // Unpinned web-vault links remain browser handoffs, even when a
                // Bitwarden session for another account happens to be open.
                return unlock is not null && BitwardenAccount.TryParse(request.Source, out _, out _)
                    ? await ReadBitwardenAsync(request, unlock, cancellationToken).ConfigureAwait(false)
                    : null;
            }

            if ((request.Provider == CredentialFieldProvider.KeePassXc) != (unlock is not null)
                || _findExecutable(request.Provider) is not { } executable
                || unlock is not null && !TryDatabaseInput(request.Source, unlock, out input))
            {
                return null;
            }

            var start = CreateStartInfo(executable, request);
            return await CredentialTool.ReadAsync(start, request, input, _timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (IsToolFailure(error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    private static bool IsToolFailure(Exception error) =>
        error is IOException or Win32Exception or UnauthorizedAccessException or JsonException
            or InvalidOperationException or OperationCanceledException or ArgumentException or NotSupportedException
            or CryptographicException or InvalidDataException or FormatException or KeyNotFoundException;

    private static bool TryDatabaseInput(string source, SecretMaterial unlock, out byte[] input)
    {
        input = [];
        var database = new FileInfo(source);
        if (!database.Exists || database.Length is <= 0 or > MaxDatabaseLength
            || database.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || unlock.Length > MaxUnlockLength)
        {
            return false;
        }

        input = new byte[unlock.Length + 1];
        unlock.CopyTo(input);
        input[^1] = (byte)'\n';
        return IsSingleLine(input.AsSpan(0, input.Length - 1));
    }

    internal static bool IsSingleLine(ReadOnlySpan<byte> value) =>
        !value.IsEmpty && Utf8.IsValid(value) && !value.ContainsAny((byte)0, (byte)'\r', (byte)'\n');

    private static bool IsId(ReadOnlySpan<char> value)
    {
        if (value.Length != OnePasswordIdLength)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDatabasePath(string path) =>
        path.Length <= 4096
        && Path.IsPathFullyQualified(path)
        && !path.StartsWith("//", StringComparison.Ordinal)
        && !path.StartsWith(@"\\", StringComparison.Ordinal)
        && !path.Any(char.IsControl)
        && path.EndsWith(".kdbx", StringComparison.OrdinalIgnoreCase)
        && !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(component => component is "." or "..")
        && (!OperatingSystem.IsWindows() || !path.AsSpan(2).Contains(':'));

    private static bool IsEntryPath(string path) =>
        path.Length <= 1024
        && path[0] != '-'
        && !path.Contains('\\')
        && !path.Any(char.IsControl)
        && (path[0] == '/' ? path[1..] : path).Split('/').All(component =>
            !string.IsNullOrWhiteSpace(component) && component is not ("." or ".."));

    internal static ProcessStartInfo CreateStartInfo(string executable)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // Discard inherited provider sessions, config overrides, plugin and loader
        // paths. Preserve just the host's profile and desktop integration variables.
        start.Environment.Clear();
        foreach (var name in new[] { "HOME", "USER", "USERNAME", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "SystemRoot", "XDG_RUNTIME_DIR", "LANG" })
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                start.Environment[name] = value;
            }
        }

        return start;
    }

    private static ProcessStartInfo OnePasswordStartInfo(string executable)
    {
        var start = CreateStartInfo(executable);
        start.Environment["OP_BIOMETRIC_UNLOCK_ENABLED"] = "true";
        start.Environment["OP_CACHE"] = "false";
        return start;
    }

    internal static ProcessStartInfo CreateStartInfo(string executable, CredentialFieldRequest request)
    {
        var password = request.Field == CredentialFieldKind.Password;
        ProcessStartInfo start;
        string[] arguments;
        if (request.Provider == CredentialFieldProvider.OnePassword)
        {
            start = OnePasswordStartInfo(executable);
            arguments = password
                ? ["read", "--account", request.Source, "--no-newline", $"op://{request.Entry}/password"]
                : ["item", "get", request.Entry[(OnePasswordIdLength + 1)..], "--account", request.Source,
                    "--vault", request.Entry[..OnePasswordIdLength], "--otp"];
        }
        else if (request.Provider == CredentialFieldProvider.KeePassXc)
        {
            start = CreateStartInfo(executable);
            arguments = password
                ? ["show", "--quiet", "--attributes", "Password", request.Source, request.Entry]
                : ["show", "--quiet", "--totp", request.Source, request.Entry];
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }
}
