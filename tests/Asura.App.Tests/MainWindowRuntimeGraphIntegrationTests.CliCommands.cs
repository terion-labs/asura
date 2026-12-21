using System.Text.Json;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    private sealed class RecordingChannel : ICliAgentChannel
    {
        public List<Func<string[], CancellationToken, Task<CliResponse>>> Calls { get; } = [];

        public IReadOnlyDictionary<string, string> Register(
            Func<string[], CancellationToken, Task<CliResponse>> handle, CancellationToken lifetime)
        {
            Calls.Add(handle);
            return new Dictionary<string, string>(StringComparer.Ordinal) { ["ASURA_CLI"] = "fixture" };
        }
    }

    private sealed partial class RecordingGovernedAgentRuntime : ICliWorkspaceTools
    {
        public Func<string, JsonElement, CancellationToken, ValueTask<CliResponse>>? Invoke { get; set; }

        public ValueTask<CliResponse> DescribeAsync(string? name, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new CliResponse(true, "[]"));

        public ValueTask<CliResponse> InvokeAsync(string name, JsonElement arguments, CancellationToken cancellationToken, CliTerminalDelivery? delivery = null) =>
            Invoke!(name, arguments, cancellationToken);
    }

    [Fact]
    public async Task CliCommandsRequireLocalAgentEvidenceAndRouteWorkerMessagesUntilPromptReturns()
    {
        var (host, recorder) = CreateSessionClient();
        recorder.AcceptTerminalSessions = true;
        var channel = new RecordingChannel();
        using var profiles = new FixedAiProfileRuntime([]);
        var defaults = new AgentPolicyCoordinator(new MemoryAgentPolicyStore());
        await defaults.InitializeAsync(CancellationToken.None);
        var factory = new RecordingAgentWorkspaceRuntimeFactory();
        using var model = CreateViewModel(host, CreateCatalogSnapshot(), aiProfiles: profiles,
            agentRuntimeFactory: factory, cliAgentChannel: channel, agentPolicyCoordinator: defaults);
        Assert.True(await model.OpenWorkspaceAsync(WorkspaceId));
        var panel = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        await panel.Initialization;
        await WaitForAsync(() => panel.HasObservedActiveSession);
        var session = panel.SessionRequest!;
        Assert.Equal("fixture", session.Launch.Environment["ASURA_CLI"]);
        var call = channel.Calls[0];
        var token = CancellationToken.None;
        Assert.True((await call(["whoami"], token)).Success);
        var idle = new TerminalActivityRecord("", TerminalActivityState.Idle,
            TerminalActivitySource.Program, 1, DateTimeOffset.UtcNow, App: "codex");
        panel.TerminalActivity.Apply(new(1, [idle], ForegroundProgram: "cat"));
        Assert.Equal(CliResponse.Error("access_disabled"), await call(["tools", "list"], token));
        Assert.Equal(CliResponse.Error("access_disabled"), await call(["panels", "check", "before", "panel:one"], token));
        panel.TerminalActivity.Apply(new(2, [idle], ForegroundProgram: "codex"));
        Assert.Contains("\"enabled\":true", (await call(["whoami"], token)).Json, StringComparison.Ordinal);
        Assert.Empty(factory.CreatedRuntimes);
        Assert.True((await call(["tools", "list"], token)).Success);
        model.ShowCliAgents = true;
        model.RefreshCliAgents();
        var row = Assert.Single(model.CliAgents);
        Assert.True(row.HasToolAccess);
        var runtime = Assert.Single(factory.CreatedRuntimes);
        var preview = await call(["panels", "check", "preview", "panel:" + panel.Id.Value], token);
        Assert.True(preview.Success);
        Assert.Contains(panel.Id.Value, preview.Json, StringComparison.Ordinal);
        var port = runtime.LayoutPort!;
        var scope = new AgentTarget.Workspace(port.WindowId, port.WorkspaceId);
        Assert.Null(await port.ResolveExternalPolicyAsync(scope, [], token));
        Assert.Equal(AgentPolicy.Default, await port.ResolveCliPolicyAsync(scope, [], token));
        Assert.Null(defaults.Policy);
        var texts = new List<string>();
        var waits = 0;
        runtime.Invoke = async (name, arguments, cancellationToken) =>
        {
            if (string.Equals(name, BuiltInAgentTools.TabCreate, StringComparison.Ordinal))
            {
                Assert.True(await model.AddLocalTerminalTabAsync(cancellationToken));
                var created = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
                await created.Initialization;
                await WaitForAsync(() => created.HasObservedActiveSession);
                return new(true, $$"""{"panel_id":"{{created.Id.Value}}","panel_ready":true}""");
            }

            if (string.Equals(name, BuiltInAgentTools.TerminalWait, StringComparison.Ordinal))
            {
                Assert.Equal(model.ActivePanel!.Id.Value, arguments.GetProperty("panel_id").GetString());
                waits++;
                Assert.Empty(texts);
                return new(true, waits == 1
                    ? """{"wait_outcome":"stable","text":"   "}"""
                    : """{"wait_outcome":"stable","text":"$ "}""");
            }

            Assert.Equal(BuiltInAgentTools.TerminalSubmitText, name);
            var target = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
            Assert.Equal(target.Id.Value, arguments.GetProperty("panel_id").GetString());
            texts.Add(arguments.GetProperty("text").GetString()!);
            return new(true, "{}");
        };
        Assert.True((await call(["agent", "limits", "1", "1"], token)).Success);
        Assert.False((await call(["agent", "limits", "2", "1"], token)).Success);
        var receipt = await call(["agent", "run", "claude", "--name", "review"], token);
        Assert.True(receipt.Success, receipt.Json);
        Assert.Contains("ASURA_CLAUDE_MCP", Assert.Single(texts), StringComparison.Ordinal);
        Assert.Equal(2, waits);
        var child = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        Assert.NotSame(panel, child);
        Assert.Equal(CliResponse.Error("worker_limit"), await call(["agent", "run", "codex"], token));
        Assert.True(model.CliAgents[1].IsWorker);
        child.TerminalActivity.Apply(new(1, [idle with { App = "claude-code" }], ForegroundProgram: "claude"));
        Assert.True((await call(["agent", "send", "review", "Review changes"], token)).Success);
        Assert.Contains("pending", (await call(["agents", "list"], token)).Json, StringComparison.Ordinal);
        Assert.Equal(2, texts.Count);
        Assert.Contains("Review changes", texts[1], StringComparison.Ordinal);
        child.TerminalActivity.Apply(new(2, [idle with { State = TerminalActivityState.Blocked }]));
        Assert.False((await call(["agent", "send", "review", "yes"], token)).Success);
        Assert.Equal(2, texts.Count);
        var reply = channel.Calls[^1];
        Assert.True((await call(["agent", "post", "review", "Check later"], token)).Success);
        Assert.Contains("Check later", (await reply(["agent", "inbox"], token)).Json, StringComparison.Ordinal);
        Assert.True((await reply(["agent", "reply", "Looks good"], token)).Success);
        var inbox = await call(["agent", "wait", "--children", "any"], token);
        Assert.Contains("Looks good", inbox.Json, StringComparison.Ordinal);
        Assert.Contains("blocked", inbox.Json, StringComparison.Ordinal);
        Assert.Equal("[]", (await call(["agent", "inbox"], token)).Json);
        Assert.Contains("Looks good", (await call(["agent", "history"], token)).Json, StringComparison.Ordinal);
        panel.TerminalActivity.Apply(new(3, [], PromptRevision: 3));
        child.TerminalActivity.Apply(new(3, [], PromptRevision: 3));
        child.TerminalActivity.Apply(new(4, [idle], PromptRevision: 3, ForegroundProgram: "codex"));
        Assert.Null(await port.ResolveCliPolicyAsync(scope, [], token));
        Assert.Equal(CliResponse.Error("access_disabled"), await reply(["tools", "list"], token));
        Assert.Equal(CliResponse.Error("access_disabled"), await call(["tools", "list"], token));
    }

    [Fact]
    public async Task IncludedLocalTerminalCanOptOutUntilExplicitlyEnabledAgain()
    {
        var (host, recorder) = CreateSessionClient();
        recorder.AcceptTerminalSessions = true;
        var channel = new RecordingChannel();
        using var model = CreateViewModel(host, CreateCatalogSnapshot(), cliAgentChannel: channel);
        Assert.True(await model.OpenWorkspaceAsync(WorkspaceId));
        var panel = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        await panel.Initialization;
        await WaitForAsync(() => panel.HasObservedActiveSession);
        var call = channel.Calls[0];
        var token = CancellationToken.None;
        Assert.Equal(CliResponse.Error("access_disabled"), await call(["agents", "list"], token));
        model.ShowCliAgents = true;
        model.IncludeCurrentTerminal();
        var row = Assert.Single(model.CliAgents);
        Assert.True(row.HasToolAccess);
        Assert.True((await call(["agents", "list"], token)).Success);
        model.SetCliAccess(row, false);
        panel.TerminalActivity.Apply(new(1, [], PromptRevision: 1));
        var idle = new TerminalActivityRecord("", TerminalActivityState.Idle,
            TerminalActivitySource.Program, 2, DateTimeOffset.UtcNow, App: "codex");
        panel.TerminalActivity.Apply(new(2, [idle], PromptRevision: 1, ForegroundProgram: "codex"));
        model.RefreshCliAgents();
        Assert.False(row.HasToolAccess);
        Assert.Equal(CliResponse.Error("access_disabled"), await call(["agents", "list"], token));
        model.SetCliAccess(row, true);
        Assert.True(row.HasToolAccess);
        Assert.True((await call(["agents", "list"], token)).Success);
    }

    [Fact]
    public void CliWorkerOptionsDoNotAcceptShellOverridesOrAmbiguousInput()
    {
        var codex = CliAgentRegistry.FindBuiltIn("codex")!;
        Assert.Equal("--no-daemon", codex.LaunchArguments(BuiltInConnections.Local.Id));
        Assert.Empty(codex.LaunchArguments(null));
        Assert.Null(MainWindowViewModel.WorkerOptions.Parse(["agent", "run", "codex", "--exec", "anything"]));
        Assert.Null(MainWindowViewModel.WorkerOptions.Parse(["agent", "run", "codex", "--split", "other"]));
        Assert.Null(MainWindowViewModel.WorkerOptions.Parse(["agent", "run", "codex", "--name", "a", "--name", "b"]));
        Assert.Null(MainWindowViewModel.WorkerOptions.Parse(["agent", "run", "codex", "--task", "\u001b"]));
        Assert.Equal("right", MainWindowViewModel.WorkerOptions.Parse(["agent", "run", "codex", "--background"])?.Split);
    }
}
