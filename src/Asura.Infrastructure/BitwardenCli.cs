using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Asura.Application;
using static Asura.Application.CredentialDiscoveryStatus;

namespace Asura.Infrastructure;

/// <summary>
/// One encrypted CLI profile per Asura profile and hosted region. The profile's
/// active account is verified before every lookup. A session belongs to the
/// caller and is supplied only to individual child processes.
/// </summary>
internal sealed partial class BitwardenCli(string executable, string dataDirectory, TimeSpan timeout)
{
    private const string PasswordVariable = "ASURA_BW_PASSWORD";
    private const string SessionVariable = "BW_SESSION";

    internal async Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock,
        SecretMaterial? code, SecretMaterial? session, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var pinned = BitwardenAccount.TryParse(search.Source, out var server, out _);
        if (!pinned)
        {
            server = search.Source;
        }

        if (server is not (BitwardenAccount.UnitedStates or BitwardenAccount.Europe)
            || search.Refresh && (!pinned || session is null)
            || search.Browse && (!pinned || search.Query.Length != 0 || search.ByUrl || search.Email.Length != 0)
            || !ValidQuery(search) || (session is not null && (!pinned || unlock is not null || code is not null))
            || (search.Email.Length > 0 && !ValidEmail(search.Email)))
        {
            return new(Unavailable, []);
        }

        var directory = ProfileDirectory(server);
        using var lease = OpenProfile(directory);
        var status = await StatusAsync(directory, session, token).ConfigureAwait(false);
        if (status is null)
        {
            return new(Unavailable, []);
        }

        if (status is { State: "unauthenticated", Server: null } && session is null)
        {
            // A fresh profile has no serverUrl. Configure even the default US
            // region explicitly, then check the CLI's persisted choice.
            if (!await RunAsync(directory, ["config", "server", server], null, token).ConfigureAwait(false))
            {
                return new(Unavailable, []);
            }

            status = await StatusAsync(directory, null, token).ConfigureAwait(false);
        }

        if (status is null || !string.Equals(status.Server, server, StringComparison.Ordinal))
        {
            return new(AccountChanged, []);
        }

        if (status.State is not "unauthenticated" && !Matches(status, search, pinned))
        {
            return new(AccountChanged, []);
        }

        if (session is not null)
        {
            if (status.State is not "unlocked")
            {
                return new(SignInRequired, []);
            }
            if (search.Refresh && !await RunAsync(directory, ["sync"], session, token).ConfigureAwait(false))
            {
                return new(Unavailable, []);
            }
            return await SearchAsync(directory, search, search.Source, session, token).ConfigureAwait(false);
        }

        var login = status.State is "unauthenticated";
        if (unlock is null || (login && search.Email.Length == 0))
        {
            return new(SignInRequired, []);
        }

        if (unlock.Length > 4096 || code is { Length: < 6 or > 8 })
        {
            return new(UnlockFailed, []);
        }

        var auth = await AuthenticateAsync(directory, login ? search.Email : null, unlock, code,
            search.RequestCode, token).ConfigureAwait(false);
        using var access = auth.Session;
        if (access is null)
        {
            return new(auth.Status, []);
        }

        status = await StatusAsync(directory, access, token).ConfigureAwait(false);
        if (status is not { State: "unlocked", Account: { } source })
        {
            return new(UnlockFailed, []);
        }

        if (!string.Equals(status.Server, server, StringComparison.Ordinal) || !Matches(status, search, pinned))
        {
            return new(AccountChanged, []);
        }

        // Login performs an initial sync. A later unlock can otherwise expose
        // deleted items or outdated reprompt policies from the encrypted cache.
        if (!login && !await RunAsync(directory, ["sync"], access, token).ConfigureAwait(false))
        {
            return new(Unavailable, []);
        }

