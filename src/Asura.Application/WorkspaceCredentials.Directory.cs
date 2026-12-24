using System.Text.Json;
using Asura.Core;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    // Only objects issued by a live, approved site lookup may be used without
    // a saved registration. A copy of a row is never authority to read a field.
    private sealed record SiteChoice(CredentialStore Store, WorkspaceId? Workspace, long Generation, CancellationToken Request);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<WorkspaceCredential, SiteChoice> _choices = [];

    private WorkspaceCredential? SiteChoiceFor(CredentialStore store, WorkspaceId? workspace, CredentialSearch search,
        CredentialCandidate item, CancellationToken request)
    {
        if (!search.ByUrl || !request.CanBeCanceled || request.IsCancellationRequested
            || !string.Equals(item.Origin, search.Query, StringComparison.Ordinal)
            || CredentialDestination.Website(item.Origin) is not { } origin)
        {
            return null;
        }

        var registration = new CredentialRegistration(item.Label, origin, store.Provider, search.Source, item.Entry, store.Id, item.Username);
        if (!IsValid(registration))
        {
            return null;
        }

        var result = new WorkspaceCredential(SecretRef.New(), store.Owner, registration);
        _choices.Add(result, new(store, workspace, Volatile.Read(ref _generation), request));
        return result;
    }

    private async Task<bool> CurrentFieldAsync(WorkspaceId? workspace, WorkspaceCredential item, CancellationToken token)
    {
        if (!_choices.TryGetValue(item, out var choice))
        {
            return await CurrentForUseAsync(workspace, item, token).ConfigureAwait(false);
        }

        return choice.Workspace == workspace && !choice.Request.IsCancellationRequested
            && choice.Generation == Volatile.Read(ref _generation)
            && await CanBrowseAsync(workspace, choice.Store, token).ConfigureAwait(false)
            && !choice.Request.IsCancellationRequested && choice.Generation == Volatile.Read(ref _generation);
    }

    public bool IsSiteMatch(WorkspaceCredential item) => _choices.TryGetValue(item, out _);

    public bool IsInstalled(CredentialFieldProvider provider) =>
        reader is ICredentialDirectory directory && directory.IsInstalled(provider);

    public async Task<IReadOnlyList<CredentialAccount>> AccountsAsync(CancellationToken token)
    {
        using var session = Session(token);
        if (reader is not ICredentialDirectory directory || session.IsCancellationRequested)
        {
            return [];
        }

        var accounts = await directory.ListAccountsAsync(session.Token).ConfigureAwait(false);
        return session.IsCancellationRequested ? [] : accounts;
    }

    // A null store means an explicit new enrollment. An old Bitwarden shortcut
    // can be upgraded, but a pinned store cannot be rebound to another account.
    public async Task<CredentialDiscovery> DiscoverAsync(WorkspaceId? workspace, CredentialStore? store,
        CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code, SecretMaterial? access, CancellationToken token)
    {
        using var session = Session(token);
        var linked = session.Token;
        if (reader is not ICredentialDirectory directory || !directory.IsInstalled(search.Provider))
        {
            return new(CredentialDiscoveryStatus.MissingTool, []);
        }

        var browser = search.Provider == CredentialFieldProvider.KeePassBrowser;
        var pairing = browser && store is null;
        if (linked.IsCancellationRequested || (pairing ? search.Source.Length != 0 || search.Query.Length != 0 : !ValidText(search.Source, 2048))
            || search.Browse && (store?.Provider != CredentialFieldProvider.Bitwarden
                || !BitwardenAccount.TryParse(store.Source, out _, out _) || search.Query.Length != 0
                || search.ByUrl || search.Email.Length != 0)
            || browser && !pairing && !search.ByUrl
            || (search.Query.Length != 0 && !ValidText(search.Query, 512))
            || (search.ByUrl && !string.Equals(CredentialDestination.Website(search.Query)?.Authority, search.Query, StringComparison.Ordinal))
            || (store is not null && (store.Provider != search.Provider
                || (!string.Equals(store.Source, search.Source, StringComparison.Ordinal) && !CanEnroll(store, search.Source))
                || !await CanBrowseAsync(workspace, store, linked).ConfigureAwait(false))))
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        using var association = browser && store is not null
            ? await PairingAsync(store.Id, store.Owner, linked).ConfigureAwait(false) : null;
        if (browser && store is not null && (association is null || linked.IsCancellationRequested))
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        var result = await directory.DiscoverAsync(search, unlock, code, association ?? access, linked).ConfigureAwait(false);
        try
        {
            if (linked.IsCancellationRequested || store is not null && !await CanBrowseAsync(workspace, store, linked).ConfigureAwait(false))
            {
                return new(CredentialDiscoveryStatus.Unavailable, []);
            }

            if (result.Status != CredentialDiscoveryStatus.Success)
            {
                return new(result.Status, []);
            }

            var source = result.Source;
            if (search.Provider == CredentialFieldProvider.Bitwarden
                ? !BitwardenAccount.TryParse(source, out var server, out _) || result.Session is null && access is null
                    || !string.Equals(search.Source, source, StringComparison.Ordinal) && !string.Equals(search.Source, server, StringComparison.Ordinal)
                : pairing ? !ValidText(source, 256) || result.Session is null
                : !string.Equals(source, search.Source, StringComparison.Ordinal))
            {
                return new(CredentialDiscoveryStatus.AccountChanged, []);
            }

            var entries = result.Entries.Where(item => ValidText(item.Label, 120)
                && (item.Username.Length == 0 || ValidText(item.Username, 512))
                && (item.Origin.Length == 0 || string.Equals(CredentialDestination.Website(item.Origin)?.Authority, item.Origin, StringComparison.Ordinal))
                && ValidText(item.Entry, 1024)
                && reader.CanRead(new(search.Provider, CredentialFieldKind.Password, source, item.Entry))).ToArray();
            if (store is not null && search.ByUrl && !linked.IsCancellationRequested)
            {
                for (var i = 0; i < entries.Length; i++)
                {
                    entries[i] = entries[i] with { SiteMatch = SiteChoiceFor(store, workspace, search, entries[i], token) };
                }
            }
            var discovery = new CredentialDiscovery(result.Status, entries, source, result.Session?.Clone());
            if (search.Provider == CredentialFieldProvider.Bitwarden && unlock is not null && access is null
                && BitwardenAccount.TryParse(source, out var region, out _))
            {
                try
                {
                    if (!await ChangeGrantsAsync(region, GrantChange.Rotate, store, discovery, linked).ConfigureAwait(false))
                    {
                        discovery.Dispose();
                        return new(CredentialDiscoveryStatus.Unavailable, []);
                    }
                    var revision = ResetRegion(region, discovery, store?.Id);
                    _authentications.Add(discovery, new(workspace, store, Volatile.Read(ref _generation), revision, token));
                }
                catch
                {
                    discovery.Dispose();
                    throw;
                }
            }
            return discovery;
        }
        finally
        {
            result.Dispose();
        }
    }

    // Recovery for a canceled enrollment with no saved store. The caller
    // confirms the region-wide sign-out before invoking this operation.
    public async Task<bool> DisconnectRegionAsync(string server, CancellationToken token)
    {
        using var session = Session(token);
        if (server is not (BitwardenAccount.UnitedStates or BitwardenAccount.Europe))
        {
            return false;
        }
        ResetRegion(server);
        return !session.IsCancellationRequested
            && reader is ICredentialDirectory directory
            && await ChangeGrantsAsync(server, GrantChange.Disconnect, null, null, session.Token).ConfigureAwait(false)
            && await directory.SignOutAsync(server, session.Token).ConfigureAwait(false);
    }

    public async Task<bool> DisconnectAsync(WorkspaceId? workspace, CredentialStore store, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(store);
        using var session = Session(token);
        if (reader is not ICredentialDirectory directory || store.Provider != CredentialFieldProvider.Bitwarden
            || !BitwardenAccount.TryParse(store.Source, out var server, out _)
            || !await CanBrowseAsync(workspace, store, session.Token).ConfigureAwait(false))
        {
            return false;
        }
        ResetRegion(server);
        return await ChangeGrantsAsync(server, GrantChange.Disconnect, null, null, session.Token).ConfigureAwait(false)
            && await directory.SignOutAsync(store.Source, session.Token).ConfigureAwait(false);
    }

    private static SecretRef PairingId(SecretRef id) => new("pairing-" + id.Value);

    private async Task<SecretMaterial?> PairingAsync(SecretRef id, WorkspaceId? owner, CancellationToken token)
    {
        var scope = Scope(owner);
        return await Passwords.ResolveAsync(new(PairingId(id), scope, Purpose(scope)), token).ConfigureAwait(false)
            is SecretVaultResult<SecretMaterial>.Success value ? value.Value : null;
    }

    private static bool CanEnroll(CredentialStore store, string server) =>
        store is { IsImplicit: false, Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0 }
            && server is BitwardenAccount.UnitedStates or BitwardenAccount.Europe;

    private async Task<bool> CanBrowseAsync(WorkspaceId? workspace, CredentialStore store, CancellationToken token) =>
        !token.IsCancellationRequested && !IsStoreLocked(store.Id) && (store.Owner is null || workspace == store.Owner)
            && (store.IsImplicit
                ? (await ListStoresAsync(workspace, token).ConfigureAwait(false))?.Contains(store) == true
                : await StoreAsync(store.Owner, store.Id, token).ConfigureAwait(false) == store)
            && !token.IsCancellationRequested;

    public async Task<CredentialStore?> EnrollBitwardenAsync(WorkspaceId? workspace, CredentialStore store,
        string account, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(store);
        using var session = Session(token);
        if (!BitwardenAccount.TryParse(account, out var server, out _) || !CanEnroll(store, server)
            || !await EnterAsync(session.Token).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            if (!await CanBrowseAsync(workspace, store, session.Token).ConfigureAwait(false))
            {
                return null;
            }

            var updated = store with { Source = account };
            using var metadata = SecretMaterial.TakeOwnership(JsonSerializer.SerializeToUtf8Bytes(updated,
                CredentialJsonContext.Default.CredentialStore));
            var scope = Scope(store.Owner);
            return await vault.ReplaceAsync(new(store.Id, scope, Purpose(scope)), metadata, session.Token).ConfigureAwait(false)
                is SecretVaultResult<SecretMetadata>.Success && !session.IsCancellationRequested ? updated : null;
        }
        finally
        {
            _changes.Release();
        }
    }
}
