using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    private static readonly CredentialSearch QuickBrowse = new(CredentialFieldProvider.Bitwarden, SiteReader.Account, string.Empty)
    {
        Browse = true,
    };

    [Fact]
    public async Task Quick_PIN_is_local_to_a_single_workspace_store_and_five_failures_clear_it()
    {
        var reader = new SiteReader();
        using var stores = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var owner = WorkspaceId.New();
        var store = await stores.AddStoreAsync(owner, false, "Work", QuickBrowse.Provider, SiteReader.Account, None);
        Assert.NotNull(store);
        using var password = SecretMaterial.CopyFrom("synthetic"u8);
        using var pin = SecretMaterial.CopyFrom("017238"u8);
        using var wrong = SecretMaterial.CopyFrom("017239"u8);
        using var shortPin = SecretMaterial.CopyFrom("1234"u8);
        using var authentication = await stores.DiscoverAsync(owner, store, QuickBrowse with { Browse = false }, password, null, null, None);
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(owner, store));
        Assert.False(await stores.EnableQuickUnlockAsync(owner, store, authentication, QuickUnlockMethod.Pin, shortPin, None));
        Assert.False(await stores.EnableQuickUnlockAsync(owner, store, authentication, QuickUnlockMethod.Biometric, null, None));
        Assert.True(await stores.EnableQuickUnlockAsync(owner, store, authentication, QuickUnlockMethod.Pin, pin, None));
        Assert.False(await stores.EnableQuickUnlockAsync(owner, store, authentication, QuickUnlockMethod.Pin, wrong, None));
        authentication.Dispose();
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(WorkspaceId.New(), store));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(owner, store with { Id = SecretRef.New() }));
        using var other = await stores.ResumeBitwardenAsync(WorkspaceId.New(), store, QuickBrowse, QuickUnlockMethod.Pin, pin, None);
        Assert.Null(other.Session);
        Assert.Equal(0, reader.Queries);

        using var accepted = await stores.ResumeBitwardenAsync(owner, store, QuickBrowse, QuickUnlockMethod.Pin, pin, None);
        Assert.Equal(CredentialDiscoveryStatus.Success, accepted.Status);
        Assert.Single(accepted.Entries);
        Assert.False(await stores.EnableQuickUnlockAsync(owner, store, accepted, QuickUnlockMethod.Pin, pin, None));
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(QuickUnlockMethod.Pin, stores.QuickMethod(owner, store));
            using var refused = await stores.ResumeBitwardenAsync(owner, store, QuickBrowse, QuickUnlockMethod.Pin, wrong, None);
            Assert.Equal(CredentialDiscoveryStatus.UnlockFailed, refused.Status);
        }

        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(owner, store));
        using var cleared = await stores.ResumeBitwardenAsync(owner, store, QuickBrowse, QuickUnlockMethod.Pin, pin, None);
        Assert.Equal(CredentialDiscoveryStatus.UnlockFailed, cleared.Status);
        Assert.Equal(1, reader.Queries);
    }

    [Fact]
    public async Task A_refused_removal_keeps_the_quick_unlock_of_a_store_with_logins()
    {
        using var stores = new WorkspaceCredentials(new InMemorySecretVault(), new SiteReader());
        var owner = WorkspaceId.New();
        var store = await stores.AddStoreAsync(owner, false, "Work", QuickBrowse.Provider, SiteReader.Account, None);
        Assert.NotNull(store);
        using var password = SecretMaterial.CopyFrom("synthetic"u8);
        using var pin = SecretMaterial.CopyFrom("017238"u8);
        using var authentication = await stores.DiscoverAsync(owner, store, QuickBrowse with { Browse = false }, password, null, null, None);
        Assert.True(await stores.EnableQuickUnlockAsync(owner, store, authentication, QuickUnlockMethod.Pin, pin, None));
        var login = new CredentialRegistration("Site", Website, store.Provider, store.Source,
            "22222222-2222-4222-8222-222222222222", store.Id, "alice");
        Assert.True(await stores.AddAsync(owner, false, login, null, None));

        Assert.False(await stores.RemoveStoreAsync(owner, store, None));
        Assert.Equal(QuickUnlockMethod.Pin, stores.QuickMethod(owner, store));

        Assert.True(await stores.RemoveAsync(owner, Assert.Single((await stores.ListAsync(owner, None))!), None));
        Assert.True(await stores.RemoveStoreAsync(owner, store, None));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(owner, store));
    }

    [Fact]
    public async Task Quick_unlock_checks_biometrics_on_each_attempt_and_never_renews_its_deadline()
    {
        var clock = new QuickClock();
        var reader = new SiteReader();
        var sensor = new Biometric();
        using var stores = new WorkspaceCredentials(new InMemorySecretVault(), reader, sensor, timeProvider: clock);
        var store = await stores.AddStoreAsync(null, true, "Work", QuickBrowse.Provider, SiteReader.Account, None);
        Assert.NotNull(store);
        using var password = SecretMaterial.CopyFrom("synthetic"u8);
        async Task EnableAsync()
        {
            using var authentication = await stores.DiscoverAsync(null, store, QuickBrowse with { Browse = false }, password, null, null, None);
            Assert.True(await stores.EnableQuickUnlockAsync(null, store, authentication, QuickUnlockMethod.Biometric, null, None));
        }

        await EnableAsync();
        using var denied = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, QuickUnlockMethod.Biometric, null, None);
        Assert.Empty(denied.Entries);
        Assert.Equal(0, reader.Queries);
        sensor.Approve = true;
        clock.Minutes = 14;
        using var allowed = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, QuickUnlockMethod.Biometric, null, None);
        Assert.Single(allowed.Entries);
        Assert.Equal(2, sensor.Calls);
        clock.Minutes = 15;
        using var expired = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, QuickUnlockMethod.Biometric, null, None);
        Assert.Empty(expired.Entries);
        Assert.Equal(2, sensor.Calls);
        Assert.Equal(1, reader.Queries);
        await EnableAsync();
        stores.LockStore(null, store);
        Assert.True(await stores.UnlockStoreAsync(null, store, None));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
        await EnableAsync();
        stores.Lock();
        Assert.True(await stores.UnlockAsync(None));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
        await EnableAsync();
        _ = await stores.DisconnectAsync(null, store, None);
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
        await EnableAsync();
        Assert.True(await stores.RemoveStoreAsync(null, store, None));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
    }

    [Fact]
    public async Task One_approval_resumes_only_visible_biometric_stores_and_preserves_independent_locks()
    {
        var reader = new SiteReader { RotateSession = true };
        var sensor = new Biometric();
        var workspace = WorkspaceId.New();
        using var stores = new WorkspaceCredentials(new InMemorySecretVault(), reader, sensor);
        using var request = new CancellationTokenSource();
        async Task<CredentialStore> EnrollAsync(WorkspaceId? owner, string name, QuickUnlockMethod method)
        {
            var store = await stores.AddStoreAsync(owner, owner is null, name, QuickBrowse.Provider, SiteReader.Account, None);
            Assert.NotNull(store);
            using var password = SecretMaterial.CopyFrom("fixture"u8);
            using var pin = method == QuickUnlockMethod.Pin ? SecretMaterial.CopyFrom("012345"u8) : null;
            using var result = await stores.DiscoverAsync(owner, store, QuickBrowse with { Browse = false }, password, null, null, None);
            Assert.True(await stores.EnableQuickUnlockAsync(owner, store, result, method, pin, None));
            return store;
        }

        var oldPin = await EnrollAsync(workspace, "Older PIN", QuickUnlockMethod.Pin);
        var personal = await EnrollAsync(null, "Personal", QuickUnlockMethod.Biometric);
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(workspace, oldPin));
        var team = await EnrollAsync(workspace, "Team", QuickUnlockMethod.Biometric);
        var other = await EnrollAsync(WorkspaceId.New(), "Other", QuickUnlockMethod.Biometric);
        var pinOnly = await EnrollAsync(workspace, "PIN", QuickUnlockMethod.Pin);
        CredentialStore[] targets = [team, team, personal, other, pinOnly];
        Assert.Empty(await stores.UnlockBiometricStoresAsync(workspace, targets, Website.Authority, request.Token));
        Assert.Equal(1, sensor.Calls);
        Assert.Equal(0, reader.Queries);
        sensor.Approve = true;
        var results = await stores.UnlockBiometricStoresAsync(workspace, targets, Website.Authority, request.Token);
        try
        {
            Assert.Equal(2, sensor.Calls);
            Assert.Equal(2, reader.Queries);
            Assert.Equal(2, results.Count);
            foreach (var store in new[] { personal, team })
            {
                var candidate = Assert.Single(results[store].Entries);
                Assert.Equal(store.Id, candidate.SiteMatch?.Registration.StoreId);
                Assert.Equal(Website, candidate.SiteMatch?.Registration.Destination);
            }
        }
        finally
        {
            foreach (var result in results.Values)
            {
                result.Dispose();
            }
        }

        stores.LockStore(workspace, team);
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(workspace, team));
        Assert.Equal(QuickUnlockMethod.Biometric, stores.QuickMethod(workspace, personal));
        Assert.Equal(QuickUnlockMethod.Pin, stores.QuickMethod(workspace, pinOnly));
        _ = await stores.DisconnectAsync(workspace, personal, None);
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(workspace, pinOnly));
        Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(other.Owner, other));
    }

    [Fact]
    public async Task Keep_unlocked_requires_opt_in_and_expires_without_renewal()
    {
        var clock = new QuickClock();
        var reader = new SiteReader();
        using var stores = new WorkspaceCredentials(new InMemorySecretVault(), reader, timeProvider: clock);
        var store = await stores.AddStoreAsync(null, true, "Personal", QuickBrowse.Provider, SiteReader.Account, None);
        Assert.NotNull(store);
        using var password = SecretMaterial.CopyFrom("fixture"u8);
        using var proof = await stores.DiscoverAsync(null, store, QuickBrowse with { Browse = false }, password, null, null, None);
        const QuickUnlockMethod keep = QuickUnlockMethod.KeepUnlocked;
        using var denied = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, keep, null, None);
        Assert.Equal(CredentialDiscoveryStatus.UnlockFailed, denied.Status);
        Assert.True(await stores.EnableQuickUnlockAsync(null, store, proof, keep, null, None));
        clock.Minutes = 14;
        using var accepted = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, keep, null, None);
        Assert.Single(accepted.Entries);
        clock.Minutes = 15;
        using var expired = await stores.ResumeBitwardenAsync(null, store, QuickBrowse, keep, null, None);
        Assert.Empty(expired.Entries);
        Assert.Equal(1, reader.Queries);
    }

    private sealed class QuickClock : TimeProvider
    {
        public int Minutes { get; set; }
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMinutes(Minutes);
    }
}
