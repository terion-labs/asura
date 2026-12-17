using System.Collections.ObjectModel;
using System.Globalization;
using Asura.App;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Asura.Docker;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public sealed class RuntimeWorkspaceViewModel : ObservableObject, IStackedCanvas
{
    private RuntimeTabViewModel? _activeTab;
    private RuntimeTabViewModel? _lastActiveTab;
    private bool _hasAttention;
    private bool _hasAgentActivity;
    private bool _isCanvasShown;
    private int _canvasDepth;
    private long _hostRevision;
    private long _hostSequence;
    private TerminalMultiplexingMode? _terminalMultiplexingMode;

    public RuntimeWorkspaceViewModel(
        WorkspaceInstanceId id,
        string name,
        string accent,
        IReadOnlyList<LauncherConnectionViewModel> connections,
        RuntimeAgentPolicyProvenance? agentPolicy = null,
        TerminalMultiplexingMode? terminalMultiplexingMode = null,
        WorkspaceIsolationBinding? isolationBinding = null,
        string? networkIdentity = null)
    {
        Id = id;
        NetworkIdentity = networkIdentity ?? id.Value;
        ArgumentException.ThrowIfNullOrWhiteSpace(NetworkIdentity);
        Name = name;
        Accent = accent;
        Connections = new ObservableCollection<LauncherConnectionViewModel>(connections);
        AgentPolicy = agentPolicy ?? RuntimeAgentPolicyProvenance.Unconfigured;
        _terminalMultiplexingMode = terminalMultiplexingMode;
        IsolationBinding = isolationBinding;
        // A tab in this workspace is governed by this workspace unless it
        // brought a policy of its own. Stated once, here, rather than asked of
        // each of the eight places that build a tab: recovery refuses a
        // workspace whose tabs contradict its lineage, and the ones that forgot
        // — every browser, file, monitor and database tab — broke each snapshot
        // silently from the moment they were added.
        Tabs.CollectionChanged += (_, changed) =>
        {
            foreach (var tab in changed.NewItems?.OfType<RuntimeTabViewModel>()
                ?? [])
            {
                tab.AdoptPolicyLineage(AgentPolicy);
            }

            RefreshTabClosability();
        };
    }

    /// <summary>
    /// A lone launcher tab cannot be closed.
    ///
    /// Closing it would leave a window with nothing in it and no tab to open
    /// anything from — and the workspace would then have to be reopened, which
    /// is how a stale set of tabs came back. Finishing a workspace is the rail's
    /// job; the tab strip closes what is in one.
    /// </summary>
    private void RefreshTabClosability()
    {
        var onlyLauncher = Tabs.Count == 1
            && Tabs[0].Panels is [PanelPlaceholderViewModel];
        foreach (var tab in Tabs)
        {
            tab.CanClose = !onlyLauncher;
        }
    }

    public WorkspaceInstanceId Id { get; }

    public string NetworkIdentity { get; }

    /// <summary>
    /// The agent panel's last placement while this workspace remains open.
    /// Null means it has not been shown yet and should use its saved pin default.
    /// </summary>
    internal (bool IsVisible, bool IsDocked)? AgentPanelPlacement { get; set; }

    public string Name { get; }

    /// <summary>The colour this workspace is recognised by.</summary>
    public string Accent { get; }

    /// <summary>
    /// Whether this workspace's canvas is on screen.
    ///
    /// Not the same as being the workspace in front. A dock control only builds
    /// the layout it is showing — one that is not shown reports no visual tree
    /// at all, however long it is given — so the workspace being left stays on
    /// screen, above the one arriving, until the arriving one has been built.
    /// Otherwise there is a frame with nothing to draw, which is the blink.
    /// </summary>
    public bool IsCanvasShown
    {
        get => _isCanvasShown;
        internal set => SetProperty(ref _isCanvasShown, value);
    }

    /// <summary>
    /// Where this canvas sits in the stack. The one being left is raised above
    /// the one arriving so that it covers it whole while it builds, rather than
    /// showing through the gaps between its panels.
    /// </summary>
    public int CanvasDepth
    {
        get => _canvasDepth;
        internal set => SetProperty(ref _canvasDepth, value);
    }

    bool IStackedCanvas.IsCanvasShown
    {
        get => IsCanvasShown;
        set => IsCanvasShown = value;
    }

    int IStackedCanvas.CanvasDepth
    {
        get => CanvasDepth;
        set => CanvasDepth = value;
    }

    /// <summary>A workspace draws what its tab in front draws.</summary>
    bool IStackedCanvas.IsCanvasDrawn => ActiveTab?.IsCanvasDrawn ?? false;

    public ObservableCollection<LauncherConnectionViewModel> Connections { get; }

    public RuntimeAgentPolicyProvenance AgentPolicy { get; }

    /// <summary>
    /// The persistent execution boundary captured when this runtime workspace
    /// opened. Null means the workspace executes on the host.
    /// </summary>
    public WorkspaceIsolationBinding? IsolationBinding { get; }

    /// <summary>
    /// Null follows the current application preference. A concrete value is
    /// the workspace's durable override. Saving the workspace updates this for
    /// terminals opened afterwards; terminals already running retain the launch
    /// contract they started with.
    /// </summary>
    public TerminalMultiplexingMode? TerminalMultiplexingMode
    {
        get => _terminalMultiplexingMode;
        internal set => SetProperty(ref _terminalMultiplexingMode, value);
    }

    internal void AddConnections(IEnumerable<LauncherConnectionViewModel> connections)
    {
        ArgumentNullException.ThrowIfNull(connections);
        var existingIds = Connections.Select(connection => connection.Id).ToHashSet();
        foreach (var connection in connections)
        {
            ArgumentNullException.ThrowIfNull(connection);
            if (existingIds.Add(connection.Id))
            {
                Connections.Add(connection);
            }
        }
    }

    public ObservableCollection<RuntimeTabViewModel> Tabs { get; } = [];

    private ActivitySummary _liveActivity;

    public ActivitySummary LiveActivity
    {
        get => _liveActivity;
        internal set => SetProperty(ref _liveActivity, value);
    }

    /// <summary>
    /// Whether anything inside this workspace asked to be noticed. Set by the
    /// shell's notification centre; see <see cref="RuntimePanelViewModel.HasAttention"/>.
    /// </summary>
    public bool HasAttention
    {
        get => _hasAttention;
        internal set => SetProperty(ref _hasAttention, value);
    }

    /// <summary>Whether an agent is currently operating one panel in this workspace.</summary>
    public bool HasAgentActivity
    {
        get => _hasAgentActivity;
        internal set => SetProperty(ref _hasAgentActivity, value);
    }

    public long HostRevision
    {
        get => _hostRevision;
        private set => SetProperty(ref _hostRevision, value);
    }

    public long HostSequence
    {
        get => _hostSequence;
        private set => SetProperty(ref _hostSequence, value);
    }

    public RuntimeTabViewModel? ActiveTab
    {
        get => _activeTab;
        internal set
        {
            var previous = _activeTab;
            if (!ReferenceEquals(previous, value) && previous is not null && Tabs.Contains(previous))
            {
                _lastActiveTab = previous;
            }

            if (SetProperty(ref _activeTab, value))
            {
                foreach (var tab in Tabs)
                {
                    tab.IsActive = ReferenceEquals(tab, value);
                }

                // Each tab keeps the canvas it was built in, so switching tabs
                // shows a different one rather than rebuilding every panel.
                CanvasStack.Bring(value, leaving: previous);
            }
        }
    }

    public RuntimeTabViewModel? LastActiveTab =>
        _lastActiveTab is not null && Tabs.Contains(_lastActiveTab) ? _lastActiveTab : null;

    internal void ApplyHostProjection(
        WorkspaceInstance projection,
        long revision,
        long sequence)
    {
        ArgumentNullException.ThrowIfNull(projection);
        if (revision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revision));
        }

        if (sequence < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        if (projection.Id != Id
            || !string.Equals(projection.Title, Name, StringComparison.Ordinal)
            || projection.Tabs.Count != Tabs.Count)
        {
            throw new InvalidOperationException(
                "The session host returned a different runtime workspace graph.");
        }

        var mappedTabs = projection.Tabs
            .Select(projectedTab => (
                Projection: projectedTab,
                ViewModel: Tabs.SingleOrDefault(candidate => candidate.Id == projectedTab.Id)
                    ?? throw new InvalidOperationException(
                        "The session host returned an unknown runtime tab.")))
            .ToArray();
        var activeTab = Tabs.SingleOrDefault(tab => tab.Id == projection.ActiveTabId)
            ?? throw new InvalidOperationException(
                "The session host returned an unknown active runtime tab.");

        foreach (var mappedTab in mappedTabs)
        {
            mappedTab.ViewModel.ValidateHostProjection(mappedTab.Projection);
        }

        foreach (var mappedTab in mappedTabs)
        {
            mappedTab.ViewModel.ApplyHostProjection(mappedTab.Projection);
        }

        ActiveTab = activeTab;
        HostRevision = revision;
        HostSequence = sequence;
    }

    public void DisposePanels()
    {
        foreach (var tab in Tabs)
        {
            tab.DisposePanels();
        }
    }
}

public enum PanelSplitOrientation
{
    LeftRight,
    TopBottom,
}

/// <summary>Which edge of the canvas a new panel is added against.</summary>
public enum PanelSide
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>
/// A panel that has been placed but not yet told what to be.
///
/// Adding a panel used to be a modal over the whole window that asked what to open
/// and then put it wherever the layout appended things. Placing first and choosing
/// second means the choice is made where the panel will actually live, and the
/// same gesture works from the canvas edge or from a split.
/// </summary>
public sealed class PanelPlaceholderViewModel(PanelInstanceId id)
    : RuntimePanelViewModel(id, PanelKind.Placeholder, ShellText.PlaceholderPanelName, WorkspacesText.PlaceholderPanelKindLabel);

public enum PanelFocusDirection
{
    Left,
    Right,
    Up,
    Down,
    Next,
    Previous,
}

public enum RuntimeTabPlacement
{
    Before,
    After,
}

public sealed record RuntimeHistorySource
{
    public RuntimeHistorySource(
        DefinitionKey sourceDefinition,
        string durableTitle)
    {
        if (!IsDurableIdentifier(sourceDefinition.Kind.Value)
            || !IsDurableIdentifier(sourceDefinition.Value))
        {
            throw new ArgumentException(
                "The history source definition must have a durable identity.",
                nameof(sourceDefinition));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(durableTitle);
        var normalizedTitle = durableTitle.Trim();
        if (normalizedTitle.Length > 256 || normalizedTitle.Contains('\0'))
        {
            throw new ArgumentException(
                "The history source title must be at most 256 characters and can't contain null characters.",
                nameof(durableTitle));
        }

        SourceDefinition = sourceDefinition;
        DurableTitle = normalizedTitle;
    }

    public DefinitionKey SourceDefinition { get; }

    public string DurableTitle { get; }

    private static bool IsDurableIdentifier(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= 256
        && !value.Any(char.IsControl);
}

public sealed partial class RuntimeTabViewModel : ObservableObject, IRuntimeTabStripItem, IStackedCanvas
{
    private const double DefaultPanelMinimumWidth = 220;
    private const double DefaultPanelMinimumHeight = 140;
    private readonly IReadOnlyDictionary<LayoutSlotId, LayoutSlotDefinition> _layoutSlots;
    private readonly RuntimeDockLayoutController _dockLayout;
    private readonly List<RuntimeSplitRelationship> _runtimeSplits = [];
    private readonly bool _hasSavedLayout;
    private PanelInstanceId? _activePanelId;
    private PanelInstanceId? _zoomedPanelId;
    private string _title;
    private string _icon;
    private bool _hasChosenTitle;
    private BrowserRuntimePanelViewModel? _pageTitleSource;
    private bool _hasChosenIcon;
    private bool _isActive;
    private bool _isCanvasShown;
    private int _canvasDepth;
    private bool _canClose = true;
    private bool _hasAttention;
    private string _agentActivity = string.Empty;
    private bool _usesAutomaticLayout;
    private int _columns;
    private int _rows;

    public RuntimeTabViewModel(
        TabInstanceId id,
        string title,
        string source,
        LayoutDefinition? layout = null,
        RuntimeHistorySource? historySource = null,
        RuntimeAgentPolicyProvenance? agentPolicy = null,
        bool? usesAutomaticLayout = null,
        string? icon = null,
        bool hasChosenTitle = false,
        bool? hasChosenIcon = null)
    {
        Id = id;
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        _title = title.Trim();
        _icon = WorkspaceIcons.OptionFor(icon).Id;
        _hasChosenTitle = hasChosenTitle;
        _hasChosenIcon = hasChosenIcon ?? icon is not null;
        Source = source;
        HistorySource = historySource;
        AgentPolicy = agentPolicy ?? RuntimeAgentPolicyProvenance.Unconfigured;
        _columns = layout?.Grid.Columns ?? 1;
        _rows = layout?.Grid.Rows ?? 1;
        _hasSavedLayout = layout is not null;
        _usesAutomaticLayout = usesAutomaticLayout ?? layout is null;
        _layoutSlots = layout?.Slots.ToDictionary(
            slot => slot.Id,
            slot => new LayoutSlotDefinition(
                slot.Id,
                new LayoutGridBounds(
                    slot.Bounds.Column,
                    slot.Bounds.Row,
                    slot.Bounds.ColumnSpan,
                    slot.Bounds.RowSpan),
                new LayoutMinimumSize(slot.MinimumSize.Width, slot.MinimumSize.Height)))
            ?? [];
        _dockLayout = new RuntimeDockLayoutController(layout);
        _dockLayout.LayoutChanged += (_, _) =>
            OnPropertyChanged(nameof(DockLayoutRevision));
        Panels.CollectionChanged += (_, _) => RefreshPanelVisibility();
        Panels.CollectionChanged += (_, _) => FollowBrowserPageTitle();
        FloatingPanels.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsDockEmpty));
    }

    public TabInstanceId Id { get; }

