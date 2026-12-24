using System.Runtime.CompilerServices;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Application;

public enum QuickUnlockMethod { Off, Pin, Biometric, KeepUnlocked }

public sealed partial class WorkspaceCredentials
{
    // A successful master-password discovery is the only way to opt in. A
    // subsequent search, cloned result or resumed session cannot extend the lease.
    private sealed record Authentication(WorkspaceId? Workspace, CredentialStore? Store, long Generation, long Revision, CancellationToken Request);
    private readonly ConditionalWeakTable<CredentialDiscovery, Authentication> _authentications = [];
    private readonly Dictionary<SecretRef, QuickSession> _quickSessions = [];
    private readonly Dictionary<string, long> _regionalRevisions = new(StringComparer.Ordinal);
    private static readonly TimeSpan QuickLifetime = TimeSpan.FromMinutes(15);

    public string? BiometricMethod => biometrics is { IsAvailable: true } ? biometrics.MethodName : null;

    public QuickUnlockMethod QuickMethod(WorkspaceId? workspace, CredentialStore store)
    {
        lock (_state)
        {
            return CurrentQuickSession(workspace, store)?.Method ?? QuickUnlockMethod.Off;
        }
    }

    public void ForgetQuickUnlock(WorkspaceId? workspace, CredentialStore store)
    {
        lock (_state)
        {
            if (CurrentQuickSession(workspace, store) is { } entry)
            {
                Expire(entry);
            }
        }
    }

    private QuickSession? CurrentQuickSession(WorkspaceId? workspace, CredentialStore store)
    {
        if (_session is null || store.Provider != CredentialFieldProvider.Bitwarden
            || store.Owner is not null && workspace != store.Owner || !BitwardenAccount.TryParse(store.Source, out _, out _)
            || !_quickSessions.TryGetValue(store.Id, out var entry) || entry.Store != store
            || _lockedStores.Contains(store.Id) && entry.Envelope is null)
        {
            return null;
        }
        if ((timeProvider ?? TimeProvider.System).GetUtcNow() >= entry.Until)
        {
            Expire(entry);
            return null;
        }
        return entry;
    }

    private void Expire(QuickSession entry)
    {
        lock (_state)
        {
            if (_quickSessions.GetValueOrDefault(entry.Store.Id) == entry)
            {
                _quickSessions.Remove(entry.Store.Id);
                entry.Dispose();
            }
        }
    }

    // A master unlock rotates the CLI session for the entire regional
    // profile. Only existing grants for the same verified account can follow
    // it. Preserve their store, approval method and original deadline.
    private long ResetRegion(string server, CredentialDiscovery? login = null, SecretRef? reset = null)
    {
        lock (_state)
        {
            var revision = _regionalRevisions[server] = _regionalRevisions.GetValueOrDefault(server) + 1;
            foreach (var entry in _quickSessions.Values.Where(entry =>
                string.Equals(entry.Server, server, StringComparison.Ordinal)).ToArray())
            {
                if (entry.Envelope is not null && login is not null)
                {
                    // Already resealed by ChangeGrantsAsync. Never retain a clear copy.
                    continue;
                }
                if (login?.Session is not { } access || entry.Store.Id == reset
                    || !string.Equals(entry.Store.Source, login.Source, StringComparison.Ordinal)
                    || (timeProvider ?? TimeProvider.System).GetUtcNow() >= entry.Until
                    || !entry.TryRotate(access))
                {
                    Expire(entry);
                }
            }
            return revision;
        }
    }

