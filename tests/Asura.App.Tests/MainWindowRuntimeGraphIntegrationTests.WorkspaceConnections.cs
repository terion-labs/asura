using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    /// <summary>
    /// A connection that belongs to a workspace is offered in that workspace
    /// and nowhere else; Settings keeps listing the shared ones whichever
    /// workspace is in front.
    /// </summary>
    [Fact]
    public async Task The_workspace_in_front_lists_its_own_connections_and_not_anothers()
    {
        var (client, _) = CreateSessionClient();
        using var viewModel = CreateViewModel(client, CatalogWithOwnedConnections());

        // No workspace in front: the shared connection only.
        Assert.Equal(
            ["Local"],
            viewModel.Connections.Select(item => item.Name),
            StringComparer.Ordinal);

        Assert.True(await viewModel.OpenWorkspaceAsync(WorkspaceId));
        Assert.Equal(
            ["First only", "Local"],
            viewModel.Connections.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.Equal(
            ["First only", "Local"],
            viewModel.SavedConnectionShortcuts.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.DoesNotContain(
            viewModel.PanelConnectionOptions,
            option => string.Equals(option.Name, "Second only", StringComparison.Ordinal));

        Assert.True(await viewModel.OpenWorkspaceAsync(SecondWorkspaceId));
        Assert.Equal(
            ["Local", "Second only"],
            viewModel.Connections.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.DoesNotContain(
            viewModel.PanelConnectionOptions,
            option => string.Equals(option.Name, "First only", StringComparison.Ordinal));

        // Settings › Connections, and each workspace's own tab.
        Assert.Equal(
            ["Local"],
            viewModel.Launcher.FilteredConnections.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.Equal(
            "First only",
            Assert.Single(viewModel.Launcher.OwnedBy(WorkspaceId)).Name);
        Assert.Equal(
            ["Runtime graph", "Runtime graph second"],
            viewModel.WorkspacesWithOwnConnections.Select(link => link.Name),
            StringComparer.Ordinal);
        // Finding a connection by id reads every connection, whichever
        // workspace is in front. Security & Secrets stores credentials for
        // the shared ones; a workspace's own are stored from its settings.
        Assert.Equal(
            ["First only", "Local", "Second only"],
            viewModel.EveryTerminalConnection.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.Equal(
            ["Local"],
            viewModel.SharedTerminalConnections.Select(item => item.Name),
            StringComparer.Ordinal);
        Assert.Null(viewModel.OperationError);
    }

    /// <summary>
    /// Ownership decides where a connection is listed, not whether its id
    /// resolves: a recent session, a saved workspace or a moved tab that
    /// names a connection opens it whichever workspace is in front.
    /// </summary>
    [Fact]
    public async Task A_connection_opens_by_id_while_another_workspace_is_in_front()
    {
        var (client, _) = CreateSessionClient();
        using var viewModel = CreateViewModel(client, CatalogWithOwnedConnections());
        Assert.True(await viewModel.OpenWorkspaceAsync(SecondWorkspaceId));
        Assert.DoesNotContain(
            viewModel.Connections,
            item => string.Equals(item.Name, "First only", StringComparison.Ordinal));

        Assert.True(await viewModel.OpenConnectionAsync(new ConnectionId("first-only")));

        Assert.Null(viewModel.OperationError);
        var opened = Assert.IsType<RuntimeWorkspaceViewModel>(viewModel.RuntimeWorkspace);
        Assert.Equal("First only", Assert.Single(opened.Connections).Name);
    }

    /// <summary>
    /// The file providers that run cover every workspace. One workspace does
    /// not list a provider saved for another, nor the files of an SSH
    /// connection another keeps to itself.
    /// </summary>
    [Fact]
    public void A_workspace_does_not_list_anothers_file_providers()
    {
        var ssh = new ConnectionProfile(
            new ConnectionId("second-ssh"),
            ConnectionProfile.CurrentSchemaVersion,
            "Second SSH",
            new ConnectionEndpoint.Ssh("host.example", username: "deploy"),
            new ConnectionAuthentication.SshAgent(),
            ConnectionStartup.Default,
            ConnectionKeepAlive.Disabled,
            SshHostKeyPolicy.Strict)
        {
            OwnerWorkspaceId = SecondWorkspaceId,
        };
        var bucket = new FileProviderProfile(
            new FileProviderProfileId("files.second-bucket"),
            FileProviderProfile.CurrentSchemaVersion,
            "Second bucket",
            new FileProviderConfiguration.S3("bucket"))
        {
            OwnerWorkspaceId = SecondWorkspaceId,
        };
        var shared = new FileProviderProfile(
            new FileProviderProfileId("files.shared-bucket"),
            FileProviderProfile.CurrentSchemaVersion,
            "Shared bucket",
            new FileProviderConfiguration.S3("shared"));
        var snapshot = CreateCatalogSnapshot();
        var catalog = snapshot with
        {
            Connections = [.. snapshot.Connections, Store(ssh)],
            FileProviderProfiles = [.. snapshot.FileProviderProfiles, Store(bucket), Store(shared)],
        };

        Assert.Equal(
            [ConnectionFileProviderProfiles.Id(ssh.Id).Value, bucket.Id.Value],
            MainWindowViewModel
                .FileProvidersListedElsewhere(catalog, catalog.VisibleIn(WorkspaceId))
                .Order(StringComparer.Ordinal),
            StringComparer.Ordinal);
        Assert.Empty(MainWindowViewModel.FileProvidersListedElsewhere(
            catalog,
            catalog.VisibleIn(SecondWorkspaceId)));
    }

    /// <summary>
    /// An agent works in its own workspace. It is offered that workspace's
    /// connections, not the ones another workspace keeps to itself.
    /// </summary>
    [Fact]
    public async Task An_agent_is_not_offered_another_workspaces_connections()
    {
        var provider = CreateAgentProvider();
        using var profiles = new FixedAiProfileRuntime([provider]);
        var factory = new RecordingAgentWorkspaceRuntimeFactory();
        var (client, recorder) = CreateSessionClient();
        recorder.AcceptBrowserSessions = true;
        recorder.AcceptTerminalSessions = true;
        using var viewModel = CreateViewModel(
            client,
            CatalogWithOwnedConnections(),
            aiProfiles: profiles,
            browserRendererFactory: new RecordingBrowserRendererViewFactory(),
            agentRuntimeFactory: factory);
        Assert.True(await viewModel.OpenLocalBrowserWorkspaceAsync());
        var workspace = Assert.IsType<RuntimeWorkspaceViewModel>(viewModel.RuntimeWorkspace);
        var port = Assert.IsAssignableFrom<IAgentWorkspaceLayoutMutationPort>(
            Assert.Single(factory.CreatedRuntimes).LayoutPort);

        var listed = Assert.IsType<AgentWorkspaceLayoutMutationResult.Observed>(
            await port.MutateAsync(
                new AgentWorkspaceLayoutRequest.ConnectionList(),
                workspace.HostRevision,
                default));

        Assert.Contains(
            listed.Connections,
            connection => string.Equals(connection.Name, "Local", StringComparison.Ordinal));
        Assert.DoesNotContain(
            listed.Connections,
            connection => connection.Name.EndsWith("only", StringComparison.Ordinal));
    }

    /// <summary>
    /// A panel that names no connection gets the local one its own workspace
    /// lists. A workspace is built before it comes to the front, so the
    /// default must not be read from the workspace being left: that would
    /// hand one workspace a connection another keeps to itself, and change
    /// with whatever happened to be open.
    /// </summary>
    [Fact]
    public async Task A_workspace_opens_its_default_terminal_over_its_own_local_connection()
    {
        var (client, _) = CreateSessionClient();
        var snapshot = CatalogWithOwnedConnections();
        // No local connection is shared: each workspace has only its own.
        using var viewModel = CreateViewModel(client, snapshot with
        {
            Connections = [.. snapshot.Connections.Where(item => item.Value.OwnerWorkspaceId is not null)],
        });
        Assert.True(await viewModel.OpenWorkspaceAsync(WorkspaceId));

        Assert.True(await viewModel.OpenWorkspaceAsync(SecondWorkspaceId));

        Assert.Null(viewModel.OperationError);
        var terminal = Assert.IsType<TerminalRuntimePanelViewModel>(
            Assert.Single(viewModel.RuntimeWorkspace!.Tabs[0].Panels));
        Assert.Equal(new ConnectionId("second-only"), terminal.ConnectionId);
    }

    private static DefinitionCatalogSnapshot CatalogWithOwnedConnections()
    {
        var snapshot = CreateCatalogSnapshot();
        return snapshot with
        {
            Connections =
            [
                .. snapshot.Connections,
                Store(OwnedLocalConnection("first-only", "First only", WorkspaceId)),
                Store(OwnedLocalConnection("second-only", "Second only", SecondWorkspaceId)),
            ],
        };
    }

    private static ConnectionProfile OwnedLocalConnection(
        string id,
        string name,
        WorkspaceId owner) =>
        new(
            new ConnectionId(id),
            ConnectionProfile.CurrentSchemaVersion,
            name,
            new ConnectionEndpoint.Local("/bin/sh"),
            new ConnectionAuthentication.None(),
            ConnectionStartup.Default,
            ConnectionKeepAlive.Disabled,
            SshHostKeyPolicy.NotApplicable)
        {
            OwnerWorkspaceId = owner,
        };
}
