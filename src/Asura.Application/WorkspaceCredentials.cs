using System.Security.Cryptography;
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

public sealed record CredentialRegistration(
    string Label, CredentialDestination Destination, CredentialFieldProvider? Provider, string Source, string Entry)
{
    public override string ToString() => "[credential registration]";
}

public sealed record WorkspaceCredential(SecretRef Id, WorkspaceId? Owner, CredentialRegistration Registration)
{
    public override string ToString() => "[workspace credential]";
}

/// <summary>
/// A dedicated platform vault namespace. An encrypted registration contains an exact destination
/// and either a manager locator or a link to a separate password. Listing never opens passwords.
/// IDs are immutable. A replacement is a new enrollment, so old selections cannot follow it.
/// </summary>
public sealed partial class WorkspaceCredentials(ISecretVault vault, ICredentialFieldReader reader,
    IBiometricAuthenticator? biometrics = null, ISecretVault? passwords = null) : IDisposable
{
    private static readonly string RegistrationLabel = "asura-registration-v1";
    private static readonly string PasswordLabel = "asura-password-v1";

    public bool IsAvailable(CredentialFieldProvider provider) => reader.IsAvailable(provider);
    private ISecretVault Passwords => passwords ?? vault;
    public bool CanPersist => vault.Availability.CanPersist && Passwords.Availability.CanPersist;

    public bool IsValid(CredentialRegistration item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ValidText(item.Label, 120)
            && item.Destination is { } target && ValidText(target.Authority, 512)
            && (target.Profile is null
                ? CredentialDestination.Website(target.Authority) == target
                : ValidText(target.Profile, 256) && ValidText(target.Database, 256) && ValidText(target.Username, 256))
            && (item.Provider is { } provider
                ? ValidText(item.Source, 2048) && ValidText(item.Entry, 1024)
                    && reader.CanRead(new(provider, CredentialFieldKind.Password, item.Source, item.Entry))
                : item.Source is { Length: 0 } && item.Entry is { Length: 0 });
    }

    public async Task<IReadOnlyList<WorkspaceCredential>?> ListAsync(WorkspaceId? workspace, CancellationToken cancellationToken)
    {
        var entries = new List<WorkspaceCredential>();
        if (workspace.HasValue && !await AppendAsync(workspace, entries, cancellationToken).ConfigureAwait(false)
            || !await AppendAsync(null, entries, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return entries;
    }

    public async Task<bool> AddAsync(WorkspaceId? workspace, bool global, CredentialRegistration item,
        SecretMaterial? password, CancellationToken cancellationToken)
    {
        if (!IsValid(item) || !global && workspace is null || (item.Provider is null) != (password is not null))
        {
            return false;
        }

        var scope = Scope(global ? null : workspace);
        var id = SecretRef.New();
        var purpose = Purpose(scope);
        using var metadata = SecretMaterial.TakeOwnership(JsonSerializer.SerializeToUtf8Bytes(item,
            CredentialJsonContext.Default.CredentialRegistration));
        if (password is not null && !await CreateAsync(Passwords,
            new(PasswordId(id), PasswordLabel, SecretKind.Password, scope, purpose), password, cancellationToken)
            .ConfigureAwait(false))
        {
            return false;
        }

        var saved = false;
        try
        {
            saved = await CreateAsync(vault, new(id, RegistrationLabel, SecretKind.Other, scope, purpose),
                metadata, cancellationToken).ConfigureAwait(false);
            return saved;
        }
        finally
        {
            if (!saved && password is not null)
            {
                _ = await Passwords.DeleteAsync(new(PasswordId(id), scope, purpose), CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static async Task<bool> CreateAsync(ISecretVault store, CreateSecretRequest request, SecretMaterial material,
        CancellationToken cancellationToken)
    {
        var result = await store.CreateAsync(request, material, cancellationToken).ConfigureAwait(false);
        if (result is SecretVaultResult<SecretMetadata>.Failure { Error.Code: SecretVaultErrorCode.AuditPersistenceFailure })
        {
            // The final audit write can fail after the platform accepted the new entry.
            _ = await store.DeleteAsync(new(request.Reference, request.Scope, request.Purpose), CancellationToken.None)
                .ConfigureAwait(false);
        }

        return result is SecretVaultResult<SecretMetadata>.Success;
    }

    public async Task<bool> RemoveAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (!await CurrentAsync(workspace, selected, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var scope = Scope(selected.Owner);
        var purpose = Purpose(scope);
        if (selected.Registration.Provider is null && await Passwords.DeleteAsync(
            new(PasswordId(selected.Id), scope, purpose), cancellationToken).ConfigureAwait(false)
            is not (SecretVaultResult<Unit>.Success or SecretVaultResult<Unit>.Failure { Error.Code: SecretVaultErrorCode.NotFound }))
        {
            return false;
        }

        return await vault.DeleteAsync(new(selected.Id, scope, purpose), CancellationToken.None)
            .ConfigureAwait(false) is SecretVaultResult<Unit>.Success;
    }

    public async Task<Uri?> BitwardenLinkAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var item = selected.Registration;
        return item.Provider == CredentialFieldProvider.Bitwarden
            && await CurrentAsync(workspace, selected, cancellationToken).ConfigureAwait(false)
            && !cancellationToken.IsCancellationRequested ? BitwardenItemLink.Create(item.Source, item.Entry) : null;
    }

    /// <summary>Call after the user reviews this field and destination. The caller owns the returned buffer.</summary>
    public async Task<SecretMaterial?> ReadAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CredentialDestination target, CredentialFieldKind field, SecretMaterial? unlock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var item = selected.Registration;
        if (target != item.Destination || !Enum.IsDefined(field)
            || field == CredentialFieldKind.OneTimeCode && (target.Profile is not null || item.Provider is null)
            || !await CurrentAsync(workspace, selected, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        SecretMaterial? result;
        if (item.Provider == CredentialFieldProvider.Bitwarden)
        {
            // This input is the single field the person supplied after the handoff.
            // It never authenticates Asura to the web vault.
            result = unlock?.Clone();
        }
        else if (item.Provider is { } provider)
        {
            result = await reader.ReadAsync(new(provider, field, item.Source, item.Entry), unlock, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            if (biometrics is { IsAvailable: true } && !await biometrics.AuthenticateAsync(
                Core.Vocabulary.WorkspacesText.EditorCredentialsHeading, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var scope = Scope(selected.Owner);
            result = await Passwords.ResolveAsync(new(PasswordId(selected.Id), scope, Purpose(scope)), cancellationToken)
                .ConfigureAwait(false) is SecretVaultResult<SecretMaterial>.Success value ? value.Value : null;
        }

        try
        {
            if (result is null || cancellationToken.IsCancellationRequested
                || !await CurrentAsync(workspace, selected, cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            var owned = result;
            result = null;
            return owned;
        }
        finally
        {
            result?.Dispose();
        }
    }

    public void Dispose()
    {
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

    private static SecretRef PasswordId(SecretRef id) => new("password-" + id.Value);

    private async Task<bool> AppendAsync(WorkspaceId? owner, List<WorkspaceCredential> entries, CancellationToken cancellationToken)
    {
        var scope = Scope(owner);
        if (await vault.ListMetadataAsync(new(scope, Purpose(scope)), cancellationToken).ConfigureAwait(false)
            is not SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success list)
        {
            return false;
        }

        foreach (var metadata in list.Value)
        {
            if (metadata.Scope == scope && metadata.Kind == SecretKind.Other && string.Equals(metadata.Label, RegistrationLabel, StringComparison.Ordinal))
            {
                if (await RegistrationAsync(scope, metadata.Reference, cancellationToken).ConfigureAwait(false) is not { } item)
                {
                    return false;
                }

                entries.Add(new(metadata.Reference, owner, item));
            }
        }

        return true;
    }

    private async Task<bool> CurrentAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken cancellationToken) =>
        (selected.Owner is null || selected.Owner == workspace)
        && await RegistrationAsync(Scope(selected.Owner), selected.Id, cancellationToken).ConfigureAwait(false) == selected.Registration;

    private async Task<CredentialRegistration?> RegistrationAsync(SecretScope scope, SecretRef id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParseExact(id.Value, "N", out _) ||
            await vault.ResolveAsync(new(id, scope, Purpose(scope)), cancellationToken).ConfigureAwait(false)
            is not SecretVaultResult<SecretMaterial>.Success result)
        {
            return null;
        }

        using var material = result.Value;
        var bytes = new byte[material.Length];
        try
        {
            material.CopyTo(bytes);
            var item = JsonSerializer.Deserialize(bytes, CredentialJsonContext.Default.CredentialRegistration);
            return item is not null && IsValid(item) ? item : null;
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    [JsonSerializable(typeof(CredentialRegistration))]
    private sealed partial class CredentialJsonContext : JsonSerializerContext;
}