    public async Task<bool> EnableQuickUnlockAsync(WorkspaceId? workspace, CredentialStore store,
        CredentialDiscovery authentication, QuickUnlockMethod method, SecretMaterial? pin, CancellationToken token)
    {
        using var session = Session(token);
        if (!_authentications.TryGetValue(authentication, out var proof) || proof.Workspace != workspace
            || proof.Store is { } prior && prior.Id != store.Id || proof.Request.IsCancellationRequested
            || authentication.Session is not { IsDisposed: false } access || !string.Equals(authentication.Source, store.Source, StringComparison.Ordinal)
            || store.Provider != CredentialFieldProvider.Bitwarden || !BitwardenAccount.TryParse(store.Source, out var server, out _)
            || method is not (QuickUnlockMethod.Pin or QuickUnlockMethod.Biometric or QuickUnlockMethod.KeepUnlocked)
            || (method == QuickUnlockMethod.Pin ? !QuickSession.ValidPin(pin) : pin is not null || method == QuickUnlockMethod.Biometric && BiometricMethod is null)
            || !await CanBrowseAsync(workspace, store, session.Token).ConfigureAwait(false)
            || !_authentications.Remove(authentication))
        {
            return false;
        }

        if (method == QuickUnlockMethod.Biometric && SupportsPersistentBiometrics)
        {
            using var enrollment = CancellationTokenSource.CreateLinkedTokenSource(session.Token, proof.Request);
            return await ChangeGrantsAsync(server, GrantChange.Enable, store, authentication, enrollment.Token, proof).ConfigureAwait(false);
        }

        var clock = timeProvider ?? TimeProvider.System;
        var entry = await Task.Run(() => new QuickSession(store, server, clock, access, method, pin), session.Token).ConfigureAwait(false);
        lock (_state)
        {
            if (_generation != proof.Generation || _regionalRevisions.GetValueOrDefault(server) != proof.Revision
                || proof.Request.IsCancellationRequested || session.IsCancellationRequested)
            {
                entry.Dispose();
                return false;
            }

            ForgetQuickUnlock(workspace, store);
            _quickSessions[store.Id] = entry;
            entry.Timer = clock.CreateTimer(_ => Expire(entry), null, QuickLifetime, Timeout.InfiniteTimeSpan);
            return true;
        }
    }

    // Ask for local approval before cloning the CLI session. The provider
    // must still verify the pinned account and sync before each new drawer.
    public Task<CredentialDiscovery> ResumeBitwardenAsync(WorkspaceId? workspace, CredentialStore store,
        CredentialSearch search, QuickUnlockMethod method, SecretMaterial? pin, CancellationToken token) =>
        ResumeCoreAsync(workspace, store, search, method, pin, null, null, token);

    // Capture the exact leases before prompting. A newly enrolled session,
    // even for the same account, cannot inherit an earlier approval.
    public async Task<IReadOnlyDictionary<CredentialStore, CredentialDiscovery>> UnlockBiometricStoresAsync(
        WorkspaceId? workspace, IReadOnlyList<CredentialStore> stores, string? origin, CancellationToken token)
    {
        using var session = Session(token);
        var results = new Dictionary<CredentialStore, CredentialDiscovery>();
        var targets = stores.Distinct().ToArray();
        QuickSession[] approved;
        lock (_state)
        {
            approved = [.. targets.Select(store => CurrentQuickSession(workspace, store))
                .OfType<QuickSession>().Where(entry => !entry.Busy && entry.Method == QuickUnlockMethod.Biometric)];
        }
        if (approved.Length == 0 || session.IsCancellationRequested || biometrics is not { IsAvailable: true }
            || origin is not null && !string.Equals(CredentialDestination.Website(origin)?.Authority, origin, StringComparison.Ordinal))
        {
            return results;
        }

        var protectedSessions = approved.Any(entry => entry.Envelope is not null);
        using var approval = protectedSessions && Protector is { } protector
            ? await protector.RequestApprovalAsync(WorkspacesText.CredentialUnlockBitwarden, session.Token).ConfigureAwait(false)
            : null;
        if (approval is null && (protectedSessions
            || !await biometrics.AuthenticateAsync(WorkspacesText.CredentialUnlockBitwarden, session.Token).ConfigureAwait(false)))
        {
            return results;
        }

        try
        {
            // The CLI takes an exclusive profile lock, including for read operations.
            foreach (var entry in approved)
            {
                if (session.IsCancellationRequested)
                {
                    break;
                }

                var search = new CredentialSearch(CredentialFieldProvider.Bitwarden, entry.Store.Source,
                    origin ?? string.Empty, ByUrl: origin is not null);
                results[entry.Store] = await ResumeCoreAsync(workspace, entry.Store, search,
                    QuickUnlockMethod.Biometric, null, entry, approval, token).ConfigureAwait(false);
            }

            lock (_state)
            {
                foreach (var entry in approved)
                {
                    if (results.TryGetValue(entry.Store, out var result) && result.Status == CredentialDiscoveryStatus.Success
                        && (session.IsCancellationRequested || CurrentQuickSession(workspace, entry.Store) != entry))
                    {
                        result.Dispose();
                        results.Remove(entry.Store);
                    }
                }
            }
            return results;
        }
        catch
        {
            foreach (var result in results.Values)
            {
                result.Dispose();
            }
            throw;
        }
    }

