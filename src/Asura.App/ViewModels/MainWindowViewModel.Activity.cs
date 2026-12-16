using Asura.Core;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private ActivitySummary _menuActivity;

    public ActivitySummary MenuActivity
    {
        get => _menuActivity;
        private set
        {
            if (SetProperty(ref _menuActivity, value))
            {
                OnPropertyChanged(nameof(WorkspacesMenuName));
            }
        }
    }

    // The shared UI clock reads already captured facts. There is no session
    // lookup, screen read, or event subscription per panel here. By walking
    // the accepted graph a moved panel is counted once at its new owner.
    internal void RefreshActivity()
    {
        var now = _timeProvider.GetUtcNow();
        var total = default(ActivitySummary);
        var changed = false;
        for (var index = 0; index < _openWorkspaces.Count; index++)
        {
            var workspace = _openWorkspaces[index];
            var visible = IsWindowFocused && IsWorkspaceCanvasVisible
                && ReferenceEquals(workspace, RuntimeWorkspace);
            var agent = _workspaceAgentChats.TryGetValue(workspace.Id, out var chat)
                ? chat.Activity.Snapshot(now, visible && IsAgentPanelVisible, chat.ViewModel.PendingDecisionId is not null)
                : default;
            var previous = workspace.LiveActivity;
            ProjectActivity(workspace, now, visible, agent);
            changed |= previous != workspace.LiveActivity;
            total = total.Combine(workspace.LiveActivity);
        }

        if (changed)
        {
            foreach (var item in Workspaces)
            {
                item.LiveActivity = FindOpenWorkspace(
                    new DefinitionKey(WorkspaceDefinition.Kind, item.Id.Value))?.LiveActivity ?? default;
            }
        }

        MenuActivity = IsWorkspaceRailVisible ? default : total;
    }

    internal static void ProjectActivity(
        RuntimeWorkspaceViewModel workspace,
        DateTimeOffset now,
        bool visible,
        ActivitySummary agent)
    {
        var summary = default(ActivitySummary);
        var agentHasRunningTarget = false;
        var activeTab = visible ? workspace.ActiveTab : null;
        for (var index = 0; index < workspace.Tabs.Count; index++)
        {
            var tab = workspace.Tabs[index];
            var tabActivity = default(ActivitySummary);
            for (var panelIndex = 0; panelIndex < tab.Panels.Count; panelIndex++)
            {
                var panel = tab.Panels[panelIndex];
                var seen = ReferenceEquals(tab, activeTab) && panel.Id == tab.ActivePanelId
                    && !panel.IsCollapsed && panel.IsVisibleInLayout;
                panel.LiveActivity = panel switch
                {
                    TerminalRuntimePanelViewModel terminal => terminal.ProjectTerminalActivity(now, seen),
                    DatabaseRuntimePanelViewModel database => database.QueryActivity.Snapshot(now, seen),
                    GitRuntimePanelViewModel git => git.OperationActivity.Snapshot(now, seen),
                    FileRuntimePanelViewModel files => files.TransferActivity(now, seen),
                    _ => panel.LiveActivity,
                };
                tabActivity = tabActivity.Combine(panel.LiveActivity);
                agentHasRunningTarget |= panel.IsAgentActive && panel.LiveActivity.Running > 0;
            }

            tab.LiveActivity = tabActivity;
            summary = summary.Combine(tabActivity);
        }

        // The bot mark already identifies the leased panel. When its tool is
        // the work being counted there, do not add a second running job.
        workspace.LiveActivity = summary.Combine(agentHasRunningTarget
            ? agent with { Running = 0, Animate = false }
            : agent);
    }
}
