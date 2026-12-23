using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    [Fact]
    public async Task Locked_store_hides_entries_and_preferences_but_other_stores_continue_to_work()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var owner = await SaveWorkspaceAsync(definitions, "Finance");
        var profile = await SaveDatabaseAsync(definitions, owner);
        var reader = new TestReader();
        var biometric = new Biometric();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader, biometric,
            definitions: definitions, postgres: new PostgresProbe());
        var store = await service.AddStoreAsync(owner, false, "Private", External.Provider, External.Source, None);
        Assert.NotNull(store);
        var original = await RegisterAsync(service, owner, DatabaseLogin(profile.Value) with { StoreId = store.Id });
        var candidate = service.LinkCandidate(owner, original);
        Assert.NotNull(candidate);
        Assert.True(await service.LinkAsync(owner, original, candidate, None));
        var unlocked = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(unlocked);
        var entry = Assert.Single(unlocked.Entries);
        var preference = Assert.Single(unlocked.Links);
        var shared = await service.AddStoreAsync(owner, true, "Shared", External.Provider, External.Source, None);
        Assert.NotNull(shared);
        Assert.True(await service.AddAsync(owner, true, External with { StoreId = shared.Id }, null, null, None));

        service.LockStore(WorkspaceId.New(), store);
        Assert.False(service.IsStoreLocked(store.Id));
        service.LockStore(owner, store);
        Assert.True(service.IsStoreLocked(store.Id));
        Assert.False(service.IsLocked);
        Assert.False(service.IsStoreLocked(shared.Id));
        var locked = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(locked);
        Assert.Contains(store, locked.Stores);
        Assert.Empty(locked.Links);
        var available = Assert.Single(locked.Entries);
        Assert.Equal(shared.Id, WorkspaceCredentials.StoreIdFor(available));
        Assert.Null(service.LinkCandidate(owner, entry));
        Assert.False(await service.LinkAsync(owner, entry, candidate, None));
        Assert.False(await service.UnlinkAsync(owner, entry, preference, None));
        Assert.Null(await service.ReadAsync(owner, entry, entry.Registration.Destination, Password, null, None));
        Assert.False(await service.AddAsync(owner, false, entry.Registration, null, null, None));
        Assert.False(await service.UpdateAsync(owner, entry, entry.Registration, null, null, false, None));
        Assert.False(await service.RemoveAsync(owner, entry, None));
        Assert.Empty(reader.Requests);
        using var value = await service.ReadAsync(owner, available, Website, Password, null, None);
        Assert.NotNull(value);
        Assert.Single(reader.Requests);

        Assert.False(await service.UnlockStoreAsync(WorkspaceId.New(), store, None));
        Assert.Equal(0, biometric.Calls);
        Assert.False(await service.UnlockStoreAsync(owner, store, None));
        Assert.True(service.IsStoreLocked(store.Id));
        biometric.Approve = true;
        Assert.True(await service.UnlockStoreAsync(owner, store, None));
        Assert.False(service.IsStoreLocked(store.Id));
        var restored = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(restored);
        Assert.Equal(preference, Assert.Single(restored.Links));
        Assert.Contains(entry, restored.Entries);
        Assert.Equal(2, biometric.Calls);
    }

    [Fact]
    public async Task Locking_a_legacy_store_revokes_in_flight_approval_even_when_immediately_reopened()
    {
        var reader = new TestReader();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var owner = WorkspaceId.New();
        var entry = await RegisterAsync(service, owner, External);
        var store = Assert.Single((await service.ListStoresAsync(owner, None))!);
        Assert.True(store.IsImplicit);
        reader.DuringRead = async () =>
        {
            service.LockStore(owner, store);
            Assert.Empty((await service.ListAsync(owner, None))!);
            Assert.True(await service.UnlockStoreAsync(owner, store, None));
        };

        Assert.Null(await service.ReadAsync(owner, entry, Website, Password, null, None));
        Assert.True(reader.Returned?.IsDisposed);
        Assert.False(service.IsStoreLocked(store.Id));
        Assert.Equal(entry, Assert.Single((await service.ListAsync(owner, None))!));
    }
}
