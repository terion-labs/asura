using System.Globalization;
using Asura.Application;

namespace Asura.Terminal.Tests;

public sealed class TerminalActivityTrackerTests
{
    [Fact]
    public async Task Child_before_parent_inherits_nearest_provider_and_clear_respects_path_boundaries()
    {
        using var tracker = new TerminalActivityTracker();
        tracker.Program(Report("blocked", "a/b", kind: "question"));
        tracker.Program(Report("idle", app: "codex"));
        tracker.Program(Report("working", "a", "claude"));
        tracker.Program(Report("working", "ab"));
        var state = await LatestAsync(tracker);
        Assert.Equal(4, state.Records.Count);
        var blocked = Assert.Single(state.Records, static record => record.State == TerminalActivityState.Blocked);
        Assert.Equal("claude", blocked.App);
        Assert.Equal("question", blocked.Kind);
        Assert.Equal("codex", state.Records.Single(static record => record.Id is "ab").App);

        tracker.Program(Report("working", app: "codex"));
        tracker.Program(Report("idle", "a"));
        state = await LatestAsync(tracker);
        var inherited = Assert.Single(state.Records, static record => record.State == TerminalActivityState.Blocked);
        Assert.Equal("codex", inherited.App);
        Assert.Equal(blocked.Revision, inherited.Revision);

        tracker.Program(Report("clear", "a"));
        Assert.Equal([string.Empty, "ab"], (await LatestAsync(tracker)).Records.Select(static record => record.Id),
            StringComparer.Ordinal);
        tracker.Program(Report("clear"));
        Assert.Empty((await LatestAsync(tracker)).Records);
    }

    [Fact]
    public async Task Replacements_drop_omitted_fields_and_never_infer_success_from_idle()
    {
        using var tracker = new TerminalActivityTracker();
        tracker.Program(new TerminalProgramReport("", "blocked", "auth", 53, "codex", "login", "please sign in"));
        var question = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Equal("auth", question.Kind);
        tracker.Program(Report("working"));
        var working = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Null(working.App);
        Assert.Null(working.Kind);
        Assert.Null(working.Message);
        Assert.Null(working.Title);
        Assert.Null(working.Progress);
        tracker.Program(Report("idle"));
        var idle = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Equal(TerminalActivityState.Idle, idle.State);
        Assert.True(idle.Revision > working.Revision);
    }

    [Fact]
    public async Task Command_boundaries_retire_the_provider_but_preserve_explicit_results_alongside_new_work()
    {
        using var tracker = new TerminalActivityTracker();
        tracker.Shell(TerminalCommandBoundaryKind.PromptStarted, null);
        tracker.Shell(TerminalCommandBoundaryKind.PromptStarted, null);
        tracker.Shell(TerminalCommandBoundaryKind.CommandInputStarted, null);
        Assert.Equal(0, (await LatestAsync(tracker)).PromptRevision);
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        tracker.Program(Report("idle", app: "codex"));
        tracker.Program(Report("working", "child"));
        tracker.Program(Report("blocked", "child/task"));
        tracker.Program(Report("done", "completed"));
        tracker.Program(Report("error", "failed"));
        tracker.Shell(TerminalCommandBoundaryKind.CommandFinished, 0);
        tracker.Shell(TerminalCommandBoundaryKind.PromptStarted, null);
        var returned = await LatestAsync(tracker);
        Assert.Equal(1, returned.PromptRevision);
        Assert.Equal([TerminalActivityState.Done, TerminalActivityState.Error],
            returned.Records.Select(static record => record.State));
        Assert.All(returned.Records, static record =>
        {
            Assert.Equal("codex", record.App);
            Assert.False(record.IsLive);
        });

        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        var running = await LatestAsync(tracker);
        Assert.Equal(3, running.Records.Count);
        Assert.Equal(TerminalActivitySource.Shell, running.Records[0].Source);
        tracker.Exit();
        tracker.Program(Report("working", app: "claude"));
        var ended = await LatestAsync(tracker);
        Assert.True(ended.IsExited);
        Assert.Equal(returned.Records, ended.Records);
        // Process exit may precede the final PTY read.
        tracker.Program(Report("done", app: "claude"));
        var final = await LatestAsync(tracker);
        Assert.True(final.IsExited);
        Assert.False(Assert.Single(final.Records, static record => record.Id.Length == 0).IsLive);
    }