    public string Title
    {
        get => _title;
        private set
        {
            if (SetProperty(ref _title, value))
            {
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    /// <summary>
    /// The tab's title as the strip writes it. A tab that holds one browser
    /// and was never renamed reads its page's title or host: four tabs all
    /// called "Browser" could not be told apart. The durable title stays as
    /// it was, because it is part of the graph the session host checks.
    /// </summary>
    public string DisplayTitle =>
        !_hasChosenTitle && _pageTitleSource is { PageTitle.Length: > 0 } browser
            ? browser.PageTitle
            : Title;

    private void FollowBrowserPageTitle()
    {
        var contentPanels = Panels.Where(panel => panel.Kind != PanelKind.Placeholder).ToArray();
        var source = contentPanels is [BrowserRuntimePanelViewModel browser] ? browser : null;
        if (ReferenceEquals(source, _pageTitleSource))
        {
            return;
        }

        _pageTitleSource?.PropertyChanged -= OnPageTitleSourceChanged;
        _pageTitleSource = source;
        _pageTitleSource?.PropertyChanged += OnPageTitleSourceChanged;
        OnPropertyChanged(nameof(DisplayTitle));
    }

    private void OnPageTitleSourceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        _ = sender;
        if (e.PropertyName is null or nameof(BrowserRuntimePanelViewModel.PageTitle))
        {
            OnPropertyChanged(nameof(DisplayTitle));
        }
    }

    /// <summary>
    /// The durable catalog identity is stored beside the runtime title; the
    /// symbol is only its current presentation and may evolve with the catalog.
    /// </summary>
    public string Icon => _icon;

    public Symbol IconSymbol => WorkspaceIcons.SymbolFor(_icon);

    internal bool HasChosenTitle => _hasChosenTitle;

    internal bool HasChosenIcon => _hasChosenIcon;

    public string Source { get; }

    public RuntimeHistorySource? HistorySource { get; }

    public RuntimeAgentPolicyProvenance AgentPolicy { get; private set; }

    /// <summary>
    /// Takes the policy lineage of the workspace this tab is joining.
    ///
    /// A tab that arrived with provenance of its own — a saved screen, a
    /// connection resolved against its definition — keeps it; only a tab that
    /// brought nothing adopts. Called where tabs are appended rather than left
    /// to each of the eight places that build one, because forgetting it is
    /// invisible until recovery tries to write the workspace and finds a tab
    /// whose lineage contradicts it.
    /// </summary>
    internal void AdoptPolicyLineage(RuntimeAgentPolicyProvenance workspacePolicy)
    {
        ArgumentNullException.ThrowIfNull(workspacePolicy);
        if (AgentPolicy.Sources.Count != 0
            || AgentPolicy.HasPolicyOverride)
        {
            return;
        }

        AgentPolicy = workspacePolicy;
    }

    public ObservableCollection<RuntimePanelViewModel> Panels { get; } = [];

    public Dock.Model.Controls.IRootDock DockLayout => _dockLayout.Layout;

    public Dock.Model.Core.IFactory DockFactory => _dockLayout.Factory;

    internal void InitializeDockLayoutForPresentation() =>
        _dockLayout.InitializeForPresentation(ActivePanelId);

    public int DockLayoutRevision => _dockLayout.Revision;

    /// <summary>
    /// The frames placed and closed cells move on, from the view showing this
    /// tab. Without it they take their place at once.
    /// </summary>
    internal ICellMotionClock? CellMotionClock
    {
        get => _dockLayout.MotionClock;
        set
        {
            _dockLayout.FinishCellMotion();
            _dockLayout.MotionClock = value;
        }
    }

    /// <summary>
    /// Takes the picture the panel's cell shows while it closes, before its
    /// session is asked to end and its look changes with that.
    /// </summary>
    internal void KeepClosingPicture(PanelInstanceId panelId) => _dockLayout.KeepClosingPicture(panelId);

    /// <summary>Lets go of that picture when the panel stays.</summary>
    internal void DropClosingPicture(PanelInstanceId panelId) => _dockLayout.DropClosingPicture(panelId);

    public string SerializeDockLayout() => _dockLayout.Serialize();

    public PanelInstanceId? ActivePanelId
    {
        get => _activePanelId;
        private set
        {
            if (!SetProperty(ref _activePanelId, value))
            {
                return;
            }

            foreach (var panel in Panels)
            {
                panel.IsActive = panel.Id == value;
            }

            OnPropertyChanged(nameof(ActivePanel));
        }
    }

    public RuntimePanelViewModel? ActivePanel => ActivePanelId is { } panelId
        ? Panels.SingleOrDefault(panel => panel.Id == panelId)
        : null;

    public PanelInstanceId? ZoomedPanelId
    {
        get => _zoomedPanelId;
        private set
        {
            if (SetProperty(ref _zoomedPanelId, value))
            {
                OnPropertyChanged(nameof(HasZoomedPanel));
            }
        }
    }

    public bool HasZoomedPanel => ZoomedPanelId is not null;

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    /// <summary>
    /// Whether this tab's canvas is on screen. Each tab keeps the dock control
    /// its panels were built in: one shared by every tab took the panels being
    /// left apart and built the arriving ones afresh on every switch, which for
    /// a Git panel with a long branch list was seconds each way. Like a
    /// workspace's, the canvas being left stays up over the arriving one until
    /// that one has been built.
    /// </summary>
    public bool IsCanvasShown
    {
        get => _isCanvasShown;
        internal set => SetProperty(ref _isCanvasShown, value);
    }

    /// <summary>Where this tab's canvas sits among its workspace's; see <see cref="IsCanvasShown"/>.</summary>
    public int CanvasDepth
    {
        get => _canvasDepth;
        internal set => SetProperty(ref _canvasDepth, value);
    }

    bool IStackedCanvas.IsCanvasShown
    {
        get => IsCanvasShown;
        set => IsCanvasShown = value;
    }

    int IStackedCanvas.CanvasDepth
    {
        get => CanvasDepth;
        set => CanvasDepth = value;
    }

    /// <summary>
    /// Whether this tab's panels have been built and drawn in its canvas, which
    /// is kept from then on; the canvas reports it once it has.
    /// </summary>
    public bool IsCanvasDrawn { get; private set; }

    internal void MarkCanvasDrawn() => IsCanvasDrawn = true;

    /// <summary>
    /// Whether the strip offers to close this tab. A lone launcher tab does not:
    /// the workspace it is in would be left with nothing, and no way to open
    /// anything without reopening the workspace itself.
    /// </summary>
    public bool CanClose
    {
        get => _canClose;
        internal set => SetProperty(ref _canClose, value);
    }

    private ActivitySummary _liveActivity;

    public ActivitySummary LiveActivity
    {
        get => _liveActivity;
        internal set => SetProperty(ref _liveActivity, value);
    }

    /// <summary>
    /// Whether this asked to be noticed and has not been looked at since.
    ///
    /// Set from one place — the shell's notification centre — rather than
    /// computed here, for the same reason <see cref="IsActive"/> is: a flag
    /// that each level worked out for itself would need every level watching
    /// its children, and the levels already know nothing about each other.
    /// </summary>
    public bool HasAttention
    {
        get => _hasAttention;
        internal set => SetProperty(ref _hasAttention, value);
    }

    public string AgentActivity => _agentActivity;

    /// <summary>Whether an agent is currently operating one panel in this tab.</summary>
    public bool HasAgentActivity => AgentActivity.Length > 0;

    internal void SetAgentActivity(string? activity)
    {
        var next = string.IsNullOrWhiteSpace(activity)
            ? string.Empty
            : string.Concat(activity);
        if (!SetProperty(ref _agentActivity, next, nameof(AgentActivity)))
        {
            return;
        }

        OnPropertyChanged(nameof(HasAgentActivity));
    }

    public int Columns => _columns;

    public int Rows => _rows;

    /// <summary>
    /// How the width is divided between the layout's columns, as fractions that
    /// sum to one, and the same for rows.
    ///
    /// The canvas used to divide itself evenly and had no way to say otherwise, so
    /// panels could not be resized at all — the split was decided when the layout
    /// was and never again. The weights start equal, which is the old behaviour,
    /// and reset whenever the track count changes because a weight for a column
    /// that no longer exists means nothing.
    /// </summary>
    public IReadOnlyList<double> ColumnWeights => Weights(ref _columnWeights, Columns);

    public IReadOnlyList<double> RowWeights => Weights(ref _rowWeights, Rows);

    private double[] _columnWeights = [];
    private double[] _rowWeights = [];

    private static double[] Weights(ref double[] current, int count)
    {
        count = Math.Max(1, count);
        if (current.Length != count)
        {
            current = new double[count];
            Array.Fill(current, 1d / count);
        }

        return current;
    }

    /// <summary>
    /// Moves a split by pointer pixels. The tab owns the constraint policy because
    /// it owns panel spans and minimums; the view supplies only the current
    /// viewport, which is the one fact the model cannot know.
    /// </summary>
    public bool MoveColumnSplit(
        int boundary,
        double deltaPixels,
        double viewportWidth) =>
        MoveSplit(TrackAxis.Columns, boundary, deltaPixels, viewportWidth);

    public bool MoveRowSplit(
        int boundary,
        double deltaPixels,
        double viewportHeight) =>
        MoveSplit(TrackAxis.Rows, boundary, deltaPixels, viewportHeight);

    private bool MoveSplit(
        TrackAxis axis,
        int boundary,
        double deltaPixels,
        double viewportPixels)
    {
        var weights = axis == TrackAxis.Columns
            ? Weights(ref _columnWeights, Columns)
            : Weights(ref _rowWeights, Rows);
        if (boundary < 0
            || boundary + 1 >= weights.Length
            || !double.IsFinite(deltaPixels)
            || !double.IsFinite(viewportPixels)
            || viewportPixels <= 0)
        {
            return false;
        }

        var currentBoundary = TrackOffset(weights, boundary + 1);
        var adjacentStart = TrackOffset(weights, boundary);
        var adjacentEnd = TrackOffset(weights, boundary + 2);
        var adjacentSpan = adjacentEnd - adjacentStart;
        var visibleTrackFloor = Math.Min(
            Math.Min(0.01, 1 / viewportPixels),
            adjacentSpan / 2);
        var minimumBoundary = adjacentStart + visibleTrackFloor;
        var maximumBoundary = adjacentEnd - visibleTrackFloor;

        // Minimum sizes constrain panel edges, not individual grid tracks. A
        // spanning panel is unaffected by moving an internal track boundary.
        // When the window is smaller than the requested canvas minimum, using the
        // virtual minimum canvas turns hard pixels into proportional soft limits.
        var requestedCanvasMinimum = axis == TrackAxis.Columns
            ? MinimumCanvasWidth
            : MinimumCanvasHeight;
        var constraintViewport = Math.Max(viewportPixels, requestedCanvasMinimum);
        foreach (var panel in Panels)
        {
            var start = axis == TrackAxis.Columns
                ? panel.LayoutColumn
                : panel.LayoutRow;
            var span = Math.Max(
                1,
                axis == TrackAxis.Columns
                    ? panel.LayoutColumnSpan
                    : panel.LayoutRowSpan);
            var end = start + span;
            var panelMinimum = axis == TrackAxis.Columns
                ? panel.LayoutMinimumWidth
                : panel.LayoutMinimumHeight;
            var minimumFraction = panelMinimum / constraintViewport;

            if (end == boundary + 1)
            {
                minimumBoundary = Math.Max(
                    minimumBoundary,
                    TrackOffset(weights, start) + minimumFraction);
            }

            if (start == boundary + 1)
            {
                maximumBoundary = Math.Min(
                    maximumBoundary,
                    TrackOffset(weights, end) - minimumFraction);
            }
        }

        if (minimumBoundary > maximumBoundary
            && minimumBoundary - maximumBoundary <= 0.000001)
        {
            var sharedBoundary = (minimumBoundary + maximumBoundary) / 2;
            minimumBoundary = sharedBoundary;
            maximumBoundary = sharedBoundary;
        }
        else if (minimumBoundary > maximumBoundary)
        {
            // An irregular saved layout can make neighbouring minimum requests
            // mutually impossible while other boundaries stay fixed. In that
            // state minimums are soft, but the two adjacent tracks remain visible.
            minimumBoundary = adjacentStart + visibleTrackFloor;
            maximumBoundary = adjacentEnd - visibleTrackFloor;
        }

        var proposedBoundary = currentBoundary + (deltaPixels / viewportPixels);
        var nextBoundary = ConstrainBoundary(
            currentBoundary,
            proposedBoundary,
            minimumBoundary,
            maximumBoundary);
        var applied = nextBoundary - currentBoundary;
        if (Math.Abs(applied) < 0.000001)
        {
            return false;
        }

        weights[boundary] += applied;
        weights[boundary + 1] -= applied;
        OnPropertyChanged(
            axis == TrackAxis.Columns
                ? nameof(ColumnWeights)
                : nameof(RowWeights));
        return true;
    }

    private static double ConstrainBoundary(
        double current,
        double proposed,
        double minimum,
        double maximum)
    {
        if (current < minimum)
        {
            return proposed <= current
                ? current
                : Math.Min(proposed, maximum);
        }

        if (current > maximum)
        {
            return proposed >= current
                ? current
                : Math.Max(proposed, minimum);
        }

        return Math.Clamp(proposed, minimum, maximum);
    }

    private static double TrackOffset(IReadOnlyList<double> weights, int track)
    {
        var offset = 0d;
        for (var index = 0; index < track && index < weights.Count; index++)
        {
            offset += weights[index];
        }

        return offset;
    }

    public bool UsesAutomaticLayout => _usesAutomaticLayout;

    public double MinimumCanvasWidth => MinimumCanvasSize(TrackAxis.Columns);

    public double MinimumCanvasHeight => MinimumCanvasSize(TrackAxis.Rows);

    /// <summary>
    /// Finds the smallest canvas that can satisfy every panel interval. Prefix
    /// boundaries form a directed acyclic graph: tracks contribute a zero-cost
    /// edge and every panel contributes an edge from its first boundary to its
    /// last, weighted by that panel's minimum. The longest path is the exact
    /// minimum; multiplying the largest per-track request overestimates layouts
    /// whose neighbouring panels have different minimums.
    /// </summary>
    private double MinimumCanvasSize(TrackAxis axis)
    {
        if (Panels.Count == 0)
        {
            return axis == TrackAxis.Columns
                ? DefaultPanelMinimumWidth
                : DefaultPanelMinimumHeight;
        }

        var tracks = axis == TrackAxis.Columns ? Columns : Rows;
        var minimumAtBoundary = new double[tracks + 1];
        for (var boundary = 1; boundary <= tracks; boundary++)
        {
            minimumAtBoundary[boundary] = minimumAtBoundary[boundary - 1];
            foreach (var panel in Panels)
            {
                var start = axis == TrackAxis.Columns
                    ? panel.LayoutColumn
                    : panel.LayoutRow;
                var span = Math.Max(
                    1,
                    axis == TrackAxis.Columns
                        ? panel.LayoutColumnSpan
                        : panel.LayoutRowSpan);
                var end = start + span;
                if (end != boundary || start < 0 || start >= boundary)
                {
                    continue;
                }

                var panelMinimum = axis == TrackAxis.Columns
                    ? panel.LayoutMinimumWidth
                    : panel.LayoutMinimumHeight;
                minimumAtBoundary[boundary] = Math.Max(
                    minimumAtBoundary[boundary],
                    minimumAtBoundary[start] + panelMinimum);
            }
        }

        return minimumAtBoundary[tracks];
    }

    public void AddPanel(
        RuntimePanelViewModel panel,
        LayoutSlotId? slotId = null,
        string? savedDockableId = null)
    {
        ArgumentNullException.ThrowIfNull(panel);
        AdoptFirstPanelIcon(panel);
        ClearZoom();
        if (slotId is { } requestedSlot && _layoutSlots.TryGetValue(requestedSlot, out var slot))
        {
            panel.AssignLayout(_columns, _rows, slot.Bounds, slot.MinimumSize);
            Panels.Add(panel);
            _dockLayout.Attach(panel, savedDockableId ?? requestedSlot.Value);
            if (ActivePanelId is null)
            {
                ActivatePanel(panel.Id);
            }

            NotifyPanelLayoutChanged();
            return;
        }

        // A panel created from a placeholder takes the placeholder's cell, so it
        // lands where the user put it rather than wherever the layout appends.
        if (ReplaceTarget is { } targetId
            && Panels.SingleOrDefault(item => item.Id == targetId) is PanelPlaceholderViewModel target)
        {
            ReplaceTarget = null;
            panel.AssignLayout(
                _columns,
                _rows,
                new LayoutGridBounds(
                    target.LayoutColumn,
                    target.LayoutRow,
                    Math.Max(1, target.LayoutColumnSpan),
                    Math.Max(1, target.LayoutRowSpan)),
                new LayoutMinimumSize(target.LayoutMinimumWidth, target.LayoutMinimumHeight));
            // Put where the placeholder sat, not appended. This list is compared
            // index by index against the session host's own order, and the host
            // swaps the panel into the placeholder's slot
            // (MainWindowViewModel.ReplaceRuntimePanel). Appending matched only
            // while the placeholder happened to be last; answering an older one
            // put the two lists out of step, the host's next event was refused
            // as a different graph, and every change after it failed.
            _dockLayout.ReplacePlaceholder(target, panel);
            target.Dispose();
            Panels[Panels.IndexOf(target)] = panel;
            ActivatePanel(panel.Id);
            NotifyPanelLayoutChanged();
            return;
        }

        if (PlacementSide is { } side)
        {
            PlacementSide = null;
            PlaceAgainstEdge(panel, side);
            return;
        }

        Panels.Add(panel);
        _dockLayout.Attach(panel, savedDockableId);
        if (ActivePanelId is null)
        {
            ActivatePanel(panel.Id);
        }

        if (_usesAutomaticLayout)
        {
            ReflowAutomaticLayout();
            return;
        }

        // A user-added ad hoc panel does not mutate the saved definition. It
        // receives a new runtime-only row so the immutable saved geometry and
        // every existing panel remain intact.
        var appendedRow = _rows;
        _rows++;
        panel.AssignLayout(
            _columns,
            _rows,
            new LayoutGridBounds(0, appendedRow, _columns, 1),
            new LayoutMinimumSize(DefaultPanelMinimumWidth, DefaultPanelMinimumHeight));
        UpdatePanelGridDimensions();
        NotifyPanelLayoutChanged();
    }

    public bool SplitActivePanel(RuntimePanelViewModel panel, PanelSplitOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(panel);
        var activePanel = ActivePanel;
        if (activePanel is null)
        {
            AddPanel(panel);
            ActivatePanel(panel.Id);
            return true;
        }

        ClearZoom();
        Panels.Add(panel);
        _usesAutomaticLayout = false;
        panel.AssignLayout(
            1,
            1,
            new LayoutGridBounds(0, 0, 1, 1),
            new LayoutMinimumSize(DefaultPanelMinimumWidth, DefaultPanelMinimumHeight));
        _dockLayout.Attach(panel, split: orientation, targetPanelId: activePanel.Id);

        ActivatePanel(panel.Id);
        NotifyPanelLayoutChanged();
        return true;
    }

    public bool ActivatePanel(PanelInstanceId panelId)
    {
        if (Panels.All(panel => panel.Id != panelId))
        {
            return false;
        }

        RestorePanel(panelId, activate: false);
        ActivePanelId = panelId;
        _dockLayout.Activate(panelId);

        return true;
    }

    internal void ApplyHostProjection(TabInstance projection)
    {
        ValidateHostProjection(projection);

        if (!ActivatePanel(projection.ActivePanelId))
        {
            throw new InvalidOperationException(
                "The session host returned an unknown active runtime panel.");
        }
    }

    internal void ValidateHostProjection(TabInstance projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        var panels = Panels.ToArray();
        if (projection.Id != Id
            || !string.Equals(projection.Title, Title, StringComparison.Ordinal)
            || projection.Panels.Count != panels.Length
            || projection.Panels.Any(projectedPanel =>
                panels.All(panel =>
                    panel.Id != projectedPanel.Id
                    || panel.Kind != projectedPanel.Kind
                    || !string.Equals(
                        panel.Title,
                        projectedPanel.Title,
                        StringComparison.Ordinal))))
        {
            throw new InvalidOperationException(
                "The session host returned a different runtime tab graph.");
        }

        if (panels.All(panel => panel.Id != projection.ActivePanelId))
        {
            throw new InvalidOperationException(
                "The session host returned an unknown active runtime panel.");
        }
    }

    public bool FocusPanel(PanelFocusDirection direction)
    {
        var destination = FindPanel(direction);
        return destination is { } panelId && ActivatePanel(panelId);
    }

    internal PanelInstanceId? FindPanel(PanelFocusDirection direction)
    {
        var activePanel = ActivePanel;
        if (activePanel is null || Panels.Count < 2)
        {
            return null;
        }

        return _dockLayout.FindPanel(activePanel.Id, direction);
    }

    public bool ToggleActivePanelZoom() =>
        ActivePanel is { } activePanel && TogglePanelExpansion(activePanel.Id);

    public bool Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        Title = title.Trim();
        _hasChosenTitle = true;
        OnPropertyChanged(nameof(DisplayTitle));
        return true;
    }

    internal bool SetIdentity(string title, string icon)
    {
        if (!Rename(title))
        {
            return false;
        }

        return ChooseIcon(icon);
    }

    internal bool ChooseIcon(string icon)
    {
        var normalizedIcon = WorkspaceIcons.OptionFor(icon).Id;
        _hasChosenIcon = true;
        if (SetProperty(ref _icon, normalizedIcon, nameof(Icon)))
        {
            OnPropertyChanged(nameof(IconSymbol));
        }

        return true;
    }

    /// <summary>
    /// Returns the title the first real panel may contribute without claiming
    /// a title the user already chose while the launcher was still open.
    /// </summary>
    internal string TitleForFirstPanel(string panelTitle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(panelTitle);
        return _hasChosenTitle ? Title : panelTitle.Trim();
    }

    internal void AdoptFirstPanelTitle(string panelTitle)
    {
        if (_hasChosenTitle)
        {
            return;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(panelTitle);
        Title = panelTitle.Trim();
    }

    private void AdoptFirstPanelIcon(RuntimePanelViewModel panel)
    {
        if (_hasChosenIcon
            || panel.Kind == PanelKind.Placeholder
            || Panels.Any(candidate => candidate.Kind != PanelKind.Placeholder))
        {
            return;
        }

        _icon = WorkspaceIcons.ForPanel(panel.Kind);
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(IconSymbol));
    }

    /// <summary>
    /// The panels this tab is drawing over its layout rather than inside it.
    /// </summary>
    public ObservableCollection<FloatingRuntimePanelViewModel> FloatingPanels { get; } = [];

    /// <summary>The launcher fills the canvas while every panel is floating.</summary>
    public bool IsDockEmpty => !Panels.Any(panel => !panel.IsCollapsed && !IsPanelFloating(panel.Id));

    public bool IsPanelFloating(PanelInstanceId panelId) =>
        FloatingPanels.Any(floating => floating.Panel.Id == panelId);

    /// <summary>
    /// Lifts a panel out of the layout to float over the workspace.
    ///
    /// The panel is not rebuilt and its document is not replaced — both travel
    /// with it — so nothing it is running notices. That is the requirement, not a
    /// nicety: a browser panel's page lives in an operating-system view that the
    /// framework destroys the moment it changes window, which is why floating
    /// into a window of its own could only ever hand back an empty rectangle.
    /// </summary>
    public bool FloatPanel(PanelInstanceId panelId)
    {
        if (IsPanelFloating(panelId)
            || Panels.SingleOrDefault(panel => panel.Id == panelId) is not { } panel
            || _dockLayout.Detach(panelId) is not { } document)
        {
            return false;
        }

        ClearZoom();
        FloatingPanels.Add(
            new FloatingRuntimePanelViewModel(panel, document, FloatingPanels.Count));
        ActivatePanel(panelId);
        NotifyPanelLayoutChanged();
        return true;
    }

    /// <summary>
    /// Puts a floating panel back into the layout, where it was.
    /// </summary>
    public bool DockPanel(PanelInstanceId panelId)
    {
        if (FloatingPanels.SingleOrDefault(floating => floating.Panel.Id == panelId)
            is not { } floatingPanel)
        {
            return false;
        }

        FloatingPanels.Remove(floatingPanel);
        _dockLayout.Reattach(floatingPanel.Document);
        ActivatePanel(panelId);
        NotifyPanelLayoutChanged();
        return true;
    }

    public bool RemovePanel(PanelInstanceId panelId) =>
        RemovePanelCore(panelId, dispose: true);

    internal bool TakePanelForTransfer(PanelInstanceId panelId) =>
        RemovePanelCore(panelId, dispose: false);

    private bool RemovePanelCore(PanelInstanceId panelId, bool dispose)
    {
        var panel = Panels.SingleOrDefault(item => item.Id == panelId);
        if (panel is null)
        {
            return false;
        }

        RestorePanel(panelId, activate: false);
        var removedIndex = Panels.IndexOf(panel);
        var wasActive = ActivePanelId == panelId;
        // Closing a floating panel closes the panel, not just its float.
        if (FloatingPanels.SingleOrDefault(floating => floating.Panel.Id == panelId)
            is { } floatingPanel)
        {
            FloatingPanels.Remove(floatingPanel);
            if (!dispose && !_dockLayout.Reattach(floatingPanel.Document))
            {
                FloatingPanels.Add(floatingPanel);
                return false;
            }
        }

        if (ZoomedPanelId == panelId)
        {
            ZoomedPanelId = null;
        }

        var vacatedLeft = panel.LayoutColumn;
        var vacatedTop = panel.LayoutRow;
        var vacatedRight = vacatedLeft + Math.Max(1, panel.LayoutColumnSpan);
        var vacatedBottom = vacatedTop + Math.Max(1, panel.LayoutRowSpan);
        CollapseRuntimeSplit(panel);
        _dockLayout.Remove(panelId);
        if (dispose)
        {
            panel.Dispose();
        }
        Panels.RemoveAt(removedIndex);
        if (wasActive)
        {
            var nextIndex = Math.Min(removedIndex, Panels.Count - 1);
            ActivePanelId = nextIndex >= 0 ? Panels[nextIndex].Id : null;
        }

        FillVacatedCell(vacatedLeft, vacatedTop, vacatedRight, vacatedBottom);
        CompactLayout();
        ApplyZoomState();
        NotifyPanelLayoutChanged();
        return true;
    }

    /// <summary>
    /// Replaces the runtime behind a panel without changing its identity or cell.
    /// The session host continues to see the same panel graph; only the adapter
    /// session attached to that panel changes.
    /// </summary>
    public bool ReplacePanel(
        RuntimePanelViewModel current,
        RuntimePanelViewModel replacement)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(replacement);
        var index = Panels.IndexOf(current);
        if (index < 0
            || replacement.Id != current.Id
            || replacement.Kind != current.Kind
            || !string.Equals(replacement.Title, current.Title, StringComparison.Ordinal))
        {
            return false;
        }

        replacement.AssignLayout(
            current.LayoutColumns,
            current.LayoutRows,
            new LayoutGridBounds(
                current.LayoutColumn,
                current.LayoutRow,
                current.LayoutColumnSpan,
                current.LayoutRowSpan),
            new LayoutMinimumSize(
                current.LayoutMinimumWidth,
                current.LayoutMinimumHeight));
        replacement.IsActive = current.IsActive;
        replacement.HasAttention = current.HasAttention;
        replacement.SetAgentActivity(current.AgentActivity);
        replacement.IsVisibleInLayout = current.IsVisibleInLayout;
        replacement.IsZoomed = current.IsZoomed;
        replacement.IsCollapsed = current.IsCollapsed;
        var floating = FloatingPanels.SingleOrDefault(item => item.Panel == current);
        _dockLayout.Rebind(current, replacement, floating?.Document);
        floating?.Panel = replacement;
        Panels[index] = replacement;
        if (PreviewPanel == current)
        {
            PreviewCollapsedPanel(replacement.Id);
        }
        RefreshPanelVisibility();
        current.Dispose();
        OnPropertyChanged(nameof(ActivePanel));
        NotifyPanelLayoutChanged();
        return true;
    }

