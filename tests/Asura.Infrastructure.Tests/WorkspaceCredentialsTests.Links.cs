using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    private const string DatabaseSettings = "Host=db.example.invalid;Database=reports;Username=reader";

    [Fact]
    public async Task Preference_is_bound_to_an_existing_workspace_profile_and_registration_without_opening_either_secret()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var owner = await SaveWorkspaceAsync(definitions, "Finance");
        var other = await SaveWorkspaceAsync(definitions, "Personal");
        var profile = await SaveDatabaseAsync(definitions, owner);
        var reader = new TestReader();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader, definitions: definitions, postgres: new PostgresProbe());
        var selected = await RegisterAsync(service, owner, DatabaseLogin(profile.Value));
        var candidate = service.LinkCandidate(owner, selected);
        Assert.NotNull(candidate);
        Assert.Null(service.LinkCandidate(null, selected));
        Assert.Null(service.LinkCandidate(other, selected with { Owner = null }));
        Assert.Null(service.LinkCandidate(owner, selected with { Registration = External }));
        Assert.Null(service.LinkCandidate(owner, selected with
        {
            Registration = selected.Registration with { Destination = candidate.Destination with { Username = "admin" } },
        }));
        Assert.False(await service.LinkAsync(owner, selected, candidate with { Revision = candidate.Revision + 1 }, None));
        Assert.False(await service.LinkAsync(owner, selected with { Id = SecretRef.New() }, candidate, None));
        Assert.True(await service.LinkAsync(owner, selected, candidate, None));
        Assert.False(await service.LinkAsync(owner, selected, candidate, None));
        var catalog = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(catalog);
        var linked = Assert.Single(catalog.Entries);
        var preference = Assert.Single(catalog.Links);
        Assert.True(preference.IsCurrent);
        Assert.Equal(selected.Id, preference.EntryId);
        Assert.Equal(profile.Revision, preference.Revision);
        Assert.Equal(profile.Value.Name, preference.Name);
        Assert.DoesNotContain(profile.Value.Name, preference.ToString(), StringComparison.Ordinal);
        Assert.False(await service.UnlinkAsync(other, linked, preference, None));
        Assert.False(await service.UnlinkAsync(owner, linked, preference with { Name = "forged" }, None));
        Assert.Empty(reader.Requests);
        using var approved = await service.ReadAsync(owner, linked, candidate.Destination, Password, null, None);
        Assert.NotNull(approved);
        Assert.Single(reader.Requests);
        Assert.True(await service.UnlinkAsync(owner, linked, preference, None));
        Assert.Empty((await service.ListCatalogAsync(owner, None))!.Links);
        Assert.Null(await service.ReadAsync(owner, linked, candidate.Destination, Password, null, None));
        var unlinked = Assert.Single((await service.ListAsync(owner, None))!);
        using var reviewed = await service.ReadAsync(owner, unlinked, candidate.Destination, Password, null, None);
        Assert.NotNull(reviewed);
        Assert.Equal(2, reader.Requests.Count);
    }

    [Fact]
    public async Task Revised_or_deleted_profile_invalidates_links_before_a_read_and_allows_unlinking()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var owner = await SaveWorkspaceAsync(definitions, "Finance");
        var original = await SaveDatabaseAsync(definitions, owner);
        var reader = new TestReader();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader, definitions: definitions, postgres: new PostgresProbe());
        var selected = await RegisterAsync(service, owner, DatabaseLogin(original.Value));
        var candidate = service.LinkCandidate(owner, selected);
        Assert.NotNull(candidate);
        Assert.True(await service.LinkAsync(owner, selected, candidate, None));
        var linked = Assert.Single((await service.ListAsync(owner, None))!);
        var changed = await SaveDatabaseAsync(definitions, owner, original);
        Assert.NotEqual(original.Revision, changed.Revision);
        Assert.Null(await service.ReadAsync(owner, linked, candidate.Destination, Password, null, None));
        var stale = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(stale);
        var oldLink = Assert.Single(stale.Links);
        Assert.False(oldLink.IsCurrent);
        Assert.True(await service.UnlinkAsync(owner, Assert.Single(stale.Entries), oldLink, None));
        Assert.False(await service.LinkAsync(owner, selected, candidate, None));
        var updated = service.LinkCandidate(owner, selected);
        Assert.NotNull(updated);
        Assert.True(await service.LinkAsync(owner, selected, updated, None));
        Assert.False(await service.UnlinkAsync(owner, Assert.Single(stale.Entries), oldLink, None));
        Assert.True((await definitions.DeleteAsync(changed.Value.Key, changed.Revision, None)).IsSuccess);
        Assert.Null(service.LinkCandidate(owner, selected));
        var missing = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(missing);
        Assert.False(Assert.Single(missing.Links).IsCurrent);
        Assert.Null(await service.ReadAsync(owner, Assert.Single(missing.Entries), candidate.Destination, Password, null, None));
        Assert.Empty(reader.Requests);
        Assert.True(await service.UnlinkAsync(owner, Assert.Single(missing.Entries), Assert.Single(missing.Links), None));
    }

    [Fact]
    public async Task Global_login_preferences_are_workspace_private_and_retired_after_login_removal()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var first = await SaveWorkspaceAsync(definitions, "Finance");
        var second = await SaveWorkspaceAsync(definitions, "Support");
        var profile = await SaveDatabaseAsync(definitions, null);
        var vault = new InMemorySecretVault();
        using var service = new WorkspaceCredentials(vault, new TestReader(), definitions: definitions, postgres: new PostgresProbe());
        Assert.True(await service.AddAsync(first, true, DatabaseLogin(profile.Value), null, None));
        var entry = Assert.Single((await service.ListAsync(first, None))!);
        Assert.Null(service.LinkCandidate(WorkspaceId.New(), entry));
        Assert.True(await service.LinkAsync(first, entry, service.LinkCandidate(first, entry)!, None));
        Assert.Empty((await service.ListCatalogAsync(second, None))!.Links);
        Assert.Empty((await service.ListCatalogAsync(null, None))!.Links);
        Assert.True(await service.LinkAsync(second, entry, service.LinkCandidate(second, entry)!, None));
        Assert.Equal(second, Assert.Single((await service.ListCatalogAsync(second, None))!.Links).Workspace);
        var firstEntry = Assert.Single((await service.ListAsync(first, None))!);
        Assert.Null(await service.ReadAsync(second, firstEntry, entry.Registration.Destination, Password, null, None));
        Assert.True(await service.RemoveAsync(first, firstEntry, None));
        await AssertEmptyAsync(vault, first);
        var remaining = await service.ListCatalogAsync(second, None);
        Assert.NotNull(remaining);
        Assert.Empty(remaining.Entries);
        Assert.Empty(remaining.Links);
        await AssertEmptyAsync(vault, second);
    }

    [Fact]
    public async Task One_preference_per_connection_and_unlink_during_approval_discards_the_result()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var owner = await SaveWorkspaceAsync(definitions, "Finance");
        var profile = await SaveDatabaseAsync(definitions, owner);
        var reader = new TestReader();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader, definitions: definitions, postgres: new PostgresProbe());
        var first = await RegisterAsync(service, owner, DatabaseLogin(profile.Value));
        Assert.True(await service.LinkAsync(owner, first, service.LinkCandidate(owner, first)!, None));
        Assert.True(await service.AddAsync(owner, false, first.Registration with { Label = "Another login" }, null, None));
        var catalog = await service.ListCatalogAsync(owner, None);
        Assert.NotNull(catalog);
        var linked = Assert.Single(catalog.Entries, e => e.Id == first.Id);
        var other = Assert.Single(catalog.Entries, e => e.Id != first.Id);
        Assert.False(await service.LinkAsync(owner, other, service.LinkCandidate(owner, other)!, None));
        reader.DuringRead = async () => Assert.True(await service.UnlinkAsync(owner, linked, Assert.Single(catalog.Links), None));
        Assert.Null(await service.ReadAsync(owner, linked, linked.Registration.Destination, Password, null, None));
        Assert.True(reader.Returned?.IsDisposed);
        Assert.Empty((await service.ListCatalogAsync(owner, None))!.Links);
    }

    [Fact]
    public async Task Unlinked_global_entry_still_requires_an_eligible_profile_in_the_current_workspace()
    {
        await using var temporary = TemporaryDatabase.Create();
        using var definitions = await CreateCatalogAsync(temporary.Database);
        var owner = await SaveWorkspaceAsync(definitions, "Finance");
        var other = await SaveWorkspaceAsync(definitions, "Personal");
        var profile = await SaveDatabaseAsync(definitions, owner);
        var reader = new TestReader();
        using var service = new WorkspaceCredentials(new InMemorySecretVault(), reader, definitions: definitions, postgres: new PostgresProbe());
        var login = DatabaseLogin(profile.Value);
        Assert.True(await service.AddAsync(owner, true, login, null, None));
        var entry = Assert.Single((await service.ListAsync(owner, None))!);
        Assert.Null(await service.ReadAsync(other, entry, login.Destination, Password, null, None));
        Assert.Null(await service.ReadAsync(null, entry, login.Destination, Password, null, None));
        Assert.Empty(reader.Requests);
        using var value = await service.ReadAsync(owner, entry, login.Destination, Password, null, None);
        Assert.NotNull(value);
        Assert.True((await definitions.DeleteAsync(profile.Value.Key, profile.Revision, None)).IsSuccess);
        Assert.Null(await service.ReadAsync(owner, entry, login.Destination, Password, null, None));
        Assert.Single(reader.Requests);
    }

    private static CredentialRegistration DatabaseLogin(DatabaseConnectionProfile profile) =>
        External with { Destination = new("db.example.invalid:5432", profile.Id.Value, "reports", "reader") };

    private static async Task<WorkspaceId> SaveWorkspaceAsync(DefinitionCatalog catalog, string name)
    {
        var owner = WorkspaceId.New();
        var result = await catalog.SaveWorkspaceAsync(new(owner, 1, name, null, null, []), null, None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return owner;
    }

    private static async Task<StoredDefinition<DatabaseConnectionProfile>> SaveDatabaseAsync(
        DefinitionCatalog catalog, WorkspaceId? owner, StoredDefinition<DatabaseConnectionProfile>? previous = null)
    {
        var profile = new DatabaseConnectionProfile(previous?.Value.Id ?? DatabaseConnectionProfileId.New(),
            1, previous is null ? "Reports" : "Revised reports", "postgres", DatabaseSettings)
        { OwnerWorkspaceId = owner };
        var result = await catalog.SaveDatabaseConnectionAsync(profile, previous?.Revision, None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value!;
    }

    private static async Task<DefinitionCatalog> CreateCatalogAsync(AsuraDatabase database)
    {
        await database.EnsureInitializedAsync(None);
        var time = TimeProvider.System;
        var definitions = new DefinitionCatalog(
            new SqliteDefinitionRepository<ConnectionProfile>(database, time),
            new SqliteDefinitionRepository<LayoutDefinition>(database, time),
            new SqliteDefinitionRepository<ScreenDefinition>(database, time),
            new SqliteDefinitionRepository<WorkspaceDefinition>(database, time),
            new SqliteDefinitionRepository<ThemePreference>(database, time),
            new SqliteDefinitionRepository<TerminalProfile>(database, time),
            new SqliteDefinitionRepository<KeymapProfile>(database, time),
            new SqliteDefinitionRepository<FileProviderProfile>(database, time),
            new SqliteDefinitionRepository<AiProviderProfile>(database, time),
            new SqliteDefinitionRepository<McpServerProfile>(database, time),
            new SqliteDefinitionRepository<QuickTerminalSettings>(database, time),
            databaseConnections: new SqliteDefinitionRepository<DatabaseConnectionProfile>(database, time));
        var result = await definitions.InitializeAsync(None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return definitions;
    }

    private sealed class PostgresProbe : IPostgresCredentialTest
    {
        public PostgresCredentialTarget? Describe(DatabaseConnectionProfile profile, string panelBinding, long revision) =>
            string.Equals(profile.ConnectionString, DatabaseSettings, StringComparison.Ordinal)
                ? new(profile, "db.example.invalid", 5432, "reports", "reader", panelBinding, revision) : null;

        public Task<bool> TestAsync(PostgresCredentialTarget target, SecretMaterial password,
            Func<CancellationToken, ValueTask<bool>> isCurrent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("A preference must not open a connection.");
    }
}
