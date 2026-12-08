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
        Assert.Null(viewModel.OperationError);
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
