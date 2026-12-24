using System.Runtime.CompilerServices;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Application;

public enum QuickUnlockMethod { Off, Pin, Biometric, KeepUnlocked }

public sealed partial class WorkspaceCredentials
{
    // A successful master-password discovery is the only way to opt in. A
    // subsequent search, cloned result or resumed session cannot extend the lease.
    private sealed record Authentication(WorkspaceId? Workspace, CredentialStore? Store, long Generation, CancellationToken Request);
    private readonly ConditionalWeakTable<CredentialDiscovery, Authentication> _authentications = [];
    private readonly Dictionary<SecretRef, QuickSession> _quickSessions = [];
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
        if (_session is null || _lockedStores.Contains(store.Id) || store.Provider != CredentialFieldProvider.Bitwarden
            || store.Owner is not null && workspace != store.Owner || !BitwardenAccount.TryParse(store.Source, out _, out _)
            || !_quickSessions.TryGetValue(store.Id, out var entry) || entry.Store != store)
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
    private void ResetRegion(string server, CredentialDiscovery? login = null, SecretRef? reset = null)
    {
        lock (_state)
        {
            foreach (var entry in _quickSessions.Values.Where(entry =>
                string.Equals(entry.Server, server, StringComparison.Ordinal)).ToArray())
            {
                if (login?.Session is not { } access || entry.Store.Id == reset
                    || !string.Equals(entry.Store.Source, login.Source, StringComparison.Ordinal)
                    || (timeProvider ?? TimeProvider.System).GetUtcNow() >= entry.Until
                    || !entry.TryRotate(access))
                {
                    Expire(entry);
                }
            }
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

        var clock = timeProvider ?? TimeProvider.System;
        var entry = await Task.Run(() => new QuickSession(store, server, clock, access, method, pin), session.Token).ConfigureAwait(false);
        lock (_state)
        {
            if (_generation != proof.Generation || proof.Request.IsCancellationRequested || session.IsCancellationRequested)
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
        ResumeCoreAsync(workspace, store, search, method, pin, null, token);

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
            || origin is not null && !string.Equals(CredentialDestination.Website(origin)?.Authority, origin, StringComparison.Ordinal)
            || !await biometrics.AuthenticateAsync(WorkspacesText.CredentialUnlockBitwarden, session.Token).ConfigureAwait(false))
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
                    QuickUnlockMethod.Biometric, null, entry, token).ConfigureAwait(false);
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
        CredentialSearch search, QuickUnlockMethod method, SecretMaterial? pin, QuickSession? approved, CancellationToken token)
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
                var result = await DiscoverAsync(workspace, store, search with { Refresh = true },
                    null, null, access, token).ConfigureAwait(false);
                lock (_state)
                {
                    if (session.IsCancellationRequested || CurrentQuickSession(workspace, store) != entry)
                    {
                        result.Dispose();
                        return new(CredentialDiscoveryStatus.UnlockFailed, []);
                    }
                    if (result.Status != CredentialDiscoveryStatus.Success)
                    {
                        Expire(entry);
                    }
                }
                return result;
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
}
