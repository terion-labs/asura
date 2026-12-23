using System.Text.Json;
using System.Text.Json.Serialization;
using Asura.Core;

namespace Asura.Application;

/// <summary>A workspace's reviewed preference. It does not authorize a connection or contain a password.</summary>
public sealed record CredentialConnectionLink(SecretRef EntryId, WorkspaceId Workspace,
    CredentialDestination Destination, string Name, long Revision, DateTimeOffset CreatedAt, bool IsCurrent = true)
{
    [JsonInclude] internal Guid Version { get; init; }
    [JsonInclude] internal WorkspaceId? EntryOwner { get; init; }
    [JsonInclude] internal WorkspaceId? ProfileOwner { get; init; }
    [JsonInclude] internal DateTimeOffset WorkspaceCreatedAt { get; init; }
    [JsonInclude] internal DateTimeOffset UpdatedAt { get; init; }

    public override string ToString() => "[credential connection link]";
}

public sealed partial class WorkspaceCredentials
{
    private const string LinkLabel = "asura-postgres-preference-v1";

    // A host panel's binding revision describes that panel only. Persist the
    // durable definition revision instead, and require the exact original login.
    public CredentialConnectionLink? LinkCandidate(WorkspaceId? workspace, WorkspaceCredential selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (IsStoreLocked(StoreIdFor(selected)) || workspace is not { } owner || selected.Owner is not null && selected.Owner != owner
            || definitions?.Snapshot is not { } snapshot)
        {
            return null;
        }

        var saved = snapshot.Workspaces.FirstOrDefault(item => item.Value.Id == owner);
        var destination = selected.Registration.Destination;
        if (saved is null || saved.Value.IsIsolated || EligibleProfile(snapshot, owner, destination) is not { } stored)
        {
            return null;
        }

        return new(selected.Id, owner, destination, stored.Value.Name, stored.Revision, stored.CreatedAt)
        {
            EntryOwner = selected.Owner,
            ProfileOwner = stored.Value.OwnerWorkspaceId,
            WorkspaceCreatedAt = saved.CreatedAt,
            UpdatedAt = stored.UpdatedAt,
        };
    }

    private StoredDefinition<DatabaseConnectionProfile>? EligibleProfile(DefinitionCatalogSnapshot snapshot,
        WorkspaceId? owner, CredentialDestination destination)
    {
        if (destination.Profile is not { } profileId || postgres is null)
        {
            return null;
        }

        var stored = snapshot.DatabaseConnections.FirstOrDefault(item =>
            string.Equals(item.Value.Id.Value, profileId, StringComparison.Ordinal));
        if (stored is null || stored.Revision <= 0
            || stored.Value is not { DriverId: "postgres", HasTunnel: false, PasswordSecret: null } profile
            || profile.OwnerWorkspaceId is { } profileOwner && profileOwner != owner
            || !ValidText(profile.Name, 256)
            || postgres.Describe(profile, profileId, stored.Revision) is not { } target
            || target.Profile != profile || target.Revision != stored.Revision
            || destination != new CredentialDestination(FormattableString.Invariant($"{target.Host}:{target.Port}"),
                profileId, target.Database, target.Username))
        {
            return null;
        }

        return stored;
    }

