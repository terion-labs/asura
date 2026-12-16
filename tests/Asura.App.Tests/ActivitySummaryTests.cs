using Asura.App.ViewModels;
using Asura.Core;

namespace Asura.App.Tests;

public sealed class ActivitySummaryTests
{
    [Fact]
    public void Blockers_take_precedence_without_hiding_other_counts_or_inventing_a_percentage()
    {
        var build = new ActivitySummary(Running: 1, Progress: 65);
        var agent = new ActivitySummary(Running: 1, Blocked: 1, Failed: 1, Completed: 1, Animate: true);
        var combined = build.Combine(agent);

        Assert.Equal(2, combined.Running);
        Assert.Equal(1, combined.Blocked);
        Assert.Equal(1, combined.Completed);
        Assert.Null(combined.Progress);
        Assert.Equal(ActivityMark.NeedsInput, combined.Mark);
        Assert.Equal(ActivityMark.Failed, (combined with { Blocked = 0 }).Mark);
        Assert.Equal(ActivityMark.Running, (combined with { Blocked = 0, Failed = 0 }).Mark);
        Assert.Equal(65, build.Combine(new ActivitySummary(Completed: 1)).Progress);
        Assert.Contains("Running (2)", combined.Description, StringComparison.Ordinal);
        Assert.Contains("65%", build.Description, StringComparison.Ordinal);
        Assert.Empty(default(ActivitySummary).Description);
    }

    [Fact]
    public void Delayed_work_immediate_blockers_cancellation_and_results_are_independent()
    {
        var work = new ForegroundActivity();
        var start = DateTimeOffset.UnixEpoch;
        var now = start.AddMilliseconds(400);
        work.Start(start);
        Assert.Equal(default, work.Snapshot(start.AddMilliseconds(399), isVisible: false));
        Assert.Equal(ActivityMark.NeedsInput, work.Snapshot(start, isVisible: true, blocked: true).Mark);
        Assert.Equal(42, work.Snapshot(now, isVisible: false, progress: 42).Progress);
        work.Start(now);
        Assert.Null(work.Snapshot(now, isVisible: false, progress: 42).Progress);
        work.End(succeeded: true);
        Assert.Equal(new ActivitySummary(Running: 1, Completed: 1, Animate: true),
            work.Snapshot(now, isVisible: false));
        work.End(succeeded: null);
        Assert.Equal(ActivityMark.Completed, work.Snapshot(now, isVisible: false).Mark);
        work.Start(now);
        work.End(succeeded: false);
        Assert.Equal(ActivityMark.Failed, work.Snapshot(now, isVisible: false).Mark);
        Assert.Equal(default, work.Snapshot(now, isVisible: true));
        Assert.Equal(default, work.Snapshot(now, isVisible: false));
    }

    [Fact]
    public void Collapsed_and_moved_panels_count_once_and_a_new_session_drops_old_work()
    {
        var workspace = new RuntimeWorkspaceViewModel(WorkspaceInstanceId.New(), "Work", "#FFFFFF", []);
        var first = new RuntimeTabViewModel(TabInstanceId.New(), "First", "Test");
        var second = new RuntimeTabViewModel(TabInstanceId.New(), "Second", "Test");
        workspace.Tabs.Add(first);
        workspace.Tabs.Add(second);
        workspace.ActiveTab = first;

        using var panel = new TestPanel(PanelInstanceId.New())
        {
            LiveActivity = new ActivitySummary(Running: 1),
            HasAttention = true,
        };
        first.AddPanel(panel);
        Assert.True(first.CollapsePanel(panel.Id));
        panel.SetAgentActivity("Working");
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UnixEpoch, true, new ActivitySummary(Running: 1));
        Assert.Equal(panel.LiveActivity, workspace.LiveActivity);
        Assert.Equal(panel.LiveActivity, first.LiveActivity);
        Assert.True(panel.HasAttention);

        Assert.True(first.TakePanelForTransfer(panel.Id));
        second.AddPanel(panel);
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UnixEpoch, true, new ActivitySummary(Blocked: 1));
        Assert.Equal(default, first.LiveActivity);
        Assert.Equal(panel.LiveActivity, second.LiveActivity);
        Assert.Equal(new ActivitySummary(Running: 1, Blocked: 1), workspace.LiveActivity);

        using var replacement = new TestPanel(panel.Id);
        Assert.True(second.ReplacePanel(panel, replacement));
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UnixEpoch, false, default);
        Assert.Equal(default, workspace.LiveActivity);
        Assert.True(replacement.HasAttention);
    }

    [Fact]
    public async Task Query_results_require_the_exact_visible_panel_and_a_connection_is_idle()
    {
        var workspace = new RuntimeWorkspaceViewModel(WorkspaceInstanceId.New(), "Work", "#FFFFFF", []);
        var tab = new RuntimeTabViewModel(TabInstanceId.New(), "Query", "Test");
        workspace.Tabs.Add(tab);
        workspace.ActiveTab = tab;
        using var panel = new DatabaseRuntimePanelViewModel(
            PanelInstanceId.New(), "Database", new DatabaseRuntimePanelViewModelTests.FakeDatabasePanelClient(),
            driverId: "sqlite", connectionString: "Data Source=demo.db");
        await panel.Initialization;
        tab.AddPanel(panel);
        tab.ActivatePanel(panel.Id);
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UtcNow, false, default);
        Assert.True(panel.IsConnected);
        Assert.Equal(default, workspace.LiveActivity);
        panel.QueryText = "SELECT id, name FROM people;";
        await panel.RunQueryAsync();

        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UtcNow, false, default);
        Assert.Equal(ActivityMark.Completed, workspace.LiveActivity.Mark);
        Assert.True(tab.CollapsePanel(panel.Id));
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UtcNow, true, default);
        Assert.Equal(ActivityMark.Completed, workspace.LiveActivity.Mark);
        Assert.True(tab.RestorePanel(panel.Id));
        MainWindowViewModel.ProjectActivity(workspace, DateTimeOffset.UtcNow, true, default);
        Assert.Equal(default, workspace.LiveActivity);
    }

    private sealed class TestPanel(PanelInstanceId id)
        : RuntimePanelViewModel(id, PanelKind.Terminal, "Build", "Test");
}