    /// <summary>
    /// Gives a closed panel's cell to a neighbour.
    ///
    /// Dropping empty tracks is not enough on its own: a cell freed in the middle of
    /// the grid sits in rows and columns other panels still occupy, so no track is
    /// empty and the hole simply stays. The old collapse only handled panels it had
    /// recorded a split for, and the place-then-choose flow records none, so closing
    /// one of those left a gap the layout never reclaimed.
    ///
    /// Only a neighbour sharing the whole edge can take the cell, because it can
    /// grow into it without disturbing anything else. When none does, the cell is
    /// left to <see cref="CompactLayout"/>, which is right when the panel occupied
    /// tracks of its own.
    /// </summary>
    private void FillVacatedCell(int left, int top, int right, int bottom)
    {
        if (Panels.Any(panel => Covers(panel, left, top)))
        {
            return;
        }

        foreach (var panel in Panels)
        {
            var panelLeft = panel.LayoutColumn;
            var panelTop = panel.LayoutRow;
            var panelRight = panelLeft + Math.Max(1, panel.LayoutColumnSpan);
            var panelBottom = panelTop + Math.Max(1, panel.LayoutRowSpan);
            if (panelLeft == left && panelRight == right)
            {
                if (panelBottom == top)
                {
                    AssignTrackSpan(panel, false, panelTop, bottom - panelTop);
                    return;
                }

                if (panelTop == bottom)
                {
                    AssignTrackSpan(panel, false, top, panelBottom - top);
                    return;
                }
            }

            if (panelTop == top && panelBottom == bottom)
            {
                if (panelRight == left)
                {
                    AssignTrackSpan(panel, true, panelLeft, right - panelLeft);
                    return;
                }

                if (panelLeft == right)
                {
                    AssignTrackSpan(panel, true, left, panelRight - left);
                    return;
                }
            }
        }
    }

