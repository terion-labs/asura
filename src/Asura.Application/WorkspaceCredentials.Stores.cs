using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Asura.Core;

namespace Asura.Application;

public sealed record CredentialCatalog(IReadOnlyList<CredentialStore> Stores, IReadOnlyList<WorkspaceCredential> Entries)
{
    public IReadOnlyList<CredentialConnectionLink> Links { get; init; } = [];

    public override string ToString() => "[credential catalog]";
}

public sealed partial class WorkspaceCredentials
{
    public static SecretRef StoreIdFor(WorkspaceCredential selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (selected.Registration.StoreId is { } id)
        {
            return id;
        }

        // V1 had no store record. Derive a stable local identity, without mutating old entries.
        var item = selected.Registration;
        var identity = Encoding.UTF8.GetBytes(string.Join('\n', Scope(selected.Owner).OwnerId,
            item.Provider?.ToString(), StoreSource(item)));
        try
        {
            return new SecretRef("legacy-" + Convert.ToHexString(SHA256.HashData(identity)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(identity);
        }
    }

    private static string StoreSource(CredentialRegistration item) =>
        item.Provider == CredentialFieldProvider.Bitwarden && !BitwardenAccount.TryParse(item.Source, out _, out _)
            ? string.Empty : item.Source;

    public async Task<IReadOnlyList<CredentialStore>?> ListStoresAsync(WorkspaceId? workspace, CancellationToken cancellationToken) =>
        (await ListCatalogAsync(workspace, cancellationToken).ConfigureAwait(false))?.Stores;

    public async Task<IReadOnlyList<WorkspaceCredential>?> ListAsync(WorkspaceId? workspace, CancellationToken cancellationToken) =>
        (await ListCatalogAsync(workspace, cancellationToken).ConfigureAwait(false))?.Entries;

    public async Task<CredentialStore?> AddStoreAsync(WorkspaceId? workspace, bool global, string name,
        CredentialFieldProvider? provider, string source, CancellationToken cancellationToken)
        => await AddStoreAsync(workspace, global, name, provider, source, null, cancellationToken).ConfigureAwait(false);

    public async Task<CredentialStore?> AddStoreAsync(WorkspaceId? workspace, bool global, string name,
        CredentialFieldProvider? provider, string source, SecretMaterial? pairing, CancellationToken cancellationToken)
    {
        using var session = Session(cancellationToken);
        var store = new CredentialStore(SecretRef.New(), global ? null : workspace, name, provider, source);
        if ((provider == CredentialFieldProvider.KeePassBrowser) != (pairing is not null)
            || !global && workspace is null || !ValidStore(store) || !await EnterAsync(session.Token).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var scope = Scope(store.Owner);
            using var metadata = SecretMaterial.TakeOwnership(
                JsonSerializer.SerializeToUtf8Bytes(store, CredentialJsonContext.Default.CredentialStore));
            if (pairing is not null && !await CreateAsync(Passwords,
                    new(PairingId(store.Id), "asura-keepass-pairing-v1", SecretKind.Token, scope, Purpose(scope)),
                    pairing, session.Token).ConfigureAwait(false))
            {
                return null;
            }

            var created = false;
            try
            {
                created = await CreateAsync(vault, new(store.Id, StoreLabel, SecretKind.Other, scope, Purpose(scope)),
                    metadata, session.Token).ConfigureAwait(false);
                return created && !session.IsCancellationRequested ? store : null;
            }
            finally
            {
                if (pairing is not null && !created)
                {
                    _ = await DeleteAsync(Passwords, PairingId(store.Id), scope, CancellationToken.None).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _changes.Release();
        }
    }

    public async Task<bool> RemoveStoreAsync(WorkspaceId? workspace, CredentialStore store, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        using var session = Session(cancellationToken);
        if (IsStoreLocked(store.Id) || store.IsImplicit || store.Owner is not null && store.Owner != workspace
            || !await EnterAsync(session.Token).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            // A refused removal must leave the store's unlock method as it was.
            var catalog = new Catalog();
            if (!await AppendAsync(store.Owner, catalog, session.Token).ConfigureAwait(false)
                || !catalog.Stores.Contains(store) || catalog.Entries.Any(entry => StoreIdFor(entry) == store.Id))
            {
                return false;
            }
            if (store.Provider == CredentialFieldProvider.Bitwarden && BitwardenAccount.TryParse(store.Source, out var server, out _)
                && !await ChangeGrantsAsync(server, GrantChange.Remove, store, null, session.Token).ConfigureAwait(false))
            {
                return false;
            }
            ForgetQuickUnlock(workspace, store);
            return (store.Provider != CredentialFieldProvider.KeePassBrowser || await DeleteAsync(Passwords, PairingId(store.Id),
                    Scope(store.Owner), session.Token).ConfigureAwait(false))
                && await DeleteAsync(vault, store.Id, Scope(store.Owner), CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _changes.Release();
        }
    }

    private bool ValidStore(CredentialStore store)
    {
        if (store.IsImplicit || !ValidText(store.Name, 120))
        {
            return false;
        }

        // CanRead checks syntax only. Check a source before the user has added any real entry.
        const string id = "aaaaaaaaaaaaaaaaaaaaaaaaaa";
        return store.Provider switch
        {
            null => store.Source is { Length: 0 },
            CredentialFieldProvider.Bitwarden => store.Source is { Length: 0 } || BitwardenAccount.TryParse(store.Source, out _, out _),
            CredentialFieldProvider.KeePassBrowser => ValidText(store.Source, 256) && reader.CanRead(
                new(CredentialFieldProvider.KeePassBrowser, CredentialFieldKind.Password, store.Source, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")),
            CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassXc =>
                ValidText(store.Source, 2048) && reader.CanRead(new(store.Provider.Value, CredentialFieldKind.Password,
                    store.Source, store.Provider == CredentialFieldProvider.OnePassword ? id + "/" + id : "entry")),
            _ => false,
        };
    }

    public async Task<CredentialCatalog?> ListCatalogAsync(WorkspaceId? workspace, CancellationToken cancellationToken)
    {
        using var session = Session(cancellationToken);
        var catalog = new Catalog();
        if (session.IsCancellationRequested
            || workspace.HasValue && !await AppendAsync(workspace, catalog, session.Token).ConfigureAwait(false)
            || !await AppendAsync(null, catalog, session.Token).ConfigureAwait(false)
            || session.IsCancellationRequested)
        {
            return null;
        }

        var result = await CompleteCatalogAsync(workspace, catalog, session.Token).ConfigureAwait(false);
        if (result is not null && !session.IsCancellationRequested)
        {
            await RestoreBiometricsAsync(result.Stores, session.Token).ConfigureAwait(false);
        }
        return UnlockedCatalog(result, session.Token);
    }

    private async Task<bool> AppendAsync(WorkspaceId? owner, Catalog catalog, CancellationToken cancellationToken)
    {
        var scope = Scope(owner);
        if (cancellationToken.IsCancellationRequested || await vault.ListMetadataAsync(new(scope, Purpose(scope)), cancellationToken)
            .ConfigureAwait(false) is not SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success list)
        {
            return false;
        }

        foreach (var metadata in list.Value)
        {
            if (metadata.Scope != scope || metadata.Kind != SecretKind.Other)
            {
                continue;
            }

            if (owner.HasValue && string.Equals(metadata.Label, LinkLabel, StringComparison.Ordinal))
            {
                catalog.LinkIds.Add(metadata.Reference);
            }
            else if (string.Equals(metadata.Label, StoreLabel, StringComparison.Ordinal))
            {
                if (await StoreAsync(owner, metadata.Reference, cancellationToken).ConfigureAwait(false) is not { } store)
                {
                    return false;
                }

                catalog.Stores.Add(store);
            }
            else if (string.Equals(metadata.Label, RegistrationLabel, StringComparison.Ordinal))
            {
                if (await RegistrationAsync(scope, metadata.Reference, cancellationToken).ConfigureAwait(false) is not { } item)
                {
                    return false;
                }

                var selected = new WorkspaceCredential(metadata.Reference, owner, item);
                catalog.Entries.Add(selected);
                if (item.StoreId is null)
                {
                    var implicitStore = new CredentialStore(StoreIdFor(selected), owner, string.Empty, item.Provider, StoreSource(item), true);
                    if (!catalog.Stores.Contains(implicitStore))
                    {
                        catalog.Stores.Add(implicitStore);
                    }
                }
            }
        }

        return !cancellationToken.IsCancellationRequested;
    }

    private async Task<bool> MatchesStoreAsync(WorkspaceId? owner, CredentialRegistration item, CancellationToken token)
    {
        if (item.StoreId is not { } id)
        {
            return true;
        }

        if (IsStoreLocked(id))
        {
            return false;
        }

        if (id.Value?.StartsWith("legacy-", StringComparison.Ordinal) == true)
        {
            var catalog = new Catalog();
            return await AppendAsync(owner, catalog, token).ConfigureAwait(false)
                && catalog.Stores.Any(store => store.IsImplicit && store.Id == id && Matches(store, item));
        }

        return await StoreAsync(owner, id, token).ConfigureAwait(false) is { } current && Matches(current, item);
    }

    private static bool Matches(CredentialStore store, CredentialRegistration item) =>
        store.Provider == item.Provider && (string.Equals(store.Source, StoreSource(item), StringComparison.Ordinal)
            || store.Provider == CredentialFieldProvider.Bitwarden && BitwardenItemLink.Create(item.Source, item.Entry) is not null);

    private async Task<CredentialStore?> StoreAsync(WorkspaceId? owner, SecretRef id, CancellationToken token)
    {
        var store = await MetadataAsync(Scope(owner), id, CredentialJsonContext.Default.CredentialStore, token).ConfigureAwait(false);
        return store is not null && store.Id == id && store.Owner == owner && ValidStore(store) ? store : null;
    }

    private async Task<bool> CurrentAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken token) =>
        !token.IsCancellationRequested && !IsStoreLocked(StoreIdFor(selected))
        && (selected.Owner is null || selected.Owner == workspace)
        && await RegistrationAsync(Scope(selected.Owner), selected.Id, token).ConfigureAwait(false) == selected.Registration
        && await MatchesStoreAsync(selected.Owner, selected.Registration, token).ConfigureAwait(false)
        && !token.IsCancellationRequested;

    private async Task<CredentialRegistration?> RegistrationAsync(SecretScope scope, SecretRef id, CancellationToken token)
    {
        var item = await MetadataAsync(scope, id, CredentialJsonContext.Default.CredentialRegistration, token).ConfigureAwait(false);
        return item is not null && IsValid(item) ? item : null;
    }

    private async Task<T?> MetadataAsync<T>(SecretScope scope, SecretRef id, JsonTypeInfo<T> type, CancellationToken token)
        where T : class
    {
        if (token.IsCancellationRequested || !Guid.TryParseExact(id.Value, "N", out _)
            || await vault.ResolveAsync(new(id, scope, Purpose(scope)), token).ConfigureAwait(false)
            is not SecretVaultResult<SecretMaterial>.Success result)
        {
            return null;
        }

        using var material = result.Value;
        var bytes = new byte[material.Length];
        try
        {
            material.CopyTo(bytes);
            return token.IsCancellationRequested ? null : JsonSerializer.Deserialize(bytes, type);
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

    private sealed class Catalog
    {
        public List<WorkspaceCredential> Entries { get; } = [];
        public List<CredentialStore> Stores { get; } = [];
        public List<SecretRef> LinkIds { get; } = [];
    }
}