    [Fact]
    public async Task Child_records_cannot_inherit_from_a_previous_command()
    {
        using var tracker = new TerminalActivityTracker();
        tracker.Program(Report("done", app: "codex"));
        tracker.Shell(TerminalCommandBoundaryKind.PromptStarted, null);
        tracker.Program(Report("working", "task"));
        var current = await LatestAsync(tracker);
        Assert.Null(Assert.Single(current.Records, static record => record.IsLive).App);
    }

    [Fact]
    public async Task Idle_and_blocked_programs_override_progress_and_legacy_activity_until_clear_or_reset()
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        using var tracker = new TerminalActivityTracker(clock);
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        tracker.Progress(1, 10);
        Assert.Equal(10, Assert.Single((await LatestAsync(tracker)).Records).Progress);
        tracker.Progress(4, null);
        var paused = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Equal(TerminalActivityState.Paused, paused.State);
        Assert.Equal(10, paused.Progress);
        tracker.Progress(3, null);
        Assert.Null(Assert.Single((await LatestAsync(tracker)).Records).Progress);
        tracker.Progress(2, 93);
        Assert.Equal(TerminalActivityState.Error, Assert.Single((await LatestAsync(tracker)).Records).State);

        tracker.Interactive(Interactive(TerminalInteractiveStateKind.ApprovalRequired, time));
        Assert.Equal(TerminalActivitySource.Interactive, Assert.Single((await LatestAsync(tracker)).Records).Source);
        tracker.Program(Report("idle", app: "terraform"));
        var idle = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Equal(TerminalActivityState.Idle, idle.State);
        tracker.Program(Report("blocked", kind: "permission"));
        time.Advance(TimeSpan.FromDays(1));
        var waiting = Assert.Single((await LatestAsync(tracker)).Records);
        Assert.Equal(TerminalActivityState.Blocked, waiting.State);
        Assert.Equal(TerminalActivitySource.Program, waiting.Source);
        tracker.Program(Report("clear"));
        tracker.Progress(1, 5);
        Assert.Equal(TerminalActivitySource.Shell, Assert.Single((await LatestAsync(tracker)).Records).Source);
        tracker.Reset();
        Assert.Empty((await LatestAsync(tracker)).Records);
        tracker.Progress(1, 5);
        Assert.Equal(5, Assert.Single((await LatestAsync(tracker)).Records).Progress);
        tracker.Progress(0, null);
        Assert.Empty((await LatestAsync(tracker)).Records);
    }

    [Theory]
    [InlineData(TerminalInteractiveStateKind.IdleInput, TerminalActivityState.Idle)]
    [InlineData(TerminalInteractiveStateKind.Modal, TerminalActivityState.Idle)]
    [InlineData(TerminalInteractiveStateKind.Working, TerminalActivityState.Working)]
    [InlineData(TerminalInteractiveStateKind.Streaming, TerminalActivityState.Working)]
    [InlineData(TerminalInteractiveStateKind.ApprovalRequired, TerminalActivityState.Blocked)]
    [InlineData(TerminalInteractiveStateKind.InputRequired, TerminalActivityState.Blocked)]
    public async Task Expiry_resumes_a_silent_build_without_a_screen_read_or_more_pty_output(
        TerminalInteractiveStateKind kind, TerminalActivityState expected)
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        using var tracker = new TerminalActivityTracker(clock);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        await using var watcher = tracker.WatchAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True(await watcher.MoveNextAsync());
        var command = Assert.Single(watcher.Current.Records);
        tracker.Interactive(Interactive(kind, time));
        Assert.True(await watcher.MoveNextAsync());
        Assert.Equal(expected, Assert.Single(watcher.Current.Records).State);
        time.Advance(TimeSpan.FromMilliseconds(200));
        tracker.Interactive(Interactive(kind, time));
        time.Advance(TimeSpan.FromMilliseconds(100));
        var waiting = watcher.MoveNextAsync();
        Assert.False(waiting.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(150));
        Assert.True(await waiting);
        Assert.Equal(command, Assert.Single(watcher.Current.Records));
    }

    [Fact]
    public async Task Starting_and_finishing_a_short_command_creates_no_success_mark()
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        using var tracker = new TerminalActivityTracker(clock);
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        time.Advance(TimeSpan.FromMilliseconds(100));
        tracker.Shell(TerminalCommandBoundaryKind.CommandFinished, 0);
        Assert.Empty((await LatestAsync(tracker)).Records);

        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(TerminalActivityState.Working, Assert.Single((await LatestAsync(tracker)).Records).State);
        tracker.Shell(TerminalCommandBoundaryKind.CommandFinished, 0);
        Assert.Equal(TerminalActivityState.Done, Assert.Single((await LatestAsync(tracker)).Records).State);
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        tracker.Shell(TerminalCommandBoundaryKind.CommandFinished, 1);
        Assert.Equal(TerminalActivityState.Error, Assert.Single((await LatestAsync(tracker)).Records).State);
    }

    [Fact]
    public async Task Plain_output_is_conservative_expires_and_stays_quiet_at_a_known_prompt()
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        using var tracker = new TerminalActivityTracker(clock);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var watcher = tracker.WatchAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True(await watcher.MoveNextAsync());
        tracker.Output("startup chatter\n"u8);
        time.Advance(TimeSpan.FromMilliseconds(500));
        tracker.Output("more startup chatter\n"u8);
        time.Advance(TimeSpan.FromSeconds(1));
        tracker.Output("\x1b]9;message\a\n"u8);
        tracker.Output("              \r\n"u8);
        time.Advance(TimeSpan.FromMilliseconds(500));
        tracker.Output("初回の出力\r\n"u8);
        var next = watcher.MoveNextAsync();
        Assert.False(next.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(500));
        tracker.Output("second output\r\n"u8);
        Assert.True(await next);
        Assert.Equal(TerminalActivityState.RecentOutput, Assert.Single(watcher.Current.Records).State);
        time.Advance(TimeSpan.FromSeconds(1));
        tracker.Output("more output\r\n"u8);
        time.Advance(TimeSpan.FromSeconds(1));
        var expired = watcher.MoveNextAsync();
        Assert.False(expired.IsCompleted);
        time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.True(await expired);
        Assert.Empty(watcher.Current.Records);
        tracker.Shell(TerminalCommandBoundaryKind.PromptStarted, null);
        tracker.Output("first edit\n"u8);
        time.Advance(TimeSpan.FromMilliseconds(500));
        tracker.Output("second edit\n"u8);
        Assert.Empty((await LatestAsync(tracker)).Records);
    }

    [Fact]
    public async Task Legacy_error_survives_prompt_but_never_a_reset()
    {
        using var tracker = new TerminalActivityTracker();
        tracker.Shell(TerminalCommandBoundaryKind.CommandExecuted, null);
        tracker.Progress(2, 32);
        var failure = Assert.Single((await LatestAsync(tracker)).Records);
        tracker.Shell(TerminalCommandBoundaryKind.CommandFinished, 0);
        Assert.Equal(failure with { IsLive = false }, Assert.Single((await LatestAsync(tracker)).Records));
        tracker.Progress(2, 50);
        tracker.Reset();
        Assert.Empty((await LatestAsync(tracker)).Records);
    }

    [Fact]
    public async Task Fifty_idle_sessions_and_a_noisy_pty_only_publish_output_edges()
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        var idle = Enumerable.Range(0, 50).Select(_ => new TerminalActivityTracker(clock)).ToArray();
        try
        {
            using var noisy = new TerminalActivityTracker(clock);
            time.Advance(TimeSpan.FromMinutes(1));
            noisy.Output("first line\n"u8);
            time.Advance(TimeSpan.FromMilliseconds(500));
            for (var i = 0; i < 10_000; i++)
            {
                noisy.Output("stream of messages\n"u8);
            }

            Assert.Equal(1, (await LatestAsync(noisy)).Revision);
            time.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(2, (await LatestAsync(noisy)).Revision);
            foreach (var session in idle)
            {
                Assert.Equal(0, (await LatestAsync(session)).Revision);
            }
        }
        finally
        {
            foreach (var session in idle)
            {
                session.Dispose();
            }
        }
    }

    [Fact]
    public async Task Progress_coalescing_preserves_the_start_time_and_every_attention_transition_for_both_watchers()
    {
        var time = new ManualTimerTimeProvider();
        using var clock = new TerminalActivityClock(time);
        using var tracker = new TerminalActivityTracker(clock);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        tracker.Program(Report("working"));
        await using var first = tracker.WatchAsync(timeout.Token).GetAsyncEnumerator();
        await using var second = tracker.WatchAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True(await first.MoveNextAsync());
        Assert.True(await second.MoveNextAsync());
        Assert.True(first.Current.IsInitial);
        var start = Assert.Single(first.Current.Records);

        for (var i = 0; i < 100; i++)
        {
            tracker.Program(Report("working", progress: i));
        }

        time.Advance(TimeSpan.FromMilliseconds(101));
        tracker.Program(Report("blocked", kind: "permission"));
        tracker.Program(Report("working", progress: 100));
        tracker.Program(Report("done"));

        foreach (var watcher in new[] { first, second })
        {
            Assert.True(await watcher.MoveNextAsync());
            Assert.False(watcher.Current.IsInitial);
            var progress = Assert.Single(watcher.Current.Records);
            Assert.Equal(99, progress.Progress);
            Assert.Equal(start.Revision, progress.Revision);
            Assert.Equal(start.ChangedAtUtc, progress.ChangedAtUtc);
            Assert.True(await watcher.MoveNextAsync());
            Assert.Equal(TerminalActivityState.Blocked, Assert.Single(watcher.Current.Records).State);
            Assert.True(await watcher.MoveNextAsync());
            Assert.Equal(TerminalActivityState.Working, Assert.Single(watcher.Current.Records).State);
            Assert.True(await watcher.MoveNextAsync());
            Assert.Equal(TerminalActivityState.Done, Assert.Single(watcher.Current.Records).State);
        }

        var late = await LatestAsync(tracker);
        Assert.True(late.IsInitial);
        Assert.Equal(first.Current.Revision, late.Revision);
        Assert.Equal(first.Current.Records, late.Records);
    }

    [Fact]
    public async Task Eviction_uses_most_recent_report_and_slow_readers_resynchronize_without_replaying_alerts()
    {
        using var tracker = new TerminalActivityTracker();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var watcher = tracker.WatchAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True(await watcher.MoveNextAsync());
        for (var i = 0; i < 256; i++)
        {
            tracker.Program(Report("blocked", i.ToString(CultureInfo.InvariantCulture)));
        }

        tracker.Program(Report("blocked", "0"));
        tracker.Program(Report("idle", "new"));
        Assert.True(await watcher.MoveNextAsync());
        Assert.True(watcher.Current.IsInitial);
        Assert.Equal(256, watcher.Current.Records.Count);
        Assert.Contains(watcher.Current.Records, static record => record.Id is "0");
        Assert.DoesNotContain(watcher.Current.Records, static record => record.Id is "1");
        tracker.Program(Report("clear"));
        Assert.True(await watcher.MoveNextAsync());
        Assert.False(watcher.Current.IsInitial);
        Assert.Empty(watcher.Current.Records);
        tracker.Dispose();
        Assert.False(await watcher.MoveNextAsync());
    }

    private static ValueTask<TerminalActivitySnapshot> LatestAsync(TerminalActivityTracker tracker) =>
        tracker.WatchAsync(CancellationToken.None).FirstAsync();

    private static TerminalProgramReport Report(
        string state, string id = "", string? app = null, string? kind = null, int? progress = null) =>
        new(id, state, kind, progress, app, null, null);

    private static TerminalInteractiveStateSnapshot Interactive(TerminalInteractiveStateKind kind, TimeProvider time) =>
        new(1, kind, time.GetUtcNow(), time.GetUtcNow().AddMilliseconds(250));
}
