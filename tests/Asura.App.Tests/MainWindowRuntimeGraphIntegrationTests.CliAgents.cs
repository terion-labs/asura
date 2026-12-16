using Asura.App.ViewModels;
using Asura.Application;
using Asura.Browser;
using Asura.Core;
using Asura.SessionHost;
using Asura.SessionHost.Tests;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Fact]
    public async Task CliAgentsFollowHiddenPanelsAndNavigateOldestBlockersAcrossWorkspaces()
    {
        await using var host = new InMemorySessionHostClient(
            new FakeTerminalSessionFactory(), new DesktopLifecyclePolicy(),
            browserPanelFactory: new BrowserPanelSessionFactory());
        using var model = CreateViewModel(host, CreateCatalogSnapshot());
        Assert.True(await model.OpenWorkspaceAsync(WorkspaceId));
        var first = model.RuntimeWorkspace!;
        var tab = first.Tabs[0];
        var agent = Assert.Single(tab.Panels.OfType<TerminalRuntimePanelViewModel>());
        await agent.Initialization;
        Assert.True(tab.CollapsePanel(agent.Id));
        Assert.True(await model.OpenWorkspaceAsync(SecondWorkspaceId));
        var other = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        await other.Initialization;

        var now = DateTimeOffset.UtcNow;
        var working = new TerminalActivityRecord("", TerminalActivityState.Working,
            TerminalActivitySource.Program, 1, now.AddMinutes(-1), App: "codex");
        var question = new TerminalActivityRecord("task/question", TerminalActivityState.Blocked,
            TerminalActivitySource.Program, 2, now.AddSeconds(-30), App: "codex", Kind: "question");
        agent.TerminalActivity.Apply(new(2, [working, question]));
        other.TerminalActivity.Apply(new(2, [question with { App = "claude-code", ChangedAtUtc = now }]));
        model.ShowCliAgents = true;
        model.CliByPriority = true;
        model.RefreshActivity();
        model.RefreshCliAgents();
        Assert.Equal(2, model.CliAgents.Count);
        var row = model.CliAgents[0];
        Assert.Same(agent, row.Panel);
        Assert.False(row.IsCurrent);
        Assert.True(row.IsCodex);
        Assert.True(model.CliAgents[1].IsCurrent);
        Assert.True(model.CliAgents[1].IsClaude);
        Assert.False(model.CanIncludeTerminal);
        Assert.True(model.HasCliFilter);
        Assert.Equal(1, first.LiveActivity.Blocked);
        Assert.Equal(1, first.LiveActivity.Running);
        Assert.Equal(string.Empty, row.Details);
        row.Expanded = true;
        Assert.Contains("task/question", row.Details, StringComparison.Ordinal);
        row.Name = "QA";
        row.Pinned = true;
        model.CliSearch = "QA";
        Assert.Same(row, Assert.Single(model.CliAgents));
        model.CliSearch = string.Empty;

        Assert.True(model.IsCurrentAgent(row));
        Assert.True(row.Blocked);
        Assert.True(await model.FocusNextCliAgentAsync());
        Assert.Same(agent, model.ActivePanel);
        model.RefreshCliAgents();
        Assert.True(row.IsCurrent);
        Assert.False(agent.IsCollapsed);
        Assert.Equal(1, agent.LiveActivity.Blocked);
        Assert.True(await model.FocusNextCliAgentAsync());
        Assert.Same(other, model.ActivePanel);
        agent.TerminalActivity.Apply(new(3, [working]));
        model.CliFilter = 1;
        Assert.Same(other, Assert.Single(model.CliAgents).Panel);
        model.CliFilter = 2;
        Assert.True(Assert.Single(model.CliAgents).Pinned);
        agent.TerminalActivity.Apply(new(4, []));
        Assert.False(await model.FocusCliAgentAsync(row));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CliLaunchChecksTargetBeforeAddingADedicatedTerminal(bool split)
    {
        var (client, _) = CreateSessionClient();
        var probe = new AgentLaunchRuntime();
        using var model = CreateViewModel(client, CreateCatalogSnapshot(), workspaceRuntimeServicesFactory: probe);
        Assert.True(await model.OpenWorkspaceAsync(WorkspaceId));
        var previous = model.ActivePanel;
        var tab = model.RuntimeWorkspace!.ActiveTab;
        var target = model.Connections.First(item => item.CanOpen);
        Assert.False(await model.LaunchCliAgentAsync(target, "unknown", string.Empty, string.Empty, split));
        Assert.Same(previous, model.ActivePanel);
        Assert.NotNull(probe.LastCommand);
        probe.ExitCode = 0;
        Assert.True(await model.LaunchCliAgentAsync(target, "claude", "--debug", "/project", split));
        var launched = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        Assert.NotSame(previous, launched);
        Assert.Equal(split, ReferenceEquals(tab, model.RuntimeWorkspace.ActiveTab));
        Assert.Equal("/project", launched.Connection.Startup.Directory);
        Assert.Equal("claude \"--debug\"", Assert.Single(launched.StartupCommands));
        Assert.Equal(target.Id, probe.LastCommand.Connection.Id);
        await launched.Initialization;
        Assert.Equal("Claude Code", CliAgentRow.Identify(launched.TerminalActivity));
    }

    private sealed class AgentLaunchRuntime : IWorkspaceRuntimeServicesFactory, IConnectionCommandExecutor
    {
        public int ExitCode { get; set; } = 1;
        public ConnectionCommand? LastCommand { get; private set; }

        public WorkspaceRuntimeServices Create(WorkspaceRuntimeServicesRequest request) =>
            new(request.HostServices.Backends with { CommandExecutor = this }, request.HostServices.NetworkRoute);

        public ValueTask<ConnectionCommandResult> ExecuteAsync(ConnectionCommand request, CancellationToken cancellationToken)
        {
            LastCommand = request;
            return ValueTask.FromResult(new ConnectionCommandResult(ConnectionCommandOutcome.Exited, ExitCode, string.Empty));
        }

        public ValueTask<ConnectionBinaryCommandResult> ExecuteBinaryAsync(
            ConnectionBinaryCommand request,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<ConnectionStreamingCommandResult<T>> ExecuteStreamingAsync<T>(
            ConnectionBinaryCommand request,
            Func<Stream, CancellationToken, ValueTask<T>> consumeOutput,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