    private async Task<CredentialDiscovery> ResumeCoreAsync(WorkspaceId? workspace, CredentialStore store,
        CredentialSearch search, QuickUnlockMethod method, SecretMaterial? pin, QuickSession? approved, IBiometricApproval? shared, CancellationToken token)
    {
        using var session = Session(token);
        QuickSession entry;
        lock (_state)
        {
            if (CurrentQuickSession(workspace, store) is not { } current || current.Method != method || current.Busy
                || approved is not null && approved != current
                || (method == QuickUnlockMethod.Pin ? !QuickSession.ValidPin(pin) : pin is not null)
                || search.Provider != CredentialFieldProvider.Bitwarden || !string.Equals(search.Source, store.Source, StringComparison.Ordinal))
            {
                return new(CredentialDiscoveryStatus.UnlockFailed, []);
            }
            entry = current;
            entry.Busy = true;
        }

        try
        {
            if (entry.Envelope is { } envelope)
            {
                using var own = approved is null && Protector is { } protector
                    ? await protector.RequestApprovalAsync(WorkspacesText.CredentialUnlockBitwarden, session.Token).ConfigureAwait(false)
                    : null;
                if ((shared ?? own) is not { } approval || session.IsCancellationRequested)
                {
                    return new(CredentialDiscoveryStatus.UnlockFailed, []);
                }
                using var opened = await Task.Run(() => approval.Open(envelope, Binding(store)), session.Token).ConfigureAwait(false);
                lock (_state)
                {
                    if (opened is null || session.IsCancellationRequested || CurrentQuickSession(workspace, store) != entry)
                    {
                        return new(CredentialDiscoveryStatus.UnlockFailed, []);
                    }
                    // The hardware check also satisfies the local store lock.
                    _lockedStores.Remove(store.Id);
                }
                return await ResumeVerifiedAsync(workspace, entry, search, opened, session.Token, token).ConfigureAwait(false);
            }
            if (approved is null && method == QuickUnlockMethod.Biometric && (biometrics is not { IsAvailable: true }
                || !await biometrics.AuthenticateAsync(WorkspacesText.CredentialUnlockBitwarden, session.Token).ConfigureAwait(false)))
            {
                return new(CredentialDiscoveryStatus.UnlockFailed, []);
            }
            using var key = pin is null ? null : await Task.Run(() => entry.DeriveKey(pin), session.Token).ConfigureAwait(false);
            SecretMaterial? access;
            lock (_state)
            {
                if (session.IsCancellationRequested || CurrentQuickSession(workspace, store) != entry)
                {
                    return new(CredentialDiscoveryStatus.UnlockFailed, []);
                }
                access = entry.Open(key);
                if (access is null)
                {
                    if (++entry.Misses >= 5)
                    {
                        Expire(entry);
                    }
                    return new(CredentialDiscoveryStatus.UnlockFailed, []);
                }
                entry.Misses = 0;
            }

            using (access)
            {
                return await ResumeVerifiedAsync(workspace, entry, search, access, session.Token, token).ConfigureAwait(false);
            }
        }
        finally
        {
            lock (_state)
            {
                entry.Busy = false;
            }
        }
    }

    private async Task<CredentialDiscovery> ResumeVerifiedAsync(WorkspaceId? workspace, QuickSession entry,
        CredentialSearch search, SecretMaterial access, CancellationToken session, CancellationToken token)
    {
        var result = await DiscoverAsync(workspace, entry.Store, search with { Refresh = true },
            null, null, access, token).ConfigureAwait(false);
        lock (_state)
        {
            if (session.IsCancellationRequested || CurrentQuickSession(workspace, entry.Store) != entry)
            {
                result.Dispose();
                return new(CredentialDiscoveryStatus.UnlockFailed, []);
            }
            if (entry.Envelope is null && result.Status != CredentialDiscoveryStatus.Success)
            {
                Expire(entry);
            }
        }
        return result;
    }
}
