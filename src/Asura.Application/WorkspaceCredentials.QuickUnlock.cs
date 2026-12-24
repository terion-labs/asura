using System.Runtime.CompilerServices;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Application;

public enum QuickUnlockMethod { Off, Pin, Biometric }

public sealed partial class WorkspaceCredentials
{
    // A successful master-password discovery is the only way to opt in. A
    // subsequent search, cloned result or resumed session cannot extend the lease.
    private sealed record Authentication(WorkspaceId? Workspace, CredentialStore? Store, long Generation, CancellationToken Request);
    private readonly ConditionalWeakTable<CredentialDiscovery, Authentication> _authentications = [];
    private readonly Dictionary<string, QuickSession> _quickSessions = new(StringComparer.Ordinal);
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
            || store.Owner is not null && workspace != store.Owner || !BitwardenAccount.TryParse(store.Source, out var server, out _)
            || !_quickSessions.TryGetValue(server, out var entry) || entry.Store != store)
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
            if (_quickSessions.GetValueOrDefault(entry.Server) == entry)
            {
                _quickSessions.Remove(entry.Server);
                entry.Dispose();
            }
        }
    }

    private void ForgetRegion(string server)
    {
        lock (_state)
        {
            if (_quickSessions.Remove(server, out var entry))
            {
                entry.Dispose();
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
            || method is not (QuickUnlockMethod.Pin or QuickUnlockMethod.Biometric)
            || (method == QuickUnlockMethod.Pin ? !QuickSession.ValidPin(pin) : pin is not null || BiometricMethod is null)
            || !await CanBrowseAsync(workspace, store, session.Token).ConfigureAwait(false)
            || !_authentications.Remove(authentication))
        {
            return false;
        }

        var clock = timeProvider ?? TimeProvider.System;
        var entry = await Task.Run(() => new QuickSession(store, server, clock, access, pin), session.Token).ConfigureAwait(false);
        lock (_state)
        {
            if (_generation != proof.Generation || proof.Request.IsCancellationRequested || session.IsCancellationRequested)
            {
                entry.Dispose();
                return false;
            }

            ForgetRegion(server);
            _quickSessions[server] = entry;
            entry.Timer = clock.CreateTimer(_ => Expire(entry), null, QuickLifetime, Timeout.InfiniteTimeSpan);
            return true;
        }
    }

    // Ask for local approval before cloning the CLI session. The provider
    // must still verify the pinned account and sync before each new drawer.
    public async Task<CredentialDiscovery> ResumeBitwardenAsync(WorkspaceId? workspace, CredentialStore store,
        CredentialSearch search, QuickUnlockMethod method, SecretMaterial? pin, CancellationToken token)
    {
        using var session = Session(token);
        QuickSession entry;
        lock (_state)
        {
            if (CurrentQuickSession(workspace, store) is not { } current || current.Method != method || current.Busy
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
            if (method == QuickUnlockMethod.Biometric && (biometrics is not { IsAvailable: true }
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
