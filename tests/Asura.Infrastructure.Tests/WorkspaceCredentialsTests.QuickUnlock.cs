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

    private sealed class QuickClock : TimeProvider
    {
        public int Minutes { get; set; }
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMinutes(Minutes);
    }
}