    private static bool Covers(RuntimePanelViewModel panel, int column, int row) =>
        panel.LayoutColumn <= column
        && column < panel.LayoutColumn + Math.Max(1, panel.LayoutColumnSpan)
        && panel.LayoutRow <= row
        && row < panel.LayoutRow + Math.Max(1, panel.LayoutRowSpan);

    /// <summary>
    /// Removes tracks that no longer hold a panel and renumbers what is left.
    ///
    /// Closing a panel used to leave its row behind: the survivor kept the cell it
    /// had, so half the canvas stayed empty, and the next panel was appended past
    /// the hole — which is why adding one after closing one divided the canvas
    /// into three and left a gap. Spans are preserved by counting how many of the
    /// tracks a panel covered are still occupied.
    /// </summary>
    private void CompactLayout()
    {
        if (Panels.Count == 0)
        {
            _columns = 1;
            _rows = 1;
            return;
        }

        var usedColumns = new SortedSet<int>();
        var usedRows = new SortedSet<int>();
        foreach (var panel in Panels)
        {
            for (var column = 0; column < Math.Max(1, panel.LayoutColumnSpan); column++)
            {
                usedColumns.Add(panel.LayoutColumn + column);
            }

            for (var row = 0; row < Math.Max(1, panel.LayoutRowSpan); row++)
            {
                usedRows.Add(panel.LayoutRow + row);
            }
        }

        var columnIndex = usedColumns.Select((track, index) => (track, index))
            .ToDictionary(pair => pair.track, pair => pair.index);
        var rowIndex = usedRows.Select((track, index) => (track, index))
            .ToDictionary(pair => pair.track, pair => pair.index);
        if (columnIndex.Count == _columns && rowIndex.Count == _rows)
        {
            return;
        }

        _columns = Math.Max(1, columnIndex.Count);
        _rows = Math.Max(1, rowIndex.Count);
        foreach (var panel in Panels)
        {
            var columnSpan = Enumerable
                .Range(panel.LayoutColumn, Math.Max(1, panel.LayoutColumnSpan))
                .Count(usedColumns.Contains);
            var rowSpan = Enumerable
                .Range(panel.LayoutRow, Math.Max(1, panel.LayoutRowSpan))
                .Count(usedRows.Contains);
            panel.AssignLayout(
                _columns,
                _rows,
                new LayoutGridBounds(
                    columnIndex[panel.LayoutColumn],
                    rowIndex[panel.LayoutRow],
                    Math.Max(1, columnSpan),
                    Math.Max(1, rowSpan)),
                new LayoutMinimumSize(panel.LayoutMinimumWidth, panel.LayoutMinimumHeight));
        }

        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(MinimumCanvasWidth));
        OnPropertyChanged(nameof(MinimumCanvasHeight));
    }

    /// <summary>
    /// Where the next created panel goes: the placeholder it replaces. Set when a
    /// placeholder is told what to be, so the panel lands in the cell the user
    /// chose rather than wherever the layout would have appended it.
    /// </summary>
    public PanelInstanceId? ReplaceTarget { get; set; }

    /// <summary>
    /// Where the next created panel goes when no placeholder is being answered:
    /// against this edge of the canvas. Set when a panel is chosen from the
    /// Add Panel menu together with the side it goes on.
    /// </summary>
    public PanelSide? PlacementSide { get; set; }

    /// <summary>An empty cell, before it is anywhere.</summary>
    public static PanelPlaceholderViewModel NewPlaceholder() =>
        new(new PanelInstanceId($"placeholder-{Guid.NewGuid():n}"));

    /// <summary>
    /// Places an empty panel against one edge of the canvas.
    ///
    /// The caller may bring its own cell. A placed cell is part of the workspace
    /// graph, so the shell has to name it before proposing it and place this very
    /// one once the host agrees.
    /// </summary>
    public PanelPlaceholderViewModel AddPlaceholder(
        PanelSide side,
        PanelPlaceholderViewModel? placeholder = null)
    {
        ClearZoom();
        placeholder ??= NewPlaceholder();
        PlaceAgainstEdge(placeholder, side);
        return placeholder;
    }

    private void PlaceAgainstEdge(RuntimePanelViewModel panel, PanelSide side)
    {
        var column = side is PanelSide.Left or PanelSide.Right;
        var at = side switch
        {
            PanelSide.Left or PanelSide.Top => 0,
            PanelSide.Right => _columns,
            _ => _rows,
        };
        InsertTrack(column, at);

        panel.AssignLayout(
            _columns,
            _rows,
            column
                ? new LayoutGridBounds(at, 0, 1, _rows)
                : new LayoutGridBounds(0, at, _columns, 1),
            new LayoutMinimumSize(DefaultPanelMinimumWidth, DefaultPanelMinimumHeight));
        Panels.Add(panel);
        _dockLayout.AttachToEdge(panel, side);
        _usesAutomaticLayout = false;
        ActivatePanel(panel.Id);
        NotifyPanelLayoutChanged();
    }

    /// <summary>Places an empty panel beside an existing one.</summary>
    public PanelPlaceholderViewModel? SplitWithPlaceholder(
        PanelInstanceId panelId,
        PanelSplitOrientation orientation,
        PanelPlaceholderViewModel? placeholder = null)
    {
        placeholder ??= NewPlaceholder();
        return SplitWithPanel(panelId, orientation, placeholder)
            ? placeholder
            : null;
    }

    /// <summary>Places one already-created runtime panel beside an exact panel.</summary>
    public bool SplitWithPanel(
        PanelInstanceId panelId,
        PanelSplitOrientation orientation,
        RuntimePanelViewModel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        if (!Enum.IsDefined(orientation)
            || Panels.Any(candidate => candidate.Id == panel.Id))
        {
            return false;
        }

        var target = Panels.SingleOrDefault(candidate => candidate.Id == panelId);
        if (target is null)
        {
            return false;
        }

        ClearZoom();
        var column = orientation == PanelSplitOrientation.LeftRight;
        var start = column ? target.LayoutColumn : target.LayoutRow;
        var span = Math.Max(1, column ? target.LayoutColumnSpan : target.LayoutRowSpan);

        int panelStart;
        int panelSpan;
        if (span > 1)
        {
            // The panel already covers more than one track, so the boundary this
            // split needs is already there — dividing its span is the whole job.
            // Opening another track instead appended one at the end of the grid and
            // left the panel covering the larger share of it, which is how splitting
            // twice produced a half and two quarters rather than three thirds, and
            // how panels in other columns were pushed into overlapping each other.
            var kept = (span + 1) / 2;
            panelStart = start + kept;
            panelSpan = span - kept;
            AssignTrackSpan(target, column, start, kept);
        }
        else
        {
            panelStart = start + 1;
            panelSpan = 1;
            InsertTrack(column, panelStart, target);
        }

        panel.AssignLayout(
            _columns,
            _rows,
            column
                ? new LayoutGridBounds(
                    panelStart,
                    target.LayoutRow,
                    panelSpan,
                    Math.Max(1, target.LayoutRowSpan))
                : new LayoutGridBounds(
                    target.LayoutColumn,
                    panelStart,
                    Math.Max(1, target.LayoutColumnSpan),
                    panelSpan),
            new LayoutMinimumSize(DefaultPanelMinimumWidth, DefaultPanelMinimumHeight));
        Panels.Add(panel);
        _dockLayout.Attach(
            panel,
            split: orientation,
            targetPanelId: target.Id);
        _usesAutomaticLayout = false;
        ActivatePanel(panel.Id);
        NotifyPanelLayoutChanged();
        return true;
    }

    /// <summary>Re-states one axis of a panel's cell, leaving the other alone.</summary>
    private void AssignTrackSpan(
        RuntimePanelViewModel panel,
        bool column,
        int start,
        int span) =>
        panel.AssignLayout(
            _columns,
            _rows,
            column
                ? new LayoutGridBounds(
                    start,
                    panel.LayoutRow,
                    span,
                    Math.Max(1, panel.LayoutRowSpan))
                : new LayoutGridBounds(
                    panel.LayoutColumn,
                    start,
                    Math.Max(1, panel.LayoutColumnSpan),
                    span),
            new LayoutMinimumSize(panel.LayoutMinimumWidth, panel.LayoutMinimumHeight));

    /// <summary>
    /// Opens a track at an index, moving everything at or after it along. A panel
    /// that straddles the insertion point grows rather than being torn in two.
    ///
    /// <paramref name="splitTarget"/> distinguishes the two reasons to open a track.
    /// Adding a panel against an edge of the canvas creates genuinely new space, and
    /// the panels already there keep the cells they had. Splitting one divides that
    /// panel's own cell, so the new track comes out of its area — and every other
    /// panel covering that area has to stretch across the new track instead of
    /// staying where it was. Without this, splitting a panel in a stacked layout
    /// pushed a full-height column through the whole grid and left a hole beside the
    /// panels that had shared its columns.
    /// </summary>
    private void InsertTrack(bool column, int at, RuntimePanelViewModel? splitTarget = null)
    {
        foreach (var panel in Panels)
        {
            var start = column ? panel.LayoutColumn : panel.LayoutRow;
            var span = Math.Max(1, column ? panel.LayoutColumnSpan : panel.LayoutRowSpan);
            int shifted;
            int grown;
            if (splitTarget is not null && ReferenceEquals(panel, splitTarget))
            {
                // The panel being split keeps its single track; the new one beside it
                // is the half it gave up.
                shifted = start;
                grown = span;
            }
            else if (splitTarget is not null)
            {
                // A panel reaching the new track's position covered that ground
                // before and has to go on covering it. One that stops short of it is
                // untouched, and one starting at or past it moves along — growing
                // every panel merely overlapping the split panel's rows made stacked
                // neighbours expand into each other.
                shifted = start >= at ? start + 1 : start;
                grown = start < at && start + span >= at ? span + 1 : span;
            }
            else
            {
                shifted = start >= at ? start + 1 : start;
                grown = start < at && at < start + span ? span + 1 : span;
            }

            panel.AssignLayout(
                column ? _columns + 1 : _columns,
                column ? _rows : _rows + 1,
                column
                    ? new LayoutGridBounds(shifted, panel.LayoutRow, grown, Math.Max(1, panel.LayoutRowSpan))
                    : new LayoutGridBounds(panel.LayoutColumn, shifted, Math.Max(1, panel.LayoutColumnSpan), grown),
                new LayoutMinimumSize(panel.LayoutMinimumWidth, panel.LayoutMinimumHeight));
        }

        if (column)
        {
            _columns++;
        }
        else
        {
            _rows++;
        }

        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(MinimumCanvasWidth));
        OnPropertyChanged(nameof(MinimumCanvasHeight));
    }

    public void NotifyPanelLayoutChanged()
    {
        if (_usesAutomaticLayout)
        {
            ReflowAutomaticLayout();
            return;
        }

        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(MinimumCanvasWidth));
        OnPropertyChanged(nameof(MinimumCanvasHeight));
    }

    public void DisposePanels()
    {
        foreach (var panel in Panels)
        {
            panel.Dispose();
        }

        ActivePanelId = null;
        ZoomedPanelId = null;
    }

    private void ClearZoom()
    {
        if (ZoomedPanelId is null)
        {
            return;
        }

        RestoreAllPanels();
    }

    private void ApplyZoomState() => RefreshPanelVisibility();

    private void CollapseRuntimeSplit(RuntimePanelViewModel removedPanel)
    {
        var splitIndex = _runtimeSplits.FindLastIndex(split => split.Contains(removedPanel.Id));
        if (splitIndex < 0)
        {
            return;
        }

        var split = _runtimeSplits[splitIndex];
        var siblingId = split.Other(removedPanel.Id);
        var siblingSubtreeIds = new HashSet<PanelInstanceId> { siblingId };
        for (var index = splitIndex + 1; index < _runtimeSplits.Count; index++)
        {
            var descendant = _runtimeSplits[index];
            if (siblingSubtreeIds.Contains(descendant.First)
                || siblingSubtreeIds.Contains(descendant.Second))
            {
                siblingSubtreeIds.Add(descendant.First);
                siblingSubtreeIds.Add(descendant.Second);
            }
        }

        var siblingSubtree = Panels
            .Where(panel => siblingSubtreeIds.Contains(panel.Id) && panel.Id != removedPanel.Id)
            .ToArray();
        _runtimeSplits.RemoveAt(splitIndex);
        if (siblingSubtree.Length == 0)
        {
            return;
        }

        var subtreeLeft = siblingSubtree.Min(panel => panel.LayoutColumn);
        var subtreeTop = siblingSubtree.Min(panel => panel.LayoutRow);
        var subtreeRight = siblingSubtree.Max(panel => panel.LayoutColumn + panel.LayoutColumnSpan);
        var subtreeBottom = siblingSubtree.Max(panel => panel.LayoutRow + panel.LayoutRowSpan);
        var left = Math.Min(removedPanel.LayoutColumn, subtreeLeft);
        var top = Math.Min(removedPanel.LayoutRow, subtreeTop);
        var right = Math.Max(
            removedPanel.LayoutColumn + removedPanel.LayoutColumnSpan,
            subtreeRight);
        var bottom = Math.Max(
            removedPanel.LayoutRow + removedPanel.LayoutRowSpan,
            subtreeBottom);
        var horizontalScale = split.Orientation == PanelSplitOrientation.LeftRight
            ? (right - left) / (subtreeRight - subtreeLeft)
            : 1;
        var verticalScale = split.Orientation == PanelSplitOrientation.TopBottom
            ? (bottom - top) / (subtreeBottom - subtreeTop)
            : 1;
        foreach (var sibling in siblingSubtree)
        {
            sibling.AssignLayout(
                _columns,
                _rows,
                new LayoutGridBounds(
                    left + ((sibling.LayoutColumn - subtreeLeft) * horizontalScale),
                    top + ((sibling.LayoutRow - subtreeTop) * verticalScale),
                    sibling.LayoutColumnSpan * horizontalScale,
                    sibling.LayoutRowSpan * verticalScale),
                new LayoutMinimumSize(sibling.LayoutMinimumWidth, sibling.LayoutMinimumHeight));
        }

        for (var index = 0; index < _runtimeSplits.Count; index++)
        {
            _runtimeSplits[index] = _runtimeSplits[index].Replace(removedPanel.Id, siblingId);
        }

        if (_runtimeSplits.Count == 0 && !_hasSavedLayout)
        {
            _usesAutomaticLayout = true;
        }
    }

    private static (double X, double Y) PanelCenter(RuntimePanelViewModel panel) => (
        panel.LayoutColumn + (panel.LayoutColumnSpan / 2d),
        panel.LayoutRow + (panel.LayoutRowSpan / 2d));

    private static bool IsInDirection(
        (double X, double Y) origin,
        (double X, double Y) candidate,
        PanelFocusDirection direction) => direction switch
        {
            PanelFocusDirection.Left => candidate.X < origin.X,
            PanelFocusDirection.Right => candidate.X > origin.X,
            PanelFocusDirection.Up => candidate.Y < origin.Y,
            PanelFocusDirection.Down => candidate.Y > origin.Y,
            _ => false,
        };

    private static double PrimaryDistance(
        (double X, double Y) origin,
        (double X, double Y) candidate,
        PanelFocusDirection direction) => direction switch
        {
            PanelFocusDirection.Left or PanelFocusDirection.Right => Math.Abs(candidate.X - origin.X),
            PanelFocusDirection.Up or PanelFocusDirection.Down => Math.Abs(candidate.Y - origin.Y),
            _ => 0,
        };

    private static double CrossAxisDistance(
        (double X, double Y) origin,
        (double X, double Y) candidate,
        PanelFocusDirection direction) => direction switch
        {
            PanelFocusDirection.Left or PanelFocusDirection.Right => Math.Abs(candidate.Y - origin.Y),
            PanelFocusDirection.Up or PanelFocusDirection.Down => Math.Abs(candidate.X - origin.X),
            _ => 0,
        };

    private static bool CrossAxisOverlaps(
        RuntimePanelViewModel origin,
        RuntimePanelViewModel candidate,
        PanelFocusDirection direction) => direction switch
        {
            PanelFocusDirection.Left or PanelFocusDirection.Right =>
                origin.LayoutRow < candidate.LayoutRow + candidate.LayoutRowSpan
                && candidate.LayoutRow < origin.LayoutRow + origin.LayoutRowSpan,
            PanelFocusDirection.Up or PanelFocusDirection.Down =>
                origin.LayoutColumn < candidate.LayoutColumn + candidate.LayoutColumnSpan
                && candidate.LayoutColumn < origin.LayoutColumn + origin.LayoutColumnSpan,
            _ => false,
        };

    private void ReflowAutomaticLayout()
    {
        _columns = Panels.Count switch
        {
            <= 1 => 1,
            _ => 2,
        };
        _rows = Math.Max(1, (int)Math.Ceiling(Panels.Count / (double)_columns));
        for (var index = 0; index < Panels.Count; index++)
        {
            Panels[index].AssignLayout(
                _columns,
                _rows,
                new LayoutGridBounds(index % _columns, index / _columns, 1, 1),
                new LayoutMinimumSize(DefaultPanelMinimumWidth, DefaultPanelMinimumHeight));
        }

        OnPropertyChanged(nameof(Columns));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(MinimumCanvasWidth));
        OnPropertyChanged(nameof(MinimumCanvasHeight));
    }

    private void UpdatePanelGridDimensions()
    {
        foreach (var panel in Panels)
        {
            panel.UpdateLayoutGrid(_columns, _rows);
        }
    }

    private enum TrackAxis
    {
        Columns,
        Rows,
    }

    private sealed record PanelLayoutSnapshot(
        RuntimePanelViewModel Panel,
        LayoutGridBounds Bounds,
        LayoutMinimumSize MinimumSize);

    private readonly record struct RuntimeSplitRelationship(
        PanelInstanceId First,
        PanelInstanceId Second,
        PanelSplitOrientation Orientation)
    {
        public bool Contains(PanelInstanceId panelId) => First == panelId || Second == panelId;

        public PanelInstanceId Other(PanelInstanceId panelId) => First == panelId ? Second : First;

        public RuntimeSplitRelationship Replace(PanelInstanceId oldId, PanelInstanceId newId) => new(
            First == oldId ? newId : First,
            Second == oldId ? newId : Second,
            Orientation);
    }
}

