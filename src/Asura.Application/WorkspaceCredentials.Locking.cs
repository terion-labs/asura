using Asura.Core;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    private readonly HashSet<SecretRef> _lockedStores = [];

    public bool IsStoreLocked(SecretRef id)
    {
        lock (_state)
        {
            return _session is null || _lockedStores.Contains(id);
        }
    }

    // A store lock ends outstanding approvals in every window. New requests may
    // still use the other stores. Provider sessions are owned by their manager.
    public void LockStore(WorkspaceId? workspace, CredentialStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        CancellationTokenSource previous;
        lock (_state)
        {
            if (store.Owner is not null && store.Owner != workspace || _session is null
                || !_lockedStores.Add(store.Id))
            {
                return;
            }

            foreach (var entry in _quickSessions.Values.Where(entry => entry.Store.Id == store.Id && entry.Envelope is null).ToArray())
            {
                Expire(entry);
            }
            ++_generation;
            previous = _session;
            _session = new CancellationTokenSource();
        }

        previous.Cancel();
        previous.Dispose();
        Locked?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> UnlockStoreAsync(WorkspaceId? workspace, CredentialStore store, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(store);
        using var session = Session(token);
        if (store.Owner is not null && store.Owner != workspace || session.IsCancellationRequested
            || !await ApproveAsync(session.Token).ConfigureAwait(false))
        {
            return false;
        }

        lock (_state)
        {
            return !session.IsCancellationRequested && _session is not null && _lockedStores.Remove(store.Id);
        }
    }

    private CredentialCatalog? UnlockedCatalog(CredentialCatalog? result, CancellationToken token)
    {
        lock (_state)
        {
            if (_session is null || token.IsCancellationRequested || result is null)
            {
                return null;
            }

            if (_lockedStores.Count == 0)
            {
                return result;
            }

            var visible = result.Entries.Where(entry => !_lockedStores.Contains(StoreIdFor(entry))).ToArray();
            var ids = visible.Select(entry => entry.Id).ToHashSet();
            return result with
            {
                Entries = visible,
                Links = [.. result.Links.Where(link => ids.Contains(link.EntryId))],
            };
        }
    }
}
