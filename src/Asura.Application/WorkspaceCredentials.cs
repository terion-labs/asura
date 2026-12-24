using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Asura.Core;

namespace Asura.Application;

/// <summary>A web origin or a specific saved PostgreSQL login. No page path, query or connection string.</summary>
public sealed record CredentialDestination(string Authority, string? Profile = null, string? Database = null, string? Username = null)
{
    public static CredentialDestination? Website(string? address)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) || uri.UserInfo.Length != 0 || uri.Host.Length == 0)
        {
            return null;
        }

        var origin = new UriBuilder(Uri.UriSchemeHttps, uri.IdnHost, uri.Port).Uri;
        return new(origin.GetLeftPart(UriPartial.Authority));
    }

    public override string ToString() => "[credential destination]";
}

public sealed record CredentialStore(SecretRef Id, WorkspaceId? Owner, string Name,
    CredentialFieldProvider? Provider, string Source, bool IsImplicit = false)
{
    public override string ToString() => "[credential store]";
}

public sealed record CredentialRegistration(
    string Label, CredentialDestination Destination, CredentialFieldProvider? Provider, string Source, string Entry,
    SecretRef? StoreId = null, string Username = "", string Notes = "", bool HasOneTimeCode = false, bool Favorite = false)
{
    // Opaque versions address separately protected values. Empty means the original v1 password ID.
    [JsonInclude] internal Guid PasswordVersion { get; init; }
    [JsonInclude] internal Guid CodeVersion { get; init; }
    [JsonInclude] internal Guid Revision { get; init; }

    public override string ToString() => "[credential registration]";
}

public sealed record WorkspaceCredential(SecretRef Id, WorkspaceId? Owner, CredentialRegistration Registration)
{
    internal CredentialConnectionLink? Preference { get; init; }

    public override string ToString() => "[workspace credential]";
}