public abstract class RuntimePanelViewModel(
    PanelInstanceId id,
    PanelKind kind,
    string title,
    string kindLabel) : ObservableObject, IDisposable
{
    private bool _isActive;
    private bool _hasAttention;
    private bool _isNotificationPulseActive;
    private string _agentActivity = string.Empty;
    private bool _isCollapsed;
    private bool _isVisibleInLayout = true;
    private bool _isZoomed;

    public PanelInstanceId Id { get; } = id;

    internal ScreenPanelDefinition? SourceDefinition { get; set; }

    public PanelKind Kind { get; } = kind;

    public string Title { get; } = title;

    public string KindLabel { get; } = kindLabel;

    public bool IsActive
    {
        get => _isActive;
        internal set => SetProperty(ref _isActive, value);
    }

    private ActivitySummary _liveActivity;

    public ActivitySummary LiveActivity
    {
        get => _liveActivity;
        internal set => SetProperty(ref _liveActivity, value);
    }

    /// <summary>
    /// Whether this asked to be noticed and has not been looked at since.
    ///
    /// Set from one place — the shell's notification centre — rather than
    /// computed here, for the same reason <see cref="IsActive"/> is: a flag
    /// that each level worked out for itself would need every level watching
    /// its children, and the levels already know nothing about each other.
    /// </summary>
    public bool HasAttention
    {
        get => _hasAttention;
        internal set => SetProperty(ref _hasAttention, value);
    }

    /// <summary>
    /// Whether the shell is briefly acknowledging a notification the user saw
    /// arrive in this exact panel. Unlike <see cref="HasAttention"/>, this is
    /// transient feedback rather than unread state and never bubbles upward.
    /// </summary>
    public bool IsNotificationPulseActive
    {
        get => _isNotificationPulseActive;
        internal set => SetProperty(ref _isNotificationPulseActive, value);
    }

    /// <summary>
    /// The trusted tool title while the governed agent is operating this exact
    /// panel. Empty means no agent action currently owns the panel boundary.
    /// </summary>
    public string AgentActivity => _agentActivity;

    public bool IsAgentActive => AgentActivity.Length > 0;

    internal void SetAgentActivity(string? activity)
    {
        var next = string.IsNullOrWhiteSpace(activity)
            ? string.Empty
            : string.Concat(activity);
        if (!SetProperty(ref _agentActivity, next, nameof(AgentActivity)))
        {
            return;
        }

        OnPropertyChanged(nameof(IsAgentActive));
    }

    public Symbol IconSymbol => WorkspaceIcons.SymbolFor(WorkspaceIcons.ForPanel(Kind));

    public bool IsCollapsed
    {
        get => _isCollapsed;
        internal set => SetProperty(ref _isCollapsed, value);
    }

    public bool IsVisibleInLayout
    {
        get => _isVisibleInLayout;
        internal set => SetProperty(ref _isVisibleInLayout, value);
    }

    public bool IsZoomed
    {
        get => _isZoomed;
        internal set => SetProperty(ref _isZoomed, value);
    }

    public int LayoutColumns { get; private set; } = 1;

    public int LayoutRows { get; private set; } = 1;

    public int LayoutColumn { get; private set; }

    public int LayoutRow { get; private set; }

    public int LayoutColumnSpan { get; private set; } = 1;

    public int LayoutRowSpan { get; private set; } = 1;

    public double LayoutMinimumWidth { get; private set; } = 220;

    public double LayoutMinimumHeight { get; private set; } = 140;

    /// <summary>Adopts a host-approved owner without replacing the running session.</summary>
    internal virtual void UpdateSessionOwner(SessionOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
    }

    public virtual void Dispose()
    {
    }

    internal void AssignLayout(
        int columns,
        int rows,
        LayoutGridBounds bounds,
        LayoutMinimumSize minimumSize)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(minimumSize);
        LayoutColumns = columns;
        LayoutRows = rows;
        LayoutColumn = bounds.Column;
        LayoutRow = bounds.Row;
        LayoutColumnSpan = bounds.ColumnSpan;
        LayoutRowSpan = bounds.RowSpan;
        LayoutMinimumWidth = minimumSize.Width;
        LayoutMinimumHeight = minimumSize.Height;
        NotifyLayoutChanged();
    }

    internal void UpdateLayoutGrid(int columns, int rows)
    {
        LayoutColumns = columns;
        LayoutRows = rows;
        OnPropertyChanged(nameof(LayoutColumns));
        OnPropertyChanged(nameof(LayoutRows));
    }

    private void NotifyLayoutChanged()
    {
        OnPropertyChanged(nameof(LayoutColumns));
        OnPropertyChanged(nameof(LayoutRows));
        OnPropertyChanged(nameof(LayoutColumn));
        OnPropertyChanged(nameof(LayoutRow));
        OnPropertyChanged(nameof(LayoutColumnSpan));
        OnPropertyChanged(nameof(LayoutRowSpan));
        OnPropertyChanged(nameof(LayoutMinimumWidth));
        OnPropertyChanged(nameof(LayoutMinimumHeight));
    }
}

public enum ConnectionPanelState
{
    Planning,
    Reconnecting,
    Ready,
    Failed,
    CredentialBrokerRequired,
    Disposed,
}

public sealed class TerminalRuntimePanelViewModel : RuntimePanelViewModel, IPanelNotificationSource
{
    private static readonly TimeSpan NotificationWatchRetryDelay =
        TimeSpan.FromMilliseconds(250);

    private readonly IConnectionRuntime _connectionRuntime;
    private readonly IConnectionSecurityRuntime? _connectionSecurityRuntime;
    private readonly ConnectionProfile _connection;
    private SessionOwner _owner;
    private TerminalRenderProfileSnapshot? _renderProfile;
    private readonly TerminalKeymapSnapshot? _keymap;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly ConnectionReconnectPolicy _reconnectPolicy;
    private readonly Func<TimeSpan, CancellationToken, Task> _reconnectDelay;
    private IReadOnlyList<string> _startupCommands;
    private CancellationTokenSource? _attempt;
    private EnsureTerminalSessionRequest? _sessionRequest;
    private readonly Func<TerminalRuntimePanelViewModel, SessionId, CancellationToken, IReadOnlyDictionary<string, string>>? _cliEnvironment;
    internal bool HasCliChannel => _cliEnvironment is not null;
    internal Func<TerminalRuntimePanelViewModel, SessionId, string[], CancellationToken, Task<CliResponse>>? CliCommandHandler { get; set; }

    private CancellationTokenSource? _notificationWatch;
    private CancellationTokenSource? _activityWatch;
    private SessionId? _notificationWatchSessionId;

    internal TerminalActivityView TerminalActivity { get; private set; } = new();

    internal ActivitySummary ProjectTerminalActivity(DateTimeOffset now, bool visible)
    {
        var summary = TerminalActivity.Project(now, visible);
        if (TerminalActivity.TakeAlert(now) is { } alert)
        {
            PublishNotification(alert);
        }

        return summary;
    }
    private bool _hasObservedActiveSession;
    private ConnectionPanelState _connectionState;
    private ConnectionRuntimeError? _connectionError;
    private string _connectionStatus = TerminalText.PreparingConnectionStatus;
    private string _connectionDetail = TerminalText.ValidatingProfileDetail;
    private string? _warningMessage;
    private SshHostKeyReview? _hostKeyReview;
    private ConnectionReconnectState _reconnectState;
    private int _reconnectAttempt;
    private TimeSpan? _nextReconnectDelay;
    private ConnectionReconnectMode _reconnectMode;
    private TerminalStartupCommandDispatchError? _startupCommandError;
    private bool _startupCommandOutcomePinned;
    private bool _startupCommandFailureStopped;
    private bool _isCopyMode;
    private bool _isContinuityActive;
    private readonly TerminalMultiplexerCoordinator? _multiplexerCoordinator;
    private TerminalMultiplexerSession? _multiplexerSession;
    private readonly string? _connectionDisplayName;
    private bool _disposed;
    private bool _isClosing;
    private SessionSnapshot? _endedWhileClosing;

