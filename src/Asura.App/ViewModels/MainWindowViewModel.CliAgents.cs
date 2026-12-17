using System.Collections.ObjectModel;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Threading;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private DispatcherTimer? _activityClock;
    private bool _showCliAgents;
    private bool _canIncludeTerminal;
    private bool _canFocusNextCliAgent;
    private bool _byPriority;
    private string _cliSearch = string.Empty;
    private int _cliFilter;
    private WeakReference<TerminalActivityView>? _lastRequest;
    private DateTimeOffset _nextListRefresh;

    internal CliAgentRegistry CliRegistry { get; }

    private string? IdentifyAgent(TerminalRuntimePanelViewModel panel) =>
        CliAgentRow.Identify(panel.TerminalActivity, CliRegistry, panel.ConnectionId)
        ?? (panel.TerminalActivity.Participant is { Lifetime.IsCancellationRequested: false } peer ? peer.Name : null);

    public ObservableCollection<CliAgentRow> CliAgents { get; } = [];

    public IReadOnlyList<string> CliFilters { get; } =
    [
        SettingsText.IconPickerAllText, ShellText.ActivityNeedsInput,
        WorkspacesText.RailStatusRunning, ShellText.CliUnseen, ShellText.ActivityIdle,
    ];

    public string CliSearch
    {
        get => _cliSearch;
        set
        {
            if (SetProperty(ref _cliSearch, value ?? string.Empty))
            {
                RefreshCliAgents();
            }
        }
    }

    public bool HasCliFilter => CliFilter != 0 || CliByPriority;

    public bool CanIncludeTerminal => _canIncludeTerminal;

    public bool CanFocusNextCliAgent => _canFocusNextCliAgent;

    public int CliFilter
    {
        get => _cliFilter;
        set
        {
            if (SetProperty(ref _cliFilter, value))
            {
                OnPropertyChanged(nameof(HasCliFilter));
                RefreshCliAgents();
            }
        }
    }

    public bool CliByPriority
    {
        get => _byPriority;
        set
        {
            if (SetProperty(ref _byPriority, value))
            {
                OnPropertyChanged(nameof(HasCliFilter));
                RefreshCliAgents();
            }
        }
    }

    public bool ShowCliAgents
    {
        get => _showCliAgents;
        set
        {
            if (SetProperty(ref _showCliAgents, value))
            {
                RefreshCliAgents();
            }
        }
    }

    internal bool IsInteractingWithCliRow { get; set; }

    // The desktop constructs the first window model before Application.Current
    // exists. Bind the clock to the window's dispatcher when the window opens.
    internal void StartActivityClock()
    {
        if (_activityClock is null)
        {
            _activityClock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _activityClock.Tick += OnActivityTick;
        }

        _activityClock.Start();
    }

    internal void StopActivityClock() => _activityClock?.Stop();

    private void OnActivityTick(object? sender, EventArgs args)
    {
        if (!_shutdownStarted)
        {
            RefreshActivity();
            var now = _timeProvider.GetUtcNow();
            if (ShowCliAgents && now >= _nextListRefresh)
            {
                _nextListRefresh = now.AddMilliseconds(300);
                // Background activity must not shift the controls under the user.
                // Explicit actions such as pinning should regroup immediately.
                RefreshCliAgents(preserveOrder: IsInteractingWithCliRow);
            }
        }
    }

    internal void IncludeCurrentTerminal()
    {
        if (ActivePanel is TerminalRuntimePanelViewModel { HasObservedActiveSession: true } panel)
        {
            panel.TerminalActivity.EnableIncludedAgent(ShellText.MainTerminalTitle);
            RefreshCliAgents();
        }
    }

    private IEnumerable<(CliAgentRow Row, string Workspace)> AgentSessions()
    {
        var now = _timeProvider.GetUtcNow();
        foreach (var workspace in OpenWorkspaces)
        {
            foreach (var tab in workspace.Tabs)
            {
                foreach (var panel in tab.Panels.OfType<TerminalRuntimePanelViewModel>())
                {
                    if (IdentifyAgent(panel) is not { } provider)
                    {
                        continue;
                    }

                    var row = CliAgents.FirstOrDefault(candidate => ReferenceEquals(candidate.Session, panel.TerminalActivity))
                        ?? new CliAgentRow(panel, now);
                    row.Refresh(provider, workspace.Name, tab.Title, now);
                    yield return (row, workspace.Name);
                }
            }
        }
    }

    internal void RefreshCliAgents(bool preserveOrder = false)
    {
        if (!ShowCliAgents)
        {
            SetProperty(ref _canFocusNextCliAgent, false, nameof(CanFocusNextCliAgent));
            CliAgents.Clear();
            return;
        }

        var active = ActivePanel as TerminalRuntimePanelViewModel;
        SetProperty(ref _canIncludeTerminal, active is { HasObservedActiveSession: true }
            && IdentifyAgent(active) is null, nameof(CanIncludeTerminal));
        var search = CliSearch.Trim();
        // Next searches the whole window, including rows hidden by a filter.
        var sessions = AgentSessions().ToArray();
        SetProperty(ref _canFocusNextCliAgent, sessions.Any(pair => NeedsCliInput(pair.Row)), nameof(CanFocusNextCliAgent));
        var ordered = sessions.Where(pair =>
            (pair.Row.Label.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || pair.Row.Provider.Contains(search, StringComparison.OrdinalIgnoreCase)
                || pair.Row.Path.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            && CliFilter switch
            {
                1 => pair.Row.Blocked,
                2 => pair.Row.Running,
                3 => pair.Row.HasUnseen,
                4 => pair.Row.Idle,
                _ => true,
            })
            .OrderByDescending(pair => pair.Row.Pinned)
            .ThenBy(pair => CliByPriority ? pair.Row.Priority : 0)
            .ThenBy(pair => CliByPriority && pair.Row.Blocked ? pair.Row.WaitingSince : default)
            .ToArray();

        if (!CliByPriority && ordered.Any(pair => pair.Row.IsWorker))
        {
            var visible = ordered.Where(pair => pair.Row.Session.Participant is not null)
                .ToDictionary(pair => pair.Row.Session.Participant!, pair => pair.Row);
            var children = ordered.Where(pair => pair.Row.IsWorker
                && visible.TryGetValue(pair.Row.Session.Participant!.Parent!, out var parent)
                && parent.Pinned == pair.Row.Pinned).ToLookup(pair => pair.Row.Session.Participant!.Parent!);
            var grouped = new List<(CliAgentRow Row, string Workspace)>();
            foreach (var pair in ordered)
            {
                if (!pair.Row.IsWorker || !visible.TryGetValue(pair.Row.Session.Participant!.Parent!, out var parent)
                    || parent.Pinned != pair.Row.Pinned)
                {
                    Append(pair);
                }
            }

            ordered = [.. grouped];

            void Append((CliAgentRow Row, string Workspace) pair)
            {
                grouped.Add(pair);
                if (pair.Row.Session.Participant is { } participant)
                {
                    foreach (var child in children[participant])
                    {
                        Append(child);
                    }
                }
            }
        }

        // Diff by session to preserve the focused control, expanded details
        // and edit caret when progress updates arrive.
        for (var i = CliAgents.Count - 1; i >= 0; i--)
        {
            if (!ordered.Any(pair => pair.Row == CliAgents[i]))
            {
                CliAgents.RemoveAt(i);
            }
        }

        var position = 0;
        string? previous = null;
        foreach (var (row, workspace) in ordered)
        {
            row.IsCurrent = row.Panel == active;
            var group = row.Pinned ? ShellText.CliPinned : !CliByPriority ? workspace : row.Priority switch
            {
                0 => ShellText.ActivityNeedsInput,
                1 => ShellText.StateFailed,
                2 => WorkspacesText.RailStatusRunning,
                3 => ShellText.CliUnseen,
                _ => ShellText.ActivityIdle,
            };
            var index = CliAgents.IndexOf(row);
            if (index < 0)
            {
                CliAgents.Insert(position, row);
            }
            else if (index != position && !preserveOrder)
            {
                CliAgents.Move(index, position);
            }

            if (!preserveOrder || index < 0)
            {
                row.Group = string.Equals(previous, group, StringComparison.Ordinal) ? string.Empty : group;
            }

            previous = group;
            position++;
        }
    }

    internal bool IsCurrentAgent(CliAgentRow row) =>
        ReferenceEquals(row.Panel.TerminalActivity, row.Session)
        && IdentifyAgent(row.Panel) is not null
        && FindAcceptedPanelOwner(row.Panel) is { } owner
        && (row.Panel.SessionRequest?.Owner == owner || row.Session.Snapshot.IsExited);

    internal async Task<bool> FocusCliAgentAsync(CliAgentRow row)
    {
        if (!IsCurrentAgent(row))
        {
            return false;
        }

        var workspace = OpenWorkspaces.First(item => item.Tabs.Any(tab => tab.Panels.Contains(row.Panel)));
        if (!ReferenceEquals(workspace, RuntimeWorkspace))
        {
            await WorkspaceAutoSave.FlushAsync();
            if (!IsCurrentAgent(row) || !OpenWorkspaces.Contains(workspace)
                || !workspace.Tabs.Any(tab => tab.Panels.Contains(row.Panel)))
            {
                return false;
            }

            ReactivateRuntimeWorkspace(workspace);
        }

        Route = ShellRoute.Workspace;
        var accepted = await RevealTerminalAsync(workspace, row.Panel);
        if (!accepted || !ReferenceEquals(row.Session, row.Panel.TerminalActivity)
            || !ReferenceEquals(ActivePanel, row.Panel))
        {
            return false;
        }

        if (IsNarrowWindow)
        {
            ShowCliAgents = false;
        }

        MarkVisibleNotificationsSeen();
        return true;
    }

    private Task<bool> RevealTerminalAsync(RuntimeWorkspaceViewModel workspace, TerminalRuntimePanelViewModel panel)
    {
        // Collapse is presentation-only. The host may already be focused on
        // this exact panel and can legitimately return its existing revision.
        if (panel.IsCollapsed)
        {
            workspace.Tabs.First(tab => tab.Panels.Contains(panel)).RestorePanel(panel.Id);
        }

        return ActivatePanelAsync(panel.Id, _runtimeGraphLifetime.Token);
    }

    private bool NeedsCliInput(CliAgentRow row) => row.Blocked && IsCurrentAgent(row);

    internal async Task<bool> FocusNextCliAgentAsync()
    {
        var waiting = AgentSessions().Select(pair => pair.Row)
            .Where(NeedsCliInput)
            .OrderBy(row => row.WaitingSince)
            .ToList();
        var last = _lastRequest is not null && _lastRequest.TryGetTarget(out var previous)
            ? waiting.FindIndex(row => row.Session == previous)
            : -1;
        for (var i = 1; i <= waiting.Count; i++)
        {
            var row = waiting[(last + i) % waiting.Count];
            if (await FocusCliAgentAsync(row))
            {
                _lastRequest = new WeakReference<TerminalActivityView>(row.Session);
                return true;
            }
        }

        return false;
    }
}
