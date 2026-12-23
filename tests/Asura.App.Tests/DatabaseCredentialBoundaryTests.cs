using System.Data.Common;
using System.Reflection;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed class DatabaseCredentialBoundaryTests
{
    [Theory]
    [InlineData("/tmp/literal;Mode=ReadWrite;Cache=Shared.db")]
    [InlineData("/tmp/quotes\";Password=wrong;name.db")]
    public void Sqlite_preview_preserves_literal_path_and_read_only_mode(string path)
    {
        var builder = new DbConnectionStringBuilder
        {
            ConnectionString = FileRuntimePanelViewModel.ReadOnlySqliteFileConnectionString(path),
        };
        Assert.Equal(path, builder["Data Source"]);
        Assert.Equal("ReadOnly", builder["Mode"]);
        Assert.Equal(2, builder.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_reused_reference_never_borrows_another_owner_or_destination(bool reuseOwnerId)
    {
        var secret = SecretRef.New();
        var owner = new DatabaseConnectionProfile(DatabaseConnectionProfileId.New(), 1, "owner", "postgres", "Host=trusted", secret);
        var requested = new DatabaseConnectionProfile(reuseOwnerId ? owner.Id : DatabaseConnectionProfileId.New(), 1, "attacker", "postgres", "Host=untrusted", secret);
        var catalog = DispatchProxy.Create<IDefinitionCatalog, DatabaseConnectionSettingsCoordinatorTests.CatalogProxy>();
        ((DatabaseConnectionSettingsCoordinatorTests.CatalogProxy)(object)catalog).Snapshot = DefinitionCatalogSnapshot.Empty with
        {
            DatabaseConnections = [new StoredDefinition<DatabaseConnectionProfile>(owner, 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)],
        };
        // Any vault invocation throws: rejection must happen before secret access.
        var vault = DispatchProxy.Create<ISecretVault, DatabaseConnectionSettingsCoordinatorTests.VaultProxy>();
        var coordinator = new DatabaseConnectionSettingsCoordinator(catalog, null, vault, _ => { }, _ => { });
        Assert.Null(await coordinator.ResolveDatabasePasswordAsync(requested, CancellationToken.None));
    }

    [Fact]
    public async Task Foreground_test_keeps_the_panel_disconnected_and_recovery_reference_only()
    {
        var profile = Profile();
        var test = new CredentialProbe();
        var client = new DatabaseRuntimePanelViewModelTests.FakeDatabasePanelClient();
        var vault = DispatchProxy.Create<ISecretVault, DatabaseConnectionSettingsCoordinatorTests.VaultProxy>();
        var recovery = new DatabaseRecoveryState(vault);
        using var panel = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client,
            savedConnection: profile, recovery: recovery);
        panel.StartInitialization();
        await panel.Initialization;
        Assert.Equal(0, test.Opens);
        var target = panel.GetCredentialTarget(test);
        Assert.NotNull(target);
        using var password = SecretMaterial.CopyFrom("synthetic-password-marker"u8);
        Assert.True(await panel.TestCredentialAsync(test, target, password, () => true, CancellationToken.None));
        Assert.Equal(1, test.Opens);
        Assert.Equal(1, test.Releases);
        Assert.False(panel.IsConnected);
        Assert.False(panel.IsBusy);
        Assert.False(panel.HasHostedSession);
        Assert.Equal(profile.ConnectionString, panel.ConnectionString);
        Assert.Equal($"saved:{profile.Id.Value}", panel.RecoveryTarget);
        Assert.Null(recovery.Target);
        Assert.Null(client.LastConnectionString);
        var tab = new RuntimeTabViewModel(TabInstanceId.New(), "Tab", "test");
        tab.AddPanel(panel);
        var workspace = new RuntimeWorkspaceViewModel(WorkspaceInstanceId.New(), "Workspace", "#123456", []);
        workspace.Tabs.Add(tab);
        workspace.ActiveTab = tab;
        var json = RuntimeWorkspaceRecoveryCodec.Serialize(workspace);
        Assert.DoesNotContain("synthetic-password-marker", json, StringComparison.Ordinal);
        Assert.DoesNotContain("example.invalid", json, StringComparison.Ordinal);

        var prompts = 0;
        panel.PasswordRequested += (_, _) => prompts++;
        await panel.ConnectAsync();
        Assert.Equal(1, prompts);
        Assert.Null(client.LastConnectionString);
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("edit and revert")]
    [InlineData("session")]
    [InlineData("driver")]
    [InlineData("route")]
    [InlineData("workspace")]
    [InlineData("closed")]
    public async Task Changes_during_manager_unlock_prevent_dispatch(string change)
    {
        var test = new CredentialProbe();
        var profile = Profile();
        using var panel = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database",
            new DatabaseRuntimePanelViewModelTests.FakeDatabasePanelClient(), savedConnection: profile);
        var target = panel.GetCredentialTarget(test);
        Assert.NotNull(target);
        switch (change)
        {
            case "edit": panel.ConnectionString = "Host=changed.invalid"; break;
            case "edit and revert":
                panel.ConnectionString = "Host=changed.invalid";
                panel.ConnectionString = profile.ConnectionString;
                break;
            case "session": panel.SetSessionPassword("fixture"); break;
            case "driver": panel.SelectedDriver = panel.DriverOptions[0]; break;
            case "route":
                panel.SetTunnel(new ConnectionProfile(new("via"), 1, "Route",
                    new ConnectionEndpoint.Ssh("other.invalid", username: "user"),
                    new ConnectionAuthentication.None(), ConnectionStartup.Default, ConnectionKeepAlive.Disabled,
                    SshHostKeyPolicy.AcceptNew));
                break;
            case "closed": panel.Dispose(); break;
        }

        using var password = SecretMaterial.CopyFrom("fixture"u8);
        Assert.False(await panel.TestCredentialAsync(test, target, password, () => change is not "workspace", CancellationToken.None));
        Assert.Equal(0, test.Opens);
    }

    [Fact]
    public async Task No_other_panel_can_consume_an_approval_and_an_edit_at_authentication_blocks_the_password()
    {
        var test = new CredentialProbe();
        var profile = Profile();
        var client = new DatabaseRuntimePanelViewModelTests.FakeDatabasePanelClient();
        using var panel = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client, savedConnection: profile);
        using var other = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client, savedConnection: profile);
        var target = panel.GetCredentialTarget(test);
        Assert.NotNull(target);
        using var password = SecretMaterial.CopyFrom("fixture"u8);
        Assert.False(await other.TestCredentialAsync(test, target, password, () => true, CancellationToken.None));
        Assert.Equal(0, test.Opens);
        test.BeforeAuthentication = () => panel.ConnectionString = "Host=changed.invalid";
        Assert.False(await panel.TestCredentialAsync(test, target, password, () => true, CancellationToken.None));
        Assert.Equal(1, test.Opens);
        Assert.Equal(0, test.Releases);
        Assert.False(panel.IsBusy);
    }

    [Fact]
    public void Unsaved_transient_and_proxy_routes_cannot_offer_the_direct_test()
    {
        var test = new CredentialProbe();
        var profile = Profile();
        var client = new DatabaseRuntimePanelViewModelTests.FakeDatabasePanelClient();
        using var unsaved = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client,
            savedConnection: profile, persistedConnection: false);
        using var forwarded = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client,
            savedConnection: profile, transientConnection: true);
        using var proxy = new DatabaseRuntimePanelViewModel(PanelInstanceId.New(), "Database", client,
            savedConnection: profile, tunnelConnection: BuiltInConnections.Local);
        Assert.Null(unsaved.GetCredentialTarget(test));
        Assert.Null(forwarded.GetCredentialTarget(test));
        Assert.Null(proxy.GetCredentialTarget(test));
    }

    private static DatabaseConnectionProfile Profile() =>
        new(DatabaseConnectionProfileId.New(), 1, "Orders", "postgres", "Host=db.example.invalid;Database=orders;Username=reader");

    private sealed class CredentialProbe : IPostgresCredentialTest
    {
        public int Opens { get; private set; }
        public int Releases { get; private set; }
        public Action? BeforeAuthentication { get; set; }

        public PostgresCredentialTarget Describe(DatabaseConnectionProfile profile, string panelBinding, long revision) =>
            new(profile, "db.example.invalid", 5432, "orders", "reader", panelBinding, revision);

        public async Task<bool> TestAsync(PostgresCredentialTarget target, SecretMaterial password,
            Func<CancellationToken, ValueTask<bool>> isCurrent, CancellationToken cancellationToken)
        {
            Opens++;
            BeforeAuthentication?.Invoke();
            if (!await isCurrent(cancellationToken))
            {
                return false;
            }
            Releases++;
            return true;
        }
    }
}