/// <summary>
/// Registrations and named stores live in their own platform vault. Passwords and
/// setup keys use a second vault, so listing cannot resolve either field. Every
/// change invalidates the previous selection, even a password-only change.
/// </summary>
public sealed partial class WorkspaceCredentials(ISecretVault vault, ICredentialFieldReader reader,
    IBiometricAuthenticator? biometrics = null, ISecretVault? passwords = null, TimeProvider? timeProvider = null,
    IDefinitionCatalog? definitions = null, IPostgresCredentialTest? postgres = null) : IDisposable
{
    private const string RegistrationLabel = "asura-registration-v1";
    private const string PasswordLabel = "asura-password-v1";
    private const string CodeLabel = "asura-code-v1";
    private const string StoreLabel = "asura-store-v1";
    private readonly SemaphoreSlim _changes = new(1, 1);
    private readonly Lock _state = new();
    private CancellationTokenSource? _session = new();
    private long _generation;
    private bool _disposed;

    public event EventHandler? Locked;

    private ISecretVault Passwords => passwords ?? vault;
    public bool CanPersist => vault.Availability.CanPersist && Passwords.Availability.CanPersist;
    public bool IsAvailable(CredentialFieldProvider provider) => reader.IsAvailable(provider);
    public bool IsLocked => Volatile.Read(ref _session) is null;

    public void Lock()
    {
        CancellationTokenSource? previous;
        lock (_state)
        {
            _generation++;
            foreach (var entry in _quickSessions.Values)
            {
                entry.Dispose();
            }
            _quickSessions.Clear();
            previous = _session;
            _session = null;
        }

        if (previous is not null)
        {
            previous.Cancel();
            previous.Dispose();
            Locked?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task<bool> UnlockAsync(CancellationToken cancellationToken)
    {
        var generation = Volatile.Read(ref _generation);
        if (!IsLocked)
        {
            return !cancellationToken.IsCancellationRequested;
        }

        if (cancellationToken.IsCancellationRequested || !await ApproveAsync(cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        lock (_state)
        {
            if (_disposed || _generation != generation || cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            _session ??= new CancellationTokenSource();
            return true;
        }
    }

    private CancellationTokenSource Session(CancellationToken token)
    {
        lock (_state)
        {
            return CancellationTokenSource.CreateLinkedTokenSource(token, _session?.Token ?? new CancellationToken(true));
        }
    }

    private async Task<bool> ApproveAsync(CancellationToken token) =>
        biometrics is not { IsAvailable: true } || await biometrics.AuthenticateAsync(
            Core.Vocabulary.WorkspacesText.EditorCredentialsHeading, token).ConfigureAwait(false);

    /// <summary>Checks a typed setup key before it leaves its field. A failed save would otherwise lose it.</summary>
    public static bool IsSetupKey(SecretMaterial setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        using var seed = LocalOneTimeCode.Decode(setup);
        return seed is not null;
    }

    public bool IsValid(CredentialRegistration item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ValidText(item.Label, 120)
            && (item.Username is { Length: 0 } || ValidText(item.Username, 512))
            && item.Notes is { Length: <= 4096 } && !item.Notes.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')
                || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
            && item.Destination is { } target && ValidText(target.Authority, 512)
            && (target.Profile is null
                ? CredentialDestination.Website(target.Authority) == target
                : ValidText(target.Profile, 256) && ValidText(target.Database, 256) && ValidText(target.Username, 256)
                    && (item.Username.Length == 0 || string.Equals(item.Username, target.Username, StringComparison.Ordinal)))
            && (item.Provider != CredentialFieldProvider.KeePassBrowser || target.Profile is null && item.StoreId.HasValue)
            && (!item.HasOneTimeCode || item.Provider is null && target.Profile is null)
            && (item.Provider is { } provider
                ? Enum.IsDefined(provider) && ValidText(item.Source, 2048) && ValidText(item.Entry, 1024)
                    && reader.CanRead(new(provider, CredentialFieldKind.Password, item.Source, item.Entry))
                : item.Source is { Length: 0 } && item.Entry is { Length: 0 });
    }

    public async Task<Uri?> BitwardenLinkAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        using var session = Session(cancellationToken);
        var item = selected.Registration;
        return item.Provider == CredentialFieldProvider.Bitwarden
            && await CurrentForUseAsync(workspace, selected, session.Token).ConfigureAwait(false)
            && !session.IsCancellationRequested ? BitwardenItemLink.Create(item.Source, item.Entry) : null;
    }

    /// <summary>Call after the user reviews this field and destination. The caller owns the returned buffer.</summary>
    public async Task<SecretMaterial?> ReadAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CredentialDestination target, CredentialFieldKind field, SecretMaterial? unlock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        using var session = Session(cancellationToken);
        var token = session.Token;
        var item = selected.Registration;
        if (target != item.Destination || !Enum.IsDefined(field)
            || target.Profile is not null && field != CredentialFieldKind.Password
            || field == CredentialFieldKind.OneTimeCode && item.Provider is null && !item.HasOneTimeCode
            || !await CurrentFieldAsync(workspace, selected, token).ConfigureAwait(false))
        {
            return null;
        }

        SecretMaterial? result = null;
        try
        {
            if (field == CredentialFieldKind.Username)
            {
                result = item.Username.Length == 0 ? null : SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(item.Username));
            }
            else if (item.Provider == CredentialFieldProvider.Bitwarden && !BitwardenAccount.TryParse(item.Source, out _, out _))
            {
                // Only pre-connection web links use manual input. Never treat an unlock or session as a field.
                result = unlock?.Clone();
            }
            else if (item.Provider == CredentialFieldProvider.KeePassBrowser && item.StoreId is { } storeId)
            {
                using var association = await PairingAsync(storeId, selected.Owner, token).ConfigureAwait(false);
                if (association is not null && await CurrentFieldAsync(workspace, selected, token).ConfigureAwait(false))
                {
                    result = await reader.ReadAsync(new(CredentialFieldProvider.KeePassBrowser, field, item.Source, item.Entry)
                    { Origin = target.Authority }, association, token).ConfigureAwait(false);
                }
            }
            else if (item.Provider is { } provider)
            {
                var request = new CredentialFieldRequest(provider, field, item.Source, item.Entry)
                {
                    Origin = provider == CredentialFieldProvider.Bitwarden && target.Profile is null ? target.Authority : null,
                };
                result = await reader.ReadAsync(request, unlock, token)
                    .ConfigureAwait(false);
            }
            else if (await ApproveAsync(token).ConfigureAwait(false)
                && await CurrentFieldAsync(workspace, selected, token).ConfigureAwait(false))
            {
                var scope = Scope(selected.Owner);
                var id = field == CredentialFieldKind.Password ? PasswordId(selected) : CodeId(selected);
                if (await Passwords.ResolveAsync(new(id, scope, Purpose(scope)), token).ConfigureAwait(false)
                    is SecretVaultResult<SecretMaterial>.Success value)
                {
                    if (field == CredentialFieldKind.OneTimeCode)
                    {
                        using var seed = value.Value;
                        result = LocalOneTimeCode.Generate(seed, (timeProvider ?? TimeProvider.System).GetUtcNow());
                    }
                    else
                    {
                        result = value.Value;
                    }
                }
            }

            if (result is null || !await CurrentFieldAsync(workspace, selected, token).ConfigureAwait(false))
            {
                return null;
            }

            var owned = result;
            result = null;
            return owned;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            result?.Dispose();
        }
    }

    public void Dispose()
    {
        lock (_state)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        Lock();
        _changes.Dispose();
        _biometricChanges.Dispose();
        if (!ReferenceEquals(vault, passwords))
        {
            passwords?.Dispose();
        }

        vault.Dispose();
    }

    private static bool ValidText(string? value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit
            && !value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

    private static SecretScope Scope(WorkspaceId? owner) =>
        new(SecretScopeKind.CredentialStore, owner is { } id ? "workspace/" + id.Value : "global");

    private static SecretUsePurpose Purpose(SecretScope scope) =>
        new(SecretUseKind.CredentialStore, scope.OwnerId!);

    private static SecretRef PasswordId(WorkspaceCredential item) =>
        new("password-" + item.Id.Value + Suffix(item.Registration.PasswordVersion));

    private static SecretRef CodeId(WorkspaceCredential item) =>
        new("code-" + item.Id.Value + Suffix(item.Registration.CodeVersion));

    private static string Suffix(Guid version) => version == Guid.Empty ? string.Empty : "-" + version.ToString("N");

    [JsonSerializable(typeof(CredentialRegistration))]
    [JsonSerializable(typeof(CredentialStore))]
    [JsonSerializable(typeof(CredentialConnectionLink))]
    private sealed partial class CredentialJsonContext : JsonSerializerContext;
}