    public async Task<bool> LinkAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CredentialConnectionLink candidate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        using var session = Session(cancellationToken);
        var token = session.Token;
        if (token.IsCancellationRequested || candidate != LinkCandidate(workspace, selected)
            || !await EnterAsync(token).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            if (!await CurrentAsync(workspace, selected, token).ConfigureAwait(false)
                || await ReadLinksAsync(candidate.Workspace, token).ConfigureAwait(false) is not { } existing
                || existing.Any(link => string.Equals(link.Destination.Profile, candidate.Destination.Profile, StringComparison.Ordinal))
                || candidate != LinkCandidate(workspace, selected))
            {
                return false;
            }

            var scope = Scope(candidate.Workspace);
            var link = candidate with { Version = Guid.NewGuid() };
            using var metadata = SecretMaterial.TakeOwnership(JsonSerializer.SerializeToUtf8Bytes(
                link, CredentialJsonContext.Default.CredentialConnectionLink));
            if (!await CreateAsync(vault, new(LinkId(link), LinkLabel, SecretKind.Other, scope, Purpose(scope)), metadata, token)
                .ConfigureAwait(false))
            {
                return false;
            }

            if (token.IsCancellationRequested || candidate != LinkCandidate(workspace, selected))
            {
                _ = await DeleteAsync(vault, LinkId(link), scope, CancellationToken.None).ConfigureAwait(false);
                return false;
            }

            return true;
        }
        finally
        {
            _changes.Release();
        }
    }

    public async Task<bool> UnlinkAsync(WorkspaceId? workspace, WorkspaceCredential selected,
        CredentialConnectionLink link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(link);
        using var session = Session(cancellationToken);
        var token = session.Token;
        if (link.Workspace != workspace || selected.Preference != link || !await EnterAsync(token).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            return await CurrentAsync(workspace, selected, token).ConfigureAwait(false)
                && await RemovePreferenceAsync(workspace, selected, token).ConfigureAwait(false);
        }
        finally
        {
            _changes.Release();
        }
    }

    private static SecretRef LinkId(CredentialConnectionLink link) => new(link.Version.ToString("N"));

    private async Task<bool> RemovePreferenceAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken token)
    {
        if (selected.Registration.Destination.Profile is null || workspace is not { } owner)
        {
            return selected.Preference is null;
        }

        if (await ReadLinksAsync(owner, token).ConfigureAwait(false) is not { } links)
        {
            return false;
        }

        var saved = links.FirstOrDefault(item => item.EntryId == selected.Id);
        if (saved is null)
        {
            return selected.Preference is null;
        }

        return selected.Preference is { } reviewed && (reviewed with { IsCurrent = true }) == saved
            && await DeleteAsync(vault, LinkId(saved), Scope(owner), token).ConfigureAwait(false);
    }

    private async Task<bool> CurrentForUseAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken token)
    {
        if (!await CurrentAsync(workspace, selected, token).ConfigureAwait(false))
        {
            return false;
        }

        var target = selected.Registration.Destination;
        if (target.Profile is null)
        {
            return selected.Preference is null;
        }

        if (workspace is not { } owner)
        {
            return selected.Preference is null && (definitions is null || EligibleProfile(definitions.Snapshot, null, target) is not null);
        }

        // Recheck an approved link by its own opaque ID. A removed/replaced preference
        // cannot silently fall back to the independently reviewed, unlinked flow.
        if (selected.Preference is { } preference)
        {
            return preference.Workspace == owner && preference.IsCurrent
                && await MetadataAsync(Scope(owner), LinkId(preference), CredentialJsonContext.Default.CredentialConnectionLink, token)
                    .ConfigureAwait(false) == preference
                && MatchesSnapshot(owner, selected, preference) && !token.IsCancellationRequested;
        }

        return await ReadLinksAsync(owner, token).ConfigureAwait(false) is { } links
            && !links.Any(item => item.EntryId == selected.Id)
            && (definitions is null || LinkCandidate(owner, selected) is not null)
            && !token.IsCancellationRequested;
    }

    private bool MatchesSnapshot(WorkspaceId workspace, WorkspaceCredential selected, CredentialConnectionLink saved) =>
        LinkCandidate(workspace, selected) == (saved with { Version = Guid.Empty });

    private async Task<CredentialCatalog?> CompleteCatalogAsync(WorkspaceId? workspace, Catalog catalog, CancellationToken token)
    {
        var visible = new List<CredentialConnectionLink>();
        if (workspace is { } owner && catalog.LinkIds.Count > 0)
        {
            if (await ReadLinksAsync(owner, token, catalog.LinkIds).ConfigureAwait(false) is not { } links)
            {
                return null;
            }

            foreach (var link in links)
            {
                var index = catalog.Entries.FindIndex(item => item.Id == link.EntryId && item.Owner == link.EntryOwner);
                if (index < 0)
                {
                    // Removing a shared login must not enumerate another workspace's
                    // vault. Retire its orphaned preference when this scope next opens.
                    await RetireOrphanAsync(link, token).ConfigureAwait(false);
                    continue;
                }

                var selected = catalog.Entries[index];
                if (IsStoreLocked(StoreIdFor(selected)))
                {
                    continue;
                }

                var preference = link with { IsCurrent = MatchesSnapshot(owner, selected, link) };
                catalog.Entries[index] = selected with { Preference = preference };
                visible.Add(preference);
            }
        }

        return token.IsCancellationRequested ? null : new CredentialCatalog(catalog.Stores, catalog.Entries) { Links = visible };
    }

    private async Task RetireOrphanAsync(CredentialConnectionLink link, CancellationToken token)
    {
        var scope = Scope(link.EntryOwner);
        if (await vault.GetMetadataAsync(new(link.EntryId, scope, Purpose(scope)), token).ConfigureAwait(false)
            is SecretVaultResult<SecretMetadata>.Failure { Error.Code: SecretVaultErrorCode.NotFound })
        {
            _ = await DeleteAsync(vault, LinkId(link), Scope(link.Workspace), token).ConfigureAwait(false);
        }
    }

    private async Task<List<CredentialConnectionLink>?> ReadLinksAsync(WorkspaceId owner, CancellationToken token,
        List<SecretRef>? ids = null)
    {
        var scope = Scope(owner);
        if (ids is null)
        {
            if (token.IsCancellationRequested || await vault.ListMetadataAsync(new(scope, Purpose(scope)), token).ConfigureAwait(false)
                is not SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success list)
            {
                return null;
            }

            ids = [.. list.Value.Where(item => item.Scope == scope && item.Kind == SecretKind.Other
                && string.Equals(item.Label, LinkLabel, StringComparison.Ordinal)).Select(item => item.Reference)];
        }

        var links = new List<CredentialConnectionLink>();
        foreach (var id in ids)
        {
            var link = await MetadataAsync(scope, id, CredentialJsonContext.Default.CredentialConnectionLink, token).ConfigureAwait(false);
            if (link is null || !link.IsCurrent || LinkId(link) != id || link.Workspace != owner
                || link.EntryOwner is { } entryOwner && entryOwner != owner
                || link.Destination?.Profile is null || !Guid.TryParseExact(link.EntryId.Value, "N", out _)
                || links.Any(existing => existing.EntryId == link.EntryId
                    || string.Equals(existing.Destination.Profile, link.Destination.Profile, StringComparison.Ordinal)))
            {
                return null;
            }

            links.Add(link);
        }

        return token.IsCancellationRequested ? null : links;
    }
}
