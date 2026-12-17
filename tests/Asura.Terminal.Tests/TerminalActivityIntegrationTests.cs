using Asura.Application;
using Asura.Core;

namespace Asura.Terminal.Tests;

[Collection(GhosttyVtTestCollection.Name)]
public sealed class TerminalActivityIntegrationTests
{
    [Fact]
    public async Task Unattached_shell_keeps_close_protection_and_interactive_state_independent_of_program_reports()
    {
        _ = GhosttyVtTestRuntime.RequireStagedRuntime();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pty = new FakePortablePtyConnection();
        await using var session = new GhosttyVtTerminalSession(
            SessionId.New(), new TerminalLaunchRequest(Environment.CurrentDirectory),
            pty, 80, 24, shellIntegrationApplied: true);
        await using var watcher = session.WatchActivityAsync(timeout.Token).GetAsyncEnumerator(timeout.Token);
        Assert.True(await watcher.MoveNextAsync());
        Assert.Empty(watcher.Current.Records);

        await pty.WriteOutputAsync(
            "\u001b]133;A\a$ \u001b]133;B\abuild\u001b]133;C\a"
            + "\u001b]777;notify;terminal.interactive-state.v1;"
            + "{\"sequence\":1,\"state\":\"approval_required\",\"ttl_ms\":60000}\a"
            + "\u001b]7501;state=idle:app=codex\a");

        Assert.True(await watcher.MoveNextAsync());
        Assert.Equal(TerminalActivitySource.Shell, Assert.Single(watcher.Current.Records).Source);
        Assert.True(await watcher.MoveNextAsync());
        var approval = Assert.Single(watcher.Current.Records);
        Assert.Equal(TerminalActivitySource.Interactive, approval.Source);
        Assert.Equal(TerminalActivityState.Blocked, approval.State);
        Assert.True(await watcher.MoveNextAsync());
        var idle = Assert.Single(watcher.Current.Records);
        Assert.Equal(TerminalActivitySource.Program, idle.Source);
        Assert.Equal(TerminalActivityState.Idle, idle.State);
        var screen = await session.ReadScreenAsync(timeout.Token);
        Assert.Equal(TerminalInteractiveStateKind.ApprovalRequired, screen.InteractiveState?.Kind);
        Assert.Equal(PanelCloseOutcome.ConfirmationRequired,
            await session.CloseAsync(PanelCloseMode.Graceful, timeout.Token));

        await pty.WriteOutputAsync("\u001b]7501;state=done:app=codex\a\u001b]133;D;0\a\u001b]133;A\a");
        Assert.True(await watcher.MoveNextAsync());
        var result = Assert.Single(watcher.Current.Records);
        Assert.Equal(TerminalActivityState.Done, result.State);
        Assert.True(await watcher.MoveNextAsync());
        Assert.Equal(result with { IsLive = false }, Assert.Single(watcher.Current.Records));
        Assert.Equal(1, watcher.Current.PromptRevision);
        Assert.False((await session.SnapshotAsync(timeout.Token)).HasActiveWork);

        pty.Exit(0);
        Assert.True(await watcher.MoveNextAsync());
        Assert.True(watcher.Current.IsExited);
        Assert.Equal(result.Revision, Assert.Single(watcher.Current.Records).Revision);
    }
}