    public TerminalRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        IConnectionRuntime connectionRuntime,
        ConnectionProfile connection,
        SessionOwner owner,
        PanelStartupBehavior startup,
        TerminalRenderProfileSnapshot? renderProfile,
        ISessionHostClient sessionClient,
        ClientId clientId,
        TerminalStartupCommandDispatcher startupCommandDispatcher,
        IConnectionSecurityRuntime? connectionSecurityRuntime = null,
        ConnectionReconnectPolicy? reconnectPolicy = null,
        Func<TimeSpan, CancellationToken, Task>? reconnectDelay = null,
        TerminalKeymapSnapshot? keymap = null,
        PanelSessionRole sessionRole = PanelSessionRole.Primary,
        TerminalMultiplexerCoordinator? multiplexerCoordinator = null,
        TerminalMultiplexerSession? multiplexerSession = null,
        string? connectionDisplayName = null,
        KubernetesTerminalTarget? kubernetesTarget = null,
        Func<TerminalRuntimePanelViewModel, SessionId, CancellationToken, IReadOnlyDictionary<string, string>>? cliEnvironment = null)
        : base(
            id,
            PanelKind.Terminal,
            title,
            kubernetesTarget is null ? KindBadges.Connection(connection.ConnectionKind) : "Kubernetes")
    {
        _cliEnvironment = cliEnvironment;
        KubernetesTarget = kubernetesTarget;
        _connectionRuntime = connectionRuntime ?? throw new ArgumentNullException(nameof(connectionRuntime));
        _connectionSecurityRuntime = connectionSecurityRuntime;
        _connection = WithPanelStartup(
            connection ?? throw new ArgumentNullException(nameof(connection)),
            startup ?? throw new ArgumentNullException(nameof(startup)));
        _owner = owner;
        _renderProfile = renderProfile;
        _keymap = keymap;
        _multiplexerCoordinator = multiplexerCoordinator;
        _multiplexerSession = multiplexerSession;
        _connectionDisplayName = connectionDisplayName;
        SessionRole = sessionRole;
        _reconnectPolicy = reconnectPolicy ?? ConnectionReconnectPolicy.InteractiveDefault;
        _reconnectDelay = reconnectDelay ?? ((delay, token) => Task.Delay(delay, token));
        _reconnectMode = connection.ConnectionKind == ConnectionKind.Local
            ? ConnectionReconnectMode.NotApplicable
            : ConnectionReconnectMode.BoundedBackoff;
        _startupCommands = Array.AsReadOnly(startup.Commands.ToArray());
        SessionClient = sessionClient ?? throw new ArgumentNullException(nameof(sessionClient));
        ClientId = clientId;
        StartupCommandContext = OperationContext.ForHuman(
            ClientId,
            idempotencyKey: IdempotencyKey.New());
        StartupCommandDispatcher = startupCommandDispatcher
            ?? throw new ArgumentNullException(nameof(startupCommandDispatcher));
        StartupCommandDispatchState = new TerminalStartupCommandDispatchState(
            _owner.PanelId,
            _startupCommands,
            StartupCommandContext,
            failurePolicy: startup.DeliveryFailurePolicy);
        StartupCommandDispatchState.DispatchCompleted +=
            OnStartupCommandDispatchCompleted;
        Initialization = RetryAsync();
    }

    /// <summary>
    /// The typeface, size, and palette this panel renders with.
    ///
    /// A panel used to keep the snapshot it was launched with, so saving a new
    /// terminal size changed the stored profile and nothing on screen: every open
    /// panel kept rendering at the size it started at until it was closed and
    /// reopened.
    /// </summary>
    public TerminalRenderProfileSnapshot? RenderProfile
    {
        get => _renderProfile;
        internal set
        {
            if (value is null || value.RendersSameAs(_renderProfile))
            {
                return;
            }

            _renderProfile = value;
            OnPropertyChanged();
        }
    }

    internal override void UpdateSessionOwner(SessionOwner owner)
    {
        if (_owner.WorkspaceId != owner.WorkspaceId)
        {
            TerminalActivity.StopAutomaticAccess();
            TerminalActivity.SetParticipant(null);
        }

        _owner = owner;
        if (_sessionRequest is { } request)
        {
            // Ownership changes neither the process nor its startup/notification
            // state. The normal request setter deliberately resets those.
            _sessionRequest = request with { Owner = owner };
            if (_activityWatch is not null)
            {
                StartActivityWatch(_sessionRequest);
            }

            OnPropertyChanged(nameof(SessionRequest));
        }
    }

    internal string? LaunchApp { get; private set; }

    internal void IncludeAgentOnLaunch(string app)
    {
        if (SessionRequest is null)
        {
            LaunchApp = app;
        }
        else
        {
            TerminalActivity.EnableIncludedAgent(app);
        }
    }

    public KubernetesTerminalTarget? KubernetesTarget { get; }

    public EnsureTerminalSessionRequest? SessionRequest
    {
        get => _sessionRequest;
        private set
        {
            if (!ReferenceEquals(_sessionRequest, value))
            {
                TerminalActivity.End();
                if (value is not null)
                {
                    TerminalActivity = new TerminalActivityView { IncludedApp = LaunchApp };
                    if (HasCliChannel && value.Launch is { KubernetesTarget: null, MultiplexerSession: null })
                    {
                        TerminalActivity.RegisterLocalCli(value.Owner.WorkspaceId, value.SessionId);
                    }

                    LaunchApp = null;
                    LiveActivity = default;
                }

                _sessionRequest = value;
                IsContinuityActive = false;
                HasObservedActiveSession = false;
                StopWatchingNotifications();
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasConnectionOverlay));
            }
        }
    }

    /// <summary>
    /// Raised when the terminal asks to be noticed — a bell, or an OSC 9 /
    /// OSC 777 notification. Raised on whatever thread the stream delivers on;
    /// the shell marshals it.
    /// </summary>
    public event EventHandler<PanelNotificationEvent>? NotificationReceived;

    /// <summary>
    /// Follows one session's requests to be noticed.
    ///
    /// Per panel rather than per workspace on purpose: the workspace graph
    /// watch only runs for the workspace on screen, and a notification from a
    /// workspace nobody is looking at is the entire point of the feature.
    /// </summary>
    private void EnsureNotificationWatch(SessionId sessionId)
    {
        var currentWatch = Volatile.Read(ref _notificationWatch);
        if (_disposed
            || (currentWatch is not null
                && _notificationWatchSessionId == sessionId))
        {
            return;
        }

        StopWatchingNotifications();
        var watch = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _notificationWatchSessionId = sessionId;
        Volatile.Write(ref _notificationWatch, watch);
        if (SessionRequest is { } request)
        {
            StartActivityWatch(request);
        }

        _ = WatchNotificationsAsync(sessionId, watch);
    }

    private void StartActivityWatch(EnsureTerminalSessionRequest request)
    {
        // The activity port is owner-scoped. Rebind it on a move without
        // disturbing the independent notification stream and its cursor.
        StopActivityWatch();
        _activityWatch = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _ = TerminalActivity.WatchAsync(
            SessionClient, ClientId, request, AvaloniaUiThreadDispatcher.Instance, _activityWatch.Token);
    }

    private void StopActivityWatch()
    {
        _activityWatch?.Cancel();
        _activityWatch?.Dispose();
        _activityWatch = null;
    }

    private void StopWatchingNotifications()
    {
        StopActivityWatch();
        _notificationWatchSessionId = null;
        var previous = Interlocked.Exchange(ref _notificationWatch, null);
        previous?.Cancel();
        previous?.Dispose();
    }

    private async Task WatchNotificationsAsync(
        SessionId sessionId,
        CancellationTokenSource watch)
    {
        var afterSequence = 0L;
        try
        {
            while (!watch.IsCancellationRequested)
            {
                try
                {
                    await foreach (var notification in SessionClient
                        .WatchNotificationsAsync(
                            new WatchSessionRequest(sessionId, afterSequence),
                            OperationContext.ForHuman(
                                ClientId,
                                idempotencyKey: IdempotencyKey.New()),
                            watch.Token)
                        .ConfigureAwait(false))
                    {
                        if (watch.IsCancellationRequested
                            || !ReferenceEquals(
                                Volatile.Read(ref _notificationWatch),
                                watch))
                        {
                            break;
                        }

                        afterSequence = Math.Max(afterSequence, notification.Sequence);
                        if (notification.Kind == PanelNotificationKind.Notification)
                        {
                            TerminalActivity.ExplicitNotification(notification.TimestampUtc);
                        }

                        var configured = ConfigureEffects(notification);
                        if (configured.Effects != PanelNotificationEffects.None)
                        {
                            PublishNotification(configured);
                        }
                    }
                }
                catch (OperationCanceledException) when (watch.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    // A transient transport failure must not permanently mute an
                    // otherwise healthy terminal. The cursor makes a resumed
                    // replay idempotent when the host retains recent events.
                    SecretSafeDiagnostics.WriteTraceAndStandardError(
                        "notifications.session-watch.failed",
                        exception);
                }

                await Task.Delay(NotificationWatchRetryDelay, watch.Token)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (watch.IsCancellationRequested)
        {
            // The panel closed or its session was replaced.
        }
        finally
        {
            if (Interlocked.CompareExchange(ref _notificationWatch, null, watch) == watch)
            {
                watch.Dispose();
            }
        }
    }

    private void PublishNotification(PanelNotificationEvent notification)
    {
        var subscribers = NotificationReceived;
        if (subscribers is null)
        {
            return;
        }

        foreach (EventHandler<PanelNotificationEvent> subscriber
                 in subscribers.GetInvocationList())
        {
            try
            {
                subscriber(this, notification);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // A producer event has no host-side replay. One observer must
                // never consume it on behalf of every later shell observer.
                SecretSafeDiagnostics.WriteTraceAndStandardError(
                    "notifications.terminal-subscriber.failed",
                    exception);
            }
        }
    }

    /// <summary>
    /// Whether a request to be noticed should reach the shell at all.
    ///
    /// The bell is the one the user has an opinion about, and until now that
    /// opinion had nowhere to land: the profile's bell mode was stored, edited,
    /// and read by nothing. A mode that asks only for a system alert is not
    /// asking for a mark on the tab.
    /// </summary>
    private PanelNotificationEvent ConfigureEffects(
        PanelNotificationEvent notification)
    {
        var effects = notification.Kind == PanelNotificationKind.Bell
            ? (RenderProfile?.BellMode ?? TerminalBellMode.Visual) switch
            {
                TerminalBellMode.Visual => PanelNotificationEffects.Visual,
                TerminalBellMode.System => PanelNotificationEffects.System,
                TerminalBellMode.SystemAndVisual =>
                    PanelNotificationEffects.System | PanelNotificationEffects.Visual,
                TerminalBellMode.Disabled => PanelNotificationEffects.None,
                _ => PanelNotificationEffects.Visual,
            }
            : PanelNotificationEffects.System | PanelNotificationEffects.Visual;
        return notification with { Effects = effects };
    }

    public bool HasObservedActiveSession
    {
        get => _hasObservedActiveSession;
        private set => SetProperty(ref _hasObservedActiveSession, value);
    }

    public ISessionHostClient SessionClient { get; }

    public PanelSessionRole SessionRole { get; }

    public ClientId ClientId { get; }

    public ConnectionId ConnectionId => _connection.Id;

    public ConnectionProfile Connection => _connection;

    public TerminalMultiplexerSession? MultiplexerSession
    {
        get => _multiplexerSession;
        private set
        {
            if (SetProperty(ref _multiplexerSession, value))
            {
                OnPropertyChanged(nameof(CanProceedWithoutContinuity));
            }
        }
    }

    /// <summary>
    /// True only after the accepted launch carried a multiplexer identity and
    /// that exact terminal became healthy. Planned or recovered metadata alone
    /// is not evidence that continuity is active.
    /// </summary>
    public bool IsContinuityActive
    {
        get => _isContinuityActive;
        private set => SetProperty(ref _isContinuityActive, value);
    }

    public string ConnectionDisplayName =>
        _connectionDisplayName ?? (_connection.Endpoint is ConnectionEndpoint.Local
            ? "Local"
            : _connection.Name);

    /// <summary>
    /// A logical location may be replayed after a crash. Startup commands are intentionally not
    /// exposed here because recovery must not repeat side effects whose delivery is uncertain.
    /// </summary>
    public string? RecoveryStartupLocation => _connection.Startup.Directory;

    /// <summary>
    /// The saved-screen batch identity outlives renderer recreation and reconnect attempts. The
    /// host fingerprint includes the session and command hash, so a possibly accepted
    /// write replays on the same session and is rejected rather than duplicated on a new one.
    /// </summary>
    public OperationContext StartupCommandContext { get; }

    public TerminalStartupCommandDispatcher StartupCommandDispatcher { get; }

    public TerminalStartupCommandDispatchState StartupCommandDispatchState { get; }

    /// <summary>
    /// The failure policy is pinned to this runtime panel's saved-screen definition instance.
    /// Replacing the durable definition affects future panels, not an already running terminal.
    /// </summary>
    public StartupCommandDeliveryFailurePolicy StartupCommandDeliveryFailurePolicy =>
        StartupCommandDispatchState.FailurePolicy;

    /// <summary>The terminal keymap this session launched with.</summary>
    internal TerminalKeymapSnapshot? Keymap => _keymap;

    public bool IsCopyMode
    {
        get => _isCopyMode;
        private set => SetProperty(ref _isCopyMode, value);
    }

    public bool EnterCopyMode()
    {
        if (IsCopyMode)
        {
            return false;
        }

        IsCopyMode = true;
        return true;
    }

    public bool ExitCopyMode()
    {
        if (!IsCopyMode)
        {
            return false;
        }

        IsCopyMode = false;
        return true;
    }

    public IReadOnlyList<string> StartupCommands
    {
        get => _startupCommands;
        private set
        {
            if (!ReferenceEquals(_startupCommands, value))
            {
                _startupCommands = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StartupCommandErrorDetail));
            }
        }
    }

    public Task Initialization { get; private set; }

    public TerminalStartupCommandDispatchError? StartupCommandError
    {
        get => _startupCommandError;
        private set
        {
            if (SetProperty(ref _startupCommandError, value))
            {
                ReportError(value?.Message, StartupCommandErrorTitle);
                OnPropertyChanged(nameof(HasStartupCommandError));
                OnPropertyChanged(nameof(StartupCommandErrorTitle));
                OnPropertyChanged(nameof(StartupCommandErrorDetail));
            }
        }
    }

    public bool HasStartupCommandError => StartupCommandError is not null;

    public string StartupCommandErrorTitle => StartupCommandError?.Code ==
        TerminalStartupCommandDispatchErrorCode.AuditPersistenceFailure
            ? WorkspacesText.StartupCommandAuditUnavailable
            : WorkspacesText.StartupCommandsNotConfirmed;

    public string StartupCommandErrorDetail
    {
        get
        {
            if (StartupCommandError is not { } error)
            {
                return string.Empty;
            }

            if (_startupCommandFailureStopped)
            {
                return WorkspacesText.StartupCommandsStopped(error.Message);
            }

            return error.Retryable && StartupCommands.Count > 0
                ? WorkspacesText.StartupCommandsRetrying(error.Message)
                : error.Message;
        }
    }

    public ConnectionPanelState ConnectionState
    {
        get => _connectionState;
        private set
        {
            if (_connectionState != value)
            {
                _connectionState = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsConnecting));
                OnPropertyChanged(nameof(HasConnectionOverlay));
                OnPropertyChanged(nameof(CanCancelConnection));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(CanProceedWithoutContinuity));
            }
        }
    }

    public ConnectionRuntimeError? ConnectionError
    {
        get => _connectionError;
        private set
        {
            if (!Equals(_connectionError, value))
            {
                ReportError(value?.Message, TerminalText.ConnectionFailedTitle);
                _connectionError = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(RecoveryLabel));
                OnPropertyChanged(nameof(CanProceedWithoutContinuity));
            }
        }
    }

    public string ConnectionStatus
    {
        get => _connectionStatus;
        private set => SetProperty(ref _connectionStatus, value);
    }

    public string ConnectionDetail
    {
        get => _connectionDetail;
        private set => SetProperty(ref _connectionDetail, value);
    }

    public string? WarningMessage
    {
        get => _warningMessage;
        private set
        {
            if (SetProperty(ref _warningMessage, value))
            {
                OnPropertyChanged(nameof(HasWarning));
            }
        }
    }

    public SshHostKeyReview? HostKeyReview
    {
        get => _hostKeyReview;
        private set
        {
            if (SetProperty(ref _hostKeyReview, value))
            {
                OnPropertyChanged(nameof(HasHostKeyReview));
                OnPropertyChanged(nameof(HostKeyReviewTitle));
                OnPropertyChanged(nameof(TrustedHostKeyFingerprint));
                OnPropertyChanged(nameof(TrustHostKeyLabel));
                OnPropertyChanged(nameof(CanTrustHostKey));
            }
        }
    }

    public ConnectionReconnectState ReconnectState
    {
        get => _reconnectState;
        private set
        {
            if (SetProperty(ref _reconnectState, value))
            {
                OnPropertyChanged(nameof(IsReconnecting));
                OnPropertyChanged(nameof(CanCancelConnection));
                OnPropertyChanged(nameof(CancelConnectionLabel));
                OnPropertyChanged(nameof(ReconnectStatus));
                OnPropertyChanged(nameof(CanRetry));
            }
        }
    }

    public int ReconnectAttempt
    {
        get => _reconnectAttempt;
        private set
        {
            if (SetProperty(ref _reconnectAttempt, value))
            {
                OnPropertyChanged(nameof(CancelConnectionLabel));
                OnPropertyChanged(nameof(ReconnectStatus));
            }
        }
    }

    public TimeSpan? NextReconnectDelay
    {
        get => _nextReconnectDelay;
        private set
        {
            if (SetProperty(ref _nextReconnectDelay, value))
            {
                OnPropertyChanged(nameof(ReconnectStatus));
            }
        }
    }

    public bool IsConnecting => ConnectionState is
        ConnectionPanelState.Planning or ConnectionPanelState.Reconnecting;

    public bool IsReconnecting => ReconnectState is
        ConnectionReconnectState.Waiting or
        ConnectionReconnectState.Attempting or
        ConnectionReconnectState.WaitingForSession;

    public bool HasConnectionOverlay => SessionRequest is null && !_disposed;

    public bool CanRetry => ConnectionState == ConnectionPanelState.Failed
        && ConnectionError is { } error
        && (error.Retryable
            || ReconnectState is ConnectionReconnectState.Cancelled or ConnectionReconnectState.Exhausted
            || error.RecoveryAction is ConnectionRecoveryAction.InstallRuntime
                or ConnectionRecoveryAction.UnlockSecretVault
                or ConnectionRecoveryAction.GrantPermission);

    public bool HasWarning => !string.IsNullOrWhiteSpace(WarningMessage);

    public bool CanProceedWithoutContinuity => !_disposed
        && ConnectionState == ConnectionPanelState.Failed
        && _connection.ConnectionKind == ConnectionKind.Ssh
        && MultiplexerSession is not null
        && ConnectionError?.Code is ConnectionRuntimeErrorCode.TerminalMultiplexerMissing
            or ConnectionRuntimeErrorCode.TerminalMultiplexerSessionMissing;

    public bool HasHostKeyReview => HostKeyReview is not null;

    public string HostKeyReviewTitle => HostKeyReview?.Disposition switch
    {
        SshHostKeyDisposition.Unknown => ConnectionsText.HostKeyReviewUnknownTitle,
        SshHostKeyDisposition.Changed => ConnectionsText.HostKeyReviewChangedTitle,
        SshHostKeyDisposition.Trusted => ConnectionsText.HostKeyReviewTrustedTitle,
        _ => string.Empty,
    };

    public string TrustedHostKeyFingerprint => HostKeyReview?.Trusted?.Sha256Fingerprint
        ?? ConnectionsText.NoPreviouslyTrustedKey;

    public string TrustHostKeyLabel => HostKeyReview?.Disposition == SshHostKeyDisposition.Changed
        ? ConnectionsText.ReplaceTrustedKeyButton
        : ConnectionsText.TrustHostKeyButton;

    public bool CanTrustHostKey => HostKeyReview?.Disposition is
        SshHostKeyDisposition.Unknown or SshHostKeyDisposition.Changed;

    public bool CanCancelConnection =>
        !_disposed
        && _attempt is { IsCancellationRequested: false }
        && IsConnecting;

    public string CancelConnectionLabel => ReconnectAttempt > 0
        ? TerminalText.CancelReconnect
        : TerminalText.CancelConnection;

    public string ReconnectStatus => ReconnectState switch
    {
        ConnectionReconnectState.Waiting when NextReconnectDelay is { } delay =>
            TerminalText.ReconnectWaiting(
                ReconnectAttempt.ToString(CultureInfo.CurrentCulture),
                _reconnectPolicy.MaximumAttempts.ToString(CultureInfo.CurrentCulture),
                delay.TotalSeconds.ToString("0.#", CultureInfo.CurrentCulture)),
        ConnectionReconnectState.Attempting =>
            TerminalText.ReconnectAttempting(
                ReconnectAttempt.ToString(CultureInfo.CurrentCulture),
                _reconnectPolicy.MaximumAttempts.ToString(CultureInfo.CurrentCulture)),
        ConnectionReconnectState.WaitingForSession => TerminalText.ReconnectWaitingForSession,
        ConnectionReconnectState.Connected => TerminalText.ReconnectConnected,
        ConnectionReconnectState.Exhausted => TerminalText.ReconnectExhausted,
        ConnectionReconnectState.Cancelled => TerminalText.ReconnectCanceled,
        _ => string.Empty,
    };

    public string RecoveryLabel => ConnectionError?.RecoveryAction switch
    {
        ConnectionRecoveryAction.ConfigureTerminalContinuity =>
            ConnectionError.Code == ConnectionRuntimeErrorCode.TerminalMultiplexerMissing
                ? TerminalText.RecoveryMultiplexerMissing
                : TerminalText.RecoverySessionMissing,
        ConnectionRecoveryAction.InstallRuntime => TerminalText.RecoveryInstallRuntime,
        ConnectionRecoveryAction.UnlockSecretVault => ConnectionsText.RecoveryUnlockSecretStore(PlatformTerms.SecretStore),
        ConnectionRecoveryAction.ProvideAuthentication => TerminalText.RecoveryProvideAuthentication,
        ConnectionRecoveryAction.ReviewHostKey => ConnectionsText.RecoveryReviewHostKey,
        ConnectionRecoveryAction.GrantPermission => ConnectionsText.RecoveryGrantPermission,
        ConnectionRecoveryAction.SelectContainer => TerminalText.RecoverySelectContainer,
        ConnectionRecoveryAction.SelectDistribution => TerminalText.RecoverySelectDistribution,
        ConnectionRecoveryAction.EditProfile => ConnectionsText.RecoveryEditProfile,
        ConnectionRecoveryAction.Retry or ConnectionRecoveryAction.Reconnect => CommonText.TryAgainSentence,
        _ => string.Empty,
    };

    public Task ProceedWithoutContinuityAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!CanProceedWithoutContinuity)
        {
            return Task.CompletedTask;
        }

        // Replan through the same authentication and host-key checks. Clearing
        // only this panel's identity also keeps later retries on plain SSH.
        MultiplexerSession = null;
        return RetryAsync();
    }

    public Task RetryAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsConnecting && _attempt is not null)
        {
            return Initialization;
        }

        ReconnectAttempt = 0;
        ReconnectState = ConnectionReconnectState.Idle;
        NextReconnectDelay = null;
        return StartConnectionLoop(waitBeforeFirstAttempt: false);
    }

    public void CancelConnection()
    {
        if (!CanCancelConnection)
        {
            return;
        }

        _attempt?.Cancel();
        SessionRequest = null;
        ConnectionError = ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.Cancelled);
        ReconnectState = ConnectionReconnectState.Cancelled;
        NextReconnectDelay = null;
        ConnectionState = ConnectionPanelState.Failed;
        ConnectionStatus = ReconnectAttempt > 0
            ? TerminalText.ReconnectCanceledStatus
            : TerminalText.ConnectionCanceledStatus;
        ConnectionDetail = TerminalText.CanceledDetail;
    }

    internal CancellationToken ConnectionAttemptToken =>
        _attempt?.Token ?? _lifetime.Token;

    internal bool IsCurrentConnectionAttempt(CancellationToken cancellationToken) =>
        _attempt is { } attempt && attempt.Token == cancellationToken;

    internal void CancelPendingConnection()
    {
        if (_disposed || HasObservedActiveSession)
        {
            return;
        }

        _attempt?.Cancel();
    }

    public async Task TrustHostKeyAsync(CancellationToken cancellationToken)
    {
        if (_connectionSecurityRuntime is null || HostKeyReview is not { } review)
        {
            return;
        }

        var action = review.RequiresExplicitReplacement
            ? SshHostKeyTrustAction.ReplaceChanged
            : SshHostKeyTrustAction.TrustNew;
        var result = await _connectionSecurityRuntime.TrustSshHostKeyAsync(
            new SshHostKeyTrustRequest(review.Id, review.ConnectionId, action),
            cancellationToken);
        if (result is ConnectionRuntimeResult<SshHostKeyReview>.Failure failure)
        {
            ConnectionError = failure.Error;
            ConnectionStatus = ConnectionsText.HostKeyNotTrustedStatus;
            ConnectionDetail = failure.Error.Message;
            return;
        }

        HostKeyReview = ((ConnectionRuntimeResult<SshHostKeyReview>.Success)result).Value;
        await RetryAsync();
    }

    /// <summary>
    /// The panel is being closed, which ends its session. Until it has gone,
    /// that end is what was asked for, not a failure: the panel keeps showing
    /// the session as it was rather than report it stopped unexpectedly or
    /// try to reconnect while its cell closes.
    /// </summary>
    internal void BeginClosing() => _isClosing = true;

    /// <summary>
    /// The close did not go through and the panel stays. If its session ended
    /// meanwhile, the panel now shows that.
    /// </summary>
    internal void AbandonClosing()
    {
        _isClosing = false;
        if (_endedWhileClosing is { } snapshot)
        {
            _endedWhileClosing = null;
            ObserveSessionSnapshot(snapshot);
        }
    }

    public void ObserveSessionSnapshot(SessionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (_disposed || SessionRequest?.SessionId != snapshot.Descriptor.Id)
        {
            return;
        }

        if (_isClosing
            && snapshot.Descriptor.Lifecycle is SessionLifecycle.Closed or SessionLifecycle.Failed)
        {
            _endedWhileClosing = snapshot;
            return;
        }

        var isExactSession =
            snapshot.Descriptor.Kind == PanelKind.Terminal
            && snapshot.Descriptor.Owner == _owner;
        var isExactActiveSession = isExactSession
            && snapshot.Descriptor.Lifecycle == SessionLifecycle.Active;
        HasObservedActiveSession = isExactActiveSession;
        if (isExactSession
            && snapshot.Descriptor.Lifecycle is
                SessionLifecycle.Starting or SessionLifecycle.Active)
        {
            // The host only exposes a notification stream after it has accepted
            // the session. Subscribing when the launch request is merely planned
            // races EnsureTerminalSessionAsync and leaves a permanently closed
            // watcher behind.
            EnsureNotificationWatch(snapshot.Descriptor.Id);
        }
        else if (isExactSession)
        {
            StopWatchingNotifications();
        }
        if (isExactActiveSession
            && snapshot.Descriptor.Health == SessionHealth.Healthy)
        {
            if (SessionRequest.Launch.MultiplexerSession is { } launchedMultiplexer)
            {
                MultiplexerSession = launchedMultiplexer.IsEstablished
                    ? launchedMultiplexer
                    : launchedMultiplexer.MarkEstablished();
                IsContinuityActive = true;
                if (_multiplexerCoordinator is not null)
                {
                    _ = _multiplexerCoordinator.RegisterAsync(
                        _connection,
                        MultiplexerSession,
                        CancellationToken.None).AsTask();
                }
            }
            else
            {
                // A runtime adapter may decline a requested launch feature.
                // Once its direct launch is accepted, stale intent must not be
                // persisted or presented as an established multiplexer.
                MultiplexerSession = null;
                IsContinuityActive = false;
            }
            ReconnectAttempt = 0;
            NextReconnectDelay = null;
            ReconnectState = ConnectionReconnectState.Connected;
            ConnectionState = ConnectionPanelState.Ready;
            ConnectionStatus = TerminalText.ConnectedStatus;
            ConnectionDetail = TerminalText.ConnectedDetail;
            return;
        }

        if (snapshot.Descriptor.Lifecycle == SessionLifecycle.Failed)
        {
            // These codes come from the local process-exit classifier, never
            // from terminal text. A retry cannot install a runtime or restore
            // a missing remote session, so present the required action instead.
            var continuityError = isExactSession && SessionRequest.Launch.MultiplexerSession is not null
                ? snapshot.Descriptor.Failure?.StableCode switch
                {
                    "connection_terminal_multiplexer_missing" => ConnectionRuntimeErrorCode.TerminalMultiplexerMissing,
                    "connection_terminal_multiplexer_session_missing" => ConnectionRuntimeErrorCode.TerminalMultiplexerSessionMissing,
                    _ => (ConnectionRuntimeErrorCode?)null,
                }
                : null;
            if (continuityError is { } code)
            {
                BeginAutomaticReconnect(ConnectionRuntimeError.Create(code));
                ReconnectState = ConnectionReconnectState.Idle;
                ConnectionStatus = code == ConnectionRuntimeErrorCode.TerminalMultiplexerMissing
                    ? TerminalText.ContinuityUnavailable
                    : TerminalText.SavedSessionUnavailable;
                return;
            }

            var error = ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.ProcessFailed) with
            {
                Retryable = snapshot.Descriptor.Failure?.Retryable ?? true,
            };
            BeginAutomaticReconnect(error);
            return;
        }

        if (snapshot.Descriptor.Lifecycle == SessionLifecycle.Closed)
        {
            SessionRequest = null;
            ConnectionError = ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.ProcessFailed);
            ConnectionState = ConnectionPanelState.Failed;
            ReconnectState = ConnectionReconnectState.Idle;
            ConnectionStatus = _connection.Endpoint is ConnectionEndpoint.Ssh
                ? TerminalText.ConnectionFailedStatus
                : TerminalText.SessionEndedStatus;
            ConnectionDetail = snapshot.Descriptor.StatusDetail;
        }
    }

    public void ObserveSessionInitializationFailure(SessionFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        if (_disposed)
        {
            return;
        }

        var error = ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.ProcessFailed) with
        {
            Retryable = failure.Retryable,
        };
        BeginAutomaticReconnect(error);
    }

    public void ObserveStartupCommandDispatch(TerminalStartupCommandDispatchResult result)
    {
        ObserveStartupCommandDispatch(StartupCommandContext, result);
    }

    public void ObserveStartupCommandDispatch(
        OperationContext context,
        TerminalStartupCommandDispatchResult result)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(result);
        if (_disposed
            || context.RequestId != StartupCommandContext.RequestId
            || context.IdempotencyKey != StartupCommandContext.IdempotencyKey)
        {
            return;
        }

        var mustStopAfterFailure = result.Error is { } error
            && (!error.Retryable
                || StartupCommandDeliveryFailurePolicy
                    == StartupCommandDeliveryFailurePolicy.StopAfterFirstDeliveryFailure);
        var outcomePinned = result.CommandsDelivered || mustStopAfterFailure;
        if (outcomePinned)
        {
            // This VM outlives replaceable renderers. Withdrawing the batch here keeps a completed
            // or terminally failed command delivery one-shot across reattach and reconnect.
            _startupCommandOutcomePinned = true;
            _startupCommandFailureStopped =
                mustStopAfterFailure && !result.CommandsDelivered;
            StartupCommands = [];
        }

        StartupCommandError = result.Error;
    }

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StartupCommandDispatchState.DispatchCompleted -=
            OnStartupCommandDispatchCompleted;
        StartupCommandDispatchState.Dispose();
        _lifetime.Cancel();
        _attempt?.Cancel();
        _attempt?.Dispose();
        _lifetime.Dispose();
        SessionRequest = null;
        ConnectionState = ConnectionPanelState.Disposed;
    }

    private void OnStartupCommandDispatchCompleted(
        object? sender,
        TerminalStartupCommandDispatchEventArgs eventArgs)
    {
        _ = sender;
        ObserveStartupCommandDispatch(eventArgs.Context, eventArgs.Result);
    }

    private Task StartConnectionLoop(bool waitBeforeFirstAttempt)
    {
        _attempt?.Cancel();
        _attempt?.Dispose();
        _attempt = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        OnPropertyChanged(nameof(CanCancelConnection));
        OnPropertyChanged(nameof(CancelConnectionLabel));
        SessionRequest = null;
        ConnectionError = null;
        if (!_startupCommandOutcomePinned)
        {
            StartupCommandError = null;
        }

        HostKeyReview = null;
        WarningMessage = null;
        ConnectionState = ConnectionPanelState.Planning;
        ConnectionStatus = TerminalText.PreparingConnectionStatus;
        ConnectionDetail = TerminalText.ValidatingProfileDetail;
        Initialization = RunConnectionLoopAsync(
            _attempt,
            waitBeforeFirstAttempt,
            _attempt.Token);
        return Initialization;
    }

    private async Task RunConnectionLoopAsync(
        CancellationTokenSource attempt,
        bool waitBeforeFirstAttempt,
        CancellationToken cancellationToken)
    {
        var mustWait = waitBeforeFirstAttempt;
        while (!cancellationToken.IsCancellationRequested)
        {
            if (mustWait)
            {
                if (ReconnectAttempt >= _reconnectPolicy.MaximumAttempts)
                {
                    ReconnectState = ConnectionReconnectState.Exhausted;
                    NextReconnectDelay = null;
                    ConnectionState = ConnectionPanelState.Failed;
                    ConnectionStatus = TerminalText.ConnectionUnavailableStatus;
                    ConnectionDetail = TerminalText.ReconnectExhaustedDetail;
                    return;
                }

                ReconnectAttempt++;
                NextReconnectDelay = _reconnectPolicy.DelayForAttempt(ReconnectAttempt);
                ReconnectState = ConnectionReconnectState.Waiting;
                ConnectionState = ConnectionPanelState.Reconnecting;
                ConnectionStatus = TerminalText.WaitingToReconnect;
                ConnectionDetail = ReconnectStatus;
                try
                {
                    await _reconnectDelay(NextReconnectDelay.Value, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                ReconnectState = ConnectionReconnectState.Attempting;
                NextReconnectDelay = null;
                ConnectionStatus = ConnectionsText.ProgressReconnecting;
                ConnectionDetail = ReconnectStatus;
            }

            var outcome = await PrepareSessionAsync(attempt, cancellationToken);
            if (!ReferenceEquals(_attempt, attempt) || _disposed || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (outcome.Request is { } request)
            {
                SessionRequest = request;
                ConnectionState = ConnectionPanelState.Ready;
                ReconnectState = ReconnectAttempt > 0
                    ? ConnectionReconnectState.WaitingForSession
                    : ConnectionReconnectState.Idle;
                ConnectionStatus = ReconnectAttempt > 0
                    ? TerminalText.StartingReconnected
                    : TerminalText.Starting;
                ConnectionDetail = TerminalText.PlanReadyDetail;
                return;
            }

            if (outcome.CredentialBrokerRequired)
            {
                ConnectionState = ConnectionPanelState.CredentialBrokerRequired;
                ReconnectState = ConnectionReconnectState.Idle;
                ConnectionStatus = TerminalText.CredentialDeliveryUnavailable;
                ConnectionDetail = TerminalText.CredentialDeliveryUnavailableDetail;
                return;
            }

            ConnectionError = outcome.Error;
            ConnectionState = ConnectionPanelState.Failed;
            ConnectionStatus = TerminalText.ConnectionUnavailableStatus;
            ConnectionDetail = outcome.Error?.Message ?? TerminalText.PrepareFailedDetail;
            if (outcome.Error is null || !ShouldReconnect(outcome.Error))
            {
                ReconnectState = ConnectionReconnectState.Idle;
                return;
            }

            mustWait = true;
        }
    }

    private async Task<ConnectionAttemptOutcome> PrepareSessionAsync(
        CancellationTokenSource attempt,
        CancellationToken cancellationToken)
    {
        var progress = new Progress<ConnectionProgress>(item =>
        {
            if (!ReferenceEquals(_attempt, attempt)
                || _disposed
                || ConnectionState is not (ConnectionPanelState.Planning or ConnectionPanelState.Reconnecting))
            {
                return;
            }

            ConnectionStatus = ProgressTitle(item.Stage);
            ConnectionDetail = item.Message;
        });

        var hostKeyError = await PrepareHostKeyAsync(progress, cancellationToken);
        if (hostKeyError is not null)
        {
            return ConnectionAttemptOutcome.Fail(hostKeyError);
        }

        ConnectionRuntimeResult<ConnectionOpenPlan> result;
        try
        {
            result = await _connectionRuntime.PlanOpenAsync(
                _connection,
                MultiplexerSession,
                progress,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ConnectionAttemptOutcome.Fail(
                ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.Cancelled));
        }
        catch (Exception exception)
        {
            SecretSafeDiagnostics.WriteTraceAndStandardError(
                "connections.terminal-prepare.failed",
                exception);
            result = ConnectionRuntimeResult<ConnectionOpenPlan>.Fail(
                ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.ProcessFailed));
        }

        if (result is ConnectionRuntimeResult<ConnectionOpenPlan>.Failure failure)
        {
            return ConnectionAttemptOutcome.Fail(failure.Error);
        }

        var plan = ((ConnectionRuntimeResult<ConnectionOpenPlan>.Success)result).Value;
        _reconnectMode = plan.ReconnectMode;
        WarningMessage = DescribeWarnings(plan.Warnings);
        if (plan.RequiresSecretBroker)
        {
            return ConnectionAttemptOutcome.BrokerRequired();
        }

        var launch = plan.Launch.WithPresentationProfiles(
            _renderProfile,
            _keymap);
        var startupCommands = StartupCommandDispatchState.Commands;
        if (startupCommands.Count == 1
            && DockerContainerShellCommand.IsContainerShellCommand(startupCommands[0]))
        {
            launch = launch.WithShellActivityFallback(
                TerminalShellActivityFallback.PromptShape);
        }

        var sessionId = SessionId.New();
        if (_cliEnvironment is not null && _connection.ConnectionKind == ConnectionKind.Local
            && launch is { KubernetesTarget: null, MultiplexerSession: null })
        {
            launch = launch.WithProcessEnvironment(_cliEnvironment(this, sessionId, attempt.Token));
        }

        return ConnectionAttemptOutcome.Succeed(new EnsureTerminalSessionRequest(
            sessionId,
            _owner,
            Title,
            launch,
            SessionRole));
    }

    private async Task<ConnectionRuntimeError?> PrepareHostKeyAsync(
        IProgress<ConnectionProgress> progress,
        CancellationToken cancellationToken)
    {
        if (_connectionRuntime is IWorkspaceIsolationTerminalRuntime
            || _connectionSecurityRuntime is null
            || _connection.Endpoint is not ConnectionEndpoint.Ssh
            || _connection.HostKeyPolicy == SshHostKeyPolicy.InsecureIgnore)
        {
            return null;
        }

        var inspected = await _connectionSecurityRuntime.PrepareSshHostKeyAsync(
            _connection,
            progress,
            cancellationToken);
        if (inspected is ConnectionRuntimeResult<SshHostKeyReview>.Failure failure)
        {
            return failure.Error;
        }

        var review = ((ConnectionRuntimeResult<SshHostKeyReview>.Success)inspected).Value;
        if (review.Disposition == SshHostKeyDisposition.Unknown
            && _connection.HostKeyPolicy == SshHostKeyPolicy.AcceptNew)
        {
            var trusted = await _connectionSecurityRuntime.TrustSshHostKeyAsync(
                new SshHostKeyTrustRequest(
                    review.Id,
                    review.ConnectionId,
                    SshHostKeyTrustAction.TrustNew),
                cancellationToken);
            return trusted is ConnectionRuntimeResult<SshHostKeyReview>.Failure trustFailure
                ? trustFailure.Error
                : null;
        }

        HostKeyReview = review.Disposition is SshHostKeyDisposition.Unknown or SshHostKeyDisposition.Changed
            ? review
            : null;
        return review.Disposition switch
        {
            SshHostKeyDisposition.Unknown =>
                ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.UnknownHostKey),
            SshHostKeyDisposition.Changed =>
                ConnectionRuntimeError.Create(ConnectionRuntimeErrorCode.HostKeyChanged),
            _ => null,
        };
    }

    private void BeginAutomaticReconnect(ConnectionRuntimeError error)
    {
        SessionRequest = null;
        ConnectionError = error;
        if (!ShouldReconnect(error))
        {
            ConnectionState = ConnectionPanelState.Failed;
            ConnectionStatus = TerminalText.ConnectionUnavailableStatus;
            ConnectionDetail = error.Message;
            return;
        }

        _ = StartConnectionLoop(waitBeforeFirstAttempt: true);
    }

    private bool ShouldReconnect(ConnectionRuntimeError error) =>
        _reconnectMode == ConnectionReconnectMode.BoundedBackoff
        && error.Retryable
        && error.RecoveryAction is ConnectionRecoveryAction.Retry or ConnectionRecoveryAction.Reconnect;

    private static ConnectionProfile WithPanelStartup(
        ConnectionProfile connection,
        PanelStartupBehavior startup) =>
        new(
            connection.Id,
            connection.SchemaVersion,
            connection.Name,
            connection.Endpoint,
            connection.Authentication,
            new ConnectionStartup(
                startup.Location ?? connection.Startup.Directory,
                connection.Startup.Environment),
            connection.KeepAlive,
            connection.HostKeyPolicy,
            connection.Tags)
        {
            OwnerWorkspaceId = connection.OwnerWorkspaceId,
        };

    private static string ProgressTitle(ConnectionProgressStage stage) => stage switch
    {
        ConnectionProgressStage.ValidatingProfile => TerminalText.ProgressValidatingProfile,
        ConnectionProgressStage.DetectingRuntime => ConnectionsText.ProgressDetectingRuntime,
        ConnectionProgressStage.ResolvingCredentials => ConnectionsText.ProgressCheckingCredentials,
        ConnectionProgressStage.BuildingLaunchPlan => TerminalText.ProgressBuildingLaunchPlan,
        ConnectionProgressStage.InspectingHostKey => ConnectionsText.ProgressInspectingHostKey,
        ConnectionProgressStage.Authenticating => ConnectionsText.ProgressAuthenticating,
        ConnectionProgressStage.ProbingEndpoint => TerminalText.ProgressProbingEndpoint,
        ConnectionProgressStage.Reconnecting => ConnectionsText.ProgressReconnecting,
        ConnectionProgressStage.Completed => TerminalText.ProgressCompleted,
        _ => TerminalText.PreparingConnectionStatus,
    };

    private static string? DescribeWarnings(IReadOnlyList<ConnectionPlanWarning> warnings)
    {
        if (warnings.Count == 0)
        {
            return null;
        }

        var messages = warnings.Select(warning => warning switch
        {
            ConnectionPlanWarning.HostKeyVerificationDisabled =>
                TerminalText.WarningHostKeyVerificationDisabled,
            ConnectionPlanWarning.SecretBrokerRequired =>
                TerminalText.WarningSecretBrokerRequired,
            ConnectionPlanWarning.RemoteEnvironmentRequiresServerAcceptance =>
                TerminalText.WarningRemoteEnvironment,
            ConnectionPlanWarning.SshStartupDirectoryRequiresPosixShell =>
                TerminalText.WarningStartupDirectory,
            _ => throw new ArgumentOutOfRangeException(nameof(warnings), warning, null),
        });
        return string.Join(' ', messages);
    }

    private sealed record ConnectionAttemptOutcome(
        EnsureTerminalSessionRequest? Request,
        ConnectionRuntimeError? Error,
        bool CredentialBrokerRequired)
    {
        public static ConnectionAttemptOutcome Succeed(EnsureTerminalSessionRequest request) =>
            new(request, null, false);

        public static ConnectionAttemptOutcome Fail(ConnectionRuntimeError error) =>
            new(null, error, false);

        public static ConnectionAttemptOutcome BrokerRequired() => new(null, null, true);
    }
}

public class UnavailableRuntimePanelViewModel(
    PanelInstanceId id,
    PanelKind kind,
    string title,
    string kindLabel,
    string capabilityMessage)
    : RuntimePanelViewModel(id, kind, title, kindLabel)
{
    public string CapabilityMessage { get; protected set; } = capabilityMessage;

    public virtual string StateHeading => WorkspacesText.PanelUnavailableHeading;

    public virtual string? StateActionLabel => null;

    public virtual System.Windows.Input.ICommand? StateActionCommand => null;
}