        return await SearchAsync(directory, search, source, access, token).ConfigureAwait(false);
    }

    internal async Task<bool> SignOutAsync(string source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Removing a pinned account can only sign out that account. A separate
        // confirmed reset during enrollment can name the hosted region alone.
        var pinned = BitwardenAccount.TryParse(source, out var server, out _);
        if (!pinned)
        {
            if (source is not (BitwardenAccount.UnitedStates or BitwardenAccount.Europe))
            {
                return false;
            }

            server = source;
        }

        var directory = ProfileDirectory(server);
        using var lease = OpenProfile(directory);
        var status = await StatusAsync(directory, null, token).ConfigureAwait(false);
        if (status is { State: "unauthenticated" })
        {
            return status.Server is null || string.Equals(status.Server, server, StringComparison.Ordinal);
        }

        if (status?.Account is null || !string.Equals(status.Server, server, StringComparison.Ordinal)
            || (pinned && !string.Equals(status.Account, source, StringComparison.Ordinal))
            || !await RunAsync(directory, ["logout"], null, token).ConfigureAwait(false))
        {
            return false;
        }

        status = await StatusAsync(directory, null, token).ConfigureAwait(false);
        return status is { State: "unauthenticated" }
            && (status.Server is null || string.Equals(status.Server, server, StringComparison.Ordinal));
    }

    internal async ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial session, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (request.Provider != CredentialFieldProvider.Bitwarden
            || request.Field is not (CredentialFieldKind.Password or CredentialFieldKind.OneTimeCode)
            || !BitwardenAccount.TryParse(request.Source, out var server, out _)
            || !IsItemId(request.Entry))
        {
            return null;
        }

        var directory = ProfileDirectory(server);
        using var lease = OpenProfile(directory);
        var status = await StatusAsync(directory, session, token).ConfigureAwait(false);
        if (status is not { State: "unlocked" } || !string.Equals(status.Account, request.Source, StringComparison.Ordinal))
        {
            return null;
        }

        // The field commands alone do not report reprompt status. Recheck the
        // exact item immediately before requesting an approved field.
        var verified = await ExecuteAsync(directory, ["get", "item", request.Entry], session, 256 * 1024,
            bytes => VerifyItem(bytes, request), token).ConfigureAwait(false);
        if (verified is null)
        {
            return null;
        }

        var field = request.Field == CredentialFieldKind.Password ? "password" : "totp";
        return await ExecuteAsync(directory, ["get", field, request.Entry], session, 16 * 1024 + 2,
            bytes => CredentialTool.ReadField(request, bytes.Span), token).ConfigureAwait(false);
    }

    private static bool Matches(Status status, CredentialSearch search, bool pinned) =>
        status.Account is not null && (!pinned || string.Equals(search.Source, status.Account, StringComparison.Ordinal))
        && (search.Email.Length == 0 || string.Equals(status.Email, search.Email, StringComparison.OrdinalIgnoreCase));

    private static bool ValidEmail(string value) =>
        value.Length <= 320 && value[0] != '-' && value.IndexOf('@') is > 0 && !value.Any(char.IsControl)
        && !value.Any(char.IsWhiteSpace);

    private static bool ValidQuery(CredentialSearch search) =>
        search.Provider == CredentialFieldProvider.Bitwarden && search.Query.Length <= 512
        && (search.Query.Length == 0 || (!string.IsNullOrWhiteSpace(search.Query)
            && search.Query[0] != '-' && !search.Query.Any(char.IsControl)))
        && (!search.ByUrl || string.Equals(CredentialDestination.Website(search.Query)?.Authority, search.Query, StringComparison.Ordinal));

    private async Task<CredentialDiscovery> SearchAsync(string directory, CredentialSearch search, string source,
        SecretMaterial session, CancellationToken token)
    {
        if (!search.Browse && search.Query.Length == 0)
        {
            return new(Success, [], source, session.Clone());
        }

        // The official CLI returns full items even when listing. Keep the output
        // bounded, decode only login descriptors and clear the buffer on return.
        string[] args = search.Browse ? ["list", "items"] : ["list", "items", search.ByUrl ? "--url" : "--search", search.Query];
        var entries = await ExecuteAsync(directory, args, session, (search.Browse ? 32 : 2) * 1024 * 1024,
            bytes => ReadCandidates(bytes, search.ByUrl ? search.Query : null, search.Browse), token).ConfigureAwait(false);
        return entries is null ? new(Unavailable, []) : new(Success, entries, source, session.Clone());
    }

    private Task<Status?> StatusAsync(string directory, SecretMaterial? session, CancellationToken token) =>
        ExecuteAsync(directory, ["status"], session, 8192, ReadStatus, token);

    private async Task<bool> RunAsync(string directory, string[] args, SecretMaterial? session, CancellationToken token) =>
        await ExecuteAsync(directory, args, session, 4096, static _ => string.Empty, token).ConfigureAwait(false) is not null;

    private async Task<T?> ExecuteAsync<T>(string directory, string[] args, SecretMaterial? session, int maxOutputLength,
        Func<ReadOnlyMemory<byte>, T?> decode, CancellationToken token) where T : class
    {
        var start = CreateStartInfo(directory, args);
        try
        {
            if (session is not null && !SetChildSecret(start, SessionVariable, session))
            {
                return null;
            }

            return await CredentialTool.ExecuteAsync(start, default, timeout, maxOutputLength, decode, token).ConfigureAwait(false);
        }
        finally
        {
            start.Environment.Remove(SessionVariable);
        }
    }

    private string ProfileDirectory(string server) =>
        Path.Combine(dataDirectory, "bitwarden-cli", server is BitwardenAccount.Europe ? "eu" : "us");

    private static FileStream OpenProfile(string directory)
    {
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException(nameof(directory));
        }

        const UnixFileMode userOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        var profile = OperatingSystem.IsWindows() ? Directory.CreateDirectory(directory) : Directory.CreateDirectory(directory, userOnly);
        if (profile.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || profile.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || (!OperatingSystem.IsWindows() && (profile.UnixFileMode & ~userOnly) != 0))
        {
            throw new UnauthorizedAccessException();
        }

        // Hold through status, login and the actual lookup, also across windows
        // or separate Asura processes sharing this profile.
        return File.Open(Path.Combine(directory, ".asura-lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private ProcessStartInfo CreateStartInfo(string directory, string[] args)
    {
        var start = CredentialFieldReader.CreateStartInfo(executable);
        start.WorkingDirectory = directory;
        foreach (var name in new[] { "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA", "BITWARDENCLI_APPDATA_DIR" })
        {
            start.Environment[name] = directory;
        }

        start.Environment["NO_COLOR"] = "1";
        start.Environment["BW_NOINTERACTION"] = args[0] is "login" ? "false" : "true";
        foreach (var argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    private static bool SetChildSecret(ProcessStartInfo start, string variable, SecretMaterial secret)
    {
        var bytes = SecretVaultBuffers.Copy(secret);
        try
        {
            if (variable is SessionVariable ? !IsSession(bytes) : !CredentialFieldReader.IsSingleLine(bytes))
            {
                return false;
            }

            // The process API requires a string. Never mutate Asura's own
            // environment or put the password or session in command arguments.
            start.Environment[variable] = Encoding.UTF8.GetString(bytes);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
