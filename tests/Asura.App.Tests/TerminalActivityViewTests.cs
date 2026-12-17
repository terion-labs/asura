using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.Tests;

public sealed class TerminalActivityViewTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    private static TerminalActivityRecord Report(
        string id, TerminalActivityState state, long revision, string app = "codex") =>
        new(id, state, TerminalActivitySource.Program, revision, Start, App: app);

    [Fact]
    public async Task CliAgentRecognitionAndLaunchShareDefinitionsAndRespectProfileConnections()
    {
        var registry = new CliAgentRegistry();
        var connection = new ConnectionId("local");
        var profile = new CliAgentProfile(Guid.NewGuid(), connection, "Review", "review-cli", "", "");
        Assert.False(await registry.UpdateAsync(profile with { Executable = "bad;name" }, false, CancellationToken.None));
        Assert.True(await registry.UpdateAsync(profile, false, CancellationToken.None));
        Assert.False(await registry.UpdateAsync(profile with { Id = Guid.NewGuid() }, false, CancellationToken.None));
        foreach (var agent in registry.ForConnection(connection))
        {
            foreach (var app in agent.Aliases.Prepend(agent.Executable))
            {
                var view = new TerminalActivityView();
                view.Apply(new(1, [Report("", TerminalActivityState.Working, 1, app)]));
                Assert.Equal(agent.Name, CliAgentRow.Identify(view, registry, connection));
            }
        }

        Assert.Null(registry.Recognize("review-cli", new ConnectionId("remote")));
        Assert.True(await registry.UpdateAsync(profile, true, CancellationToken.None));
        Assert.Null(registry.Recognize("review-cli", connection));
    }

    [Fact]
    public void CliDiscoveryFiltersKnownExecutablesAndRanksInstalledChoices()
    {
        var agents = CliAgentRegistry.BuiltIns;
        var names = agents.Select(item => item.Executable).ToArray();
        var available = MainWindowViewModel.ParseCliDiscovery(names,
            "C:\\Tools\\OPENCODE.cmd\r\nD:\\other\\random.exe\r\nC:\\Apps\\pi.exe\r\n", true);
        Assert.True(available.SetEquals(["opencode", "pi"]));
        var rows = CliAgentChoice.Filter(agents, available, string.Empty);
        Assert.Equal(4, rows.Count);
        Assert.Equal("opencode", rows[0].Agent.Executable);
        Assert.Equal("2", rows[1].Hint);
        Assert.All(rows.Skip(2), row => Assert.False(row.Installed));
        Assert.Equal("kiro-cli", Assert.Single(CliAgentChoice.Filter(agents, available, "KIRO")).Agent.Executable);
        Assert.Empty(CliAgentChoice.Filter(agents, null, string.Empty));
        var all = CliAgentChoice.Filter(agents, names.ToHashSet(StringComparer.Ordinal), string.Empty);
        Assert.Equal("9", all[8].Hint);
        Assert.Empty(all[9].Hint);
    }

    [Fact]
    public void SubstantiveTransitionsControlDelayAndAcknowledgement()
    {
        var view = new TerminalActivityView();
        var build = Report("", TerminalActivityState.Working, 1) with { Progress = 12 };
        var child = Report("test", TerminalActivityState.Blocked, 2);
        view.Apply(new(1, [build]));
        Assert.Equal(default, view.Project(Start.AddMilliseconds(399), false));
        view.Apply(new(2, [build with { Progress = 42 }, child]));
        Assert.Equal(1, view.Project(Start, true).Blocked);
        var state = view.Project(Start.AddMilliseconds(400), true);
        Assert.Equal(42, state.Progress);
        Assert.Equal(1, state.Running);
        Assert.Equal(1, state.Blocked);
        Assert.True(state.Animate);
        Assert.Null(view.TakeAlert(Start.AddSeconds(1)));

        var complete = Report("test", TerminalActivityState.Done, 3);
        view.Apply(new(3, [build, complete]));
        var failed = Report("release", TerminalActivityState.Error, 4);
        view.Apply(new(4, [build, complete, failed]));
        view.MarkSeen(3);
        state = view.Project(Start.AddSeconds(1), false);
        Assert.Equal(0, state.Completed);
        Assert.Equal(1, state.Failed);
        Assert.Equal(1, state.Running);
        Assert.Equal(0, view.Project(Start.AddSeconds(1), true).Failed);
    }

    [Fact]
    public void OnlyCurrentHiddenTransitionsAlertAndNoReportedTextEscapes()
    {
        var view = new TerminalActivityView();
        var waiting = Report("child", TerminalActivityState.Blocked, 1) with { Message = "private" };
        view.Apply(new(1, [waiting], IsInitial: true));
        Assert.Null(view.TakeAlert(Start.AddSeconds(2)));
        view.Apply(new(2, []));
        view.Apply(new(3, [waiting with { Revision = 3 }]));
        Assert.Null(view.TakeAlert(Start.AddMilliseconds(100)));
        view.Apply(new(4, [waiting with { Revision = 3, Progress = 20 }]));
        var alert = Assert.IsType<PanelNotificationEvent>(view.TakeAlert(Start.AddSeconds(1)));
        Assert.Equal(ShellText.ActivityNeedsInput, alert.Body);
        Assert.Null(view.TakeAlert(Start.AddSeconds(2)));
        view.Apply(new(5, [waiting with { Revision = 5 }]));
        view.Apply(new(6, []));
        Assert.Null(view.TakeAlert(Start.AddSeconds(2)));
        view.Apply(new(7, [waiting with { Revision = 7 }]));
        view.ExplicitNotification(Start);
        Assert.Null(view.TakeAlert(Start.AddSeconds(2)));
        view.Apply(new(8, [Report("", TerminalActivityState.Error, 8) with { ChangedAtUtc = Start.AddSeconds(3) }]));
        view.IsMuted = true;
        Assert.Null(view.TakeAlert(Start.AddSeconds(4)));
    }

    [Fact]
    public void DiscoveryUsesKnownReportsAndExplicitInclusionOnly()
    {
        var view = new TerminalActivityView();
        Assert.Null(CliAgentRow.Identify(view));
        var deployment = Report("", TerminalActivityState.Working, 1, "terraform");
        view.Apply(new(1, [deployment]));
        Assert.Null(CliAgentRow.Identify(view));
        view.IncludedApp = "local";
        Assert.Equal("local", CliAgentRow.Identify(view));
        view.Apply(new(2, [], PromptRevision: 1));
        Assert.Null(CliAgentRow.Identify(view));

        var result = Report("task", TerminalActivityState.Done, 3) with { IsLive = false };
        view.Apply(new(3, [result]));
        Assert.Equal("Codex", CliAgentRow.Identify(view));
        view.Apply(new(4, [result, Report("request", TerminalActivityState.Blocked, 4, "claude-code")]));
        Assert.Equal("Claude Code", CliAgentRow.Identify(view));
        view.End();
        Assert.Equal("Codex", CliAgentRow.Identify(view));
        view.MarkSeen(4);
        Assert.Null(CliAgentRow.Identify(view));
    }

    [Theory]
    [InlineData("codex;echo", "")]
    [InlineData("claude", "$(pwd)")]
    [InlineData("tool", "ok\n\"; cd /")]
    [InlineData("bad\ncommand", "")]
    [InlineData("-bad", "")]
    [InlineData("", "")]
    public void LaunchRejectsShellExpressions(string executable, string arguments)
    {
        Assert.False(MainWindowViewModel.TryCliCommand(executable, arguments, out _));
    }

    [Fact]
    public void LaunchPreservesArgumentBoundaries()
    {
        Assert.True(MainWindowViewModel.TryCliCommand("codex", "--profile\ncode review", out var command));
        Assert.Equal("codex \"--profile\" \"code review\"", command);
    }
}
