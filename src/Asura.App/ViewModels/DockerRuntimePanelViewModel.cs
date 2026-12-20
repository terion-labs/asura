using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Asura.Docker;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

/// <summary>
/// Projects one Docker engine into the three-column resource browser. The engine
/// client owns command execution and parsing; this type owns only selection,
/// presentation state, and user-initiated refresh/action sequencing.
/// </summary>
public sealed class DockerRuntimePanelViewModel : RuntimePanelViewModel
{
    private const int LogPageSize = 500;
    private static readonly TimeSpan LogFollowInterval = TimeSpan.FromSeconds(2);
    private readonly IDockerEngineClient _client;
    private readonly ConnectionProfile _connection;
    private readonly CancellationTokenSource _lifetime = new();
    private HostedPanelSessionLink? _hostedSession;
    private ISessionHostClient? _hostSessionClient;
    private Task _hostInitialization = Task.CompletedTask;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly SemaphoreSlim _logGate = new(1, 1);
    private readonly AsyncActionCommand _refreshCommand;
    private readonly AsyncActionCommand _startCommand;
    private readonly AsyncActionCommand _stopCommand;
    private readonly AsyncActionCommand _restartCommand;
    private readonly AsyncActionCommand _pauseCommand;
    private readonly AsyncActionCommand _resumeCommand;
    private readonly Dictionary<string, TerminalRuntimePanelViewModel> _inlineShells =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, FileRuntimePanelViewModel> _fileBrowsers =
        new(StringComparer.Ordinal);
    private IReadOnlyList<DockerResourceItemViewModel> _resources = [];
    private IReadOnlyList<DockerContainerStackViewModel> _containerStacks = [];
    private DockerResourceItemViewModel? _selectedResource;
    private TerminalRuntimePanelViewModel? _inlineShell;
    private FileRuntimePanelViewModel? _fileBrowser;
    private DockerEngineSnapshot? _snapshot;
    private DockerResourceInspection? _inspection;
    private DockerPanelSection _section;
    private DockerPanelDetail _detail;
    private readonly DockerLogWindow _logRows = [];
    private bool _logWindowClipped;
    private string _logSearchText = string.Empty;
    private string? _activeLogSearchText;
    private int _logSearchContext;
    private string? _oldestLogTimestamp;
    private string? _newestLogTimestamp;
    private string? _loadedLogContainerId;
    private string? _logIssueMessage;
    private bool _hasOlderLogs;
    private bool _isLoadingLogs;
    private bool _followLogs = true;
    private bool _isDownloadingLogs;
    private long _logScrollToEndRequest;
    private string _statusText = DockerText.StatusConnecting;
    private string _shellStateTitle = DockerText.ShellOpeningTitle;
    private string _shellStateMessage = InlineShellMessage;
    private string? _issueTitle;
    private string? _issueMessage;
    private bool _showsDockerInstallHelp;
    private bool _isRefreshing;
    private bool _isLoadingDetail;
    private bool _isResolvingShell;
    private bool _isCalculatingVolumeSizes;
    private bool _isEngineUnavailable;
    private bool _isRunningStackAction;
    private bool _volumeUsageLoaded;
    private bool _disposed;
    private CancellationTokenSource? _detailCancellation;
    private CancellationTokenSource? _logCancellation;
    private CancellationTokenSource? _logFollowCancellation;
    private CancellationTokenSource? _volumeUsageCancellation;
    private Task _volumeUsageLoading = Task.CompletedTask;
    private readonly string? _connectionDisplayName;
    // Names the toolbar control by its own tooltip, so the person can find it.
    private static string InlineShellMessage => DockerText.InlineShellMessage;
    private bool _hasShellFailure;

    public DockerRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        IDockerEngineClient client,
        ConnectionProfile connection,
        string? connectionDisplayName = null)
        : base(id, PanelKind.Docker, title, "Docker")
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _connectionDisplayName = connectionDisplayName;
        if (connection.Endpoint is not (ConnectionEndpoint.Local or ConnectionEndpoint.Ssh))
        {
            throw new ArgumentException(
                "Docker panels require a local or SSH connection.",
                nameof(connection));
        }

        _refreshCommand = new AsyncActionCommand(
            RefreshAsync,
            () => !_disposed && !IsRefreshing);
        _startCommand = ActionCommand(
            DockerContainerAction.Start,
            () => SelectedResource is { IsContainer: true, IsRunning: false, IsPaused: false });
        _stopCommand = ActionCommand(
            DockerContainerAction.Stop,
            () => SelectedResource is
            { IsContainer: true, IsRunning: true }
                or { IsContainer: true, IsPaused: true });
        _restartCommand = ActionCommand(
            DockerContainerAction.Restart,
            () => SelectedResource is
            { IsContainer: true, IsPaused: true }
                or { IsContainer: true, IsRunning: true });
        _pauseCommand = ActionCommand(
            DockerContainerAction.Pause,
            () => SelectedResource is { IsContainer: true, IsRunning: true, IsPaused: false });
        _resumeCommand = ActionCommand(
            DockerContainerAction.Resume,
            () => SelectedResource is { IsContainer: true, IsPaused: true });
        Initialization = RefreshAsync();
    }

    public Task Initialization { get; }

    public SessionId? HostedSessionId => _hostedSession?.SessionId;

    public CapabilitySet HostedCapabilities =>
        _hostedSession?.Capabilities ?? CapabilitySet.Empty;

    public bool HasHostedSession => _hostedSession?.IsLinked == true;

    internal override void UpdateSessionOwner(SessionOwner owner)
    {
        _hostedSession?.UpdateOwner(owner);
        foreach (var shell in _inlineShells.Values)
        {
            shell.UpdateSessionOwner(owner);
        }
    }

    public Task StartHostingAsync(
        ISessionHostClient sessionClient,
        ClientId clientId,
        SessionOwner owner)
    {
        ArgumentNullException.ThrowIfNull(sessionClient);
        ArgumentNullException.ThrowIfNull(owner);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_hostedSession is not null)
        {
            return _hostInitialization;
        }

        _hostSessionClient = sessionClient;
        _hostedSession = new HostedPanelSessionLink(
            sessionClient,
            clientId,
            owner,
            PanelKind.Docker);
        _hostInitialization = InitializeHostedSessionAsync();
        return _hostInitialization;
    }

    public ConnectionId ConnectionId => _connection.Id;

    public ConnectionProfile Connection => _connection;

    public string ConnectionDisplayName =>
        _connectionDisplayName
        ?? (_connection.Endpoint is ConnectionEndpoint.Local ? DockerText.ConnectionLocal : _connection.Name);

    public DockerPanelSection Section
    {
        get => _section;
        private set
        {
            if (SetProperty(ref _section, value))
            {
                PublishSectionState();
            }
        }
    }

    /// <summary>The section's name, as the heading above its list.</summary>
    public string SectionTitle => Section switch
    {
        DockerPanelSection.Containers => DockerText.ContainersSection,
        DockerPanelSection.Images => DockerText.ImagesSection,
        DockerPanelSection.Volumes => DockerText.VolumesSection,
        _ => DockerText.NetworksSection,
    };

    /// <summary>
    /// The section as a position in the section list and the narrow segmented
    /// control, both of which bind to it two-way.
    /// </summary>
    public int SectionIndex
    {
        get => (int)Section;
        set
        {
            if (Enum.IsDefined((DockerPanelSection)value))
            {
                SelectSection((DockerPanelSection)value);
            }
        }
    }

    public DockerPanelDetail Detail
    {
        get => _detail;
        private set
        {
            if (SetProperty(ref _detail, value))
            {
                PublishDetailState();
                if (value == DockerPanelDetail.Logs)
                {
                    StartFollowingLogs();
                }
                else
                {
                    StopFollowingLogs();
                }
            }
        }
    }

    public IReadOnlyList<DockerResourceItemViewModel> Resources
    {
        get => _resources;
        private set
        {
            if (SetProperty(ref _resources, value))
            {
                OnPropertyChanged(nameof(ResourceCount));
                OnPropertyChanged(nameof(ResourceSummary));
            }
        }
    }

    public int ResourceCount => Resources.Count;

    public string ResourceSummary => IsVolumesSection && IsCalculatingVolumeSizes
        ? DockerText.ResourceSummaryLoadingSizes(ResourceCount)
        : DockerText.ResourceCount(ResourceCount);

    public bool ShowVolumeSizeLoading => IsVolumesSection && IsCalculatingVolumeSizes;

    public bool ShowResourceProgress => IsRefreshing || ShowVolumeSizeLoading;

    public IReadOnlyList<DockerContainerStackViewModel> ContainerStacks
    {
        get => _containerStacks;
        private set => SetProperty(ref _containerStacks, value);
    }

    public DockerResourceItemViewModel? SelectedResource
    {
        get => _selectedResource;
        set
        {
            if (!SetProperty(ref _selectedResource, value))
            {
                value?.IsSelected = true;

                return;
            }

            foreach (var resource in Resources)
            {
                resource.IsSelected = ReferenceEquals(resource, value);
            }

            InlineShell = value?.Container is { } container
                ? _inlineShells.GetValueOrDefault(container.Id)
                : null;
            FileBrowser = value is not null && CanBrowseFiles
                ? GetOrCreateFileBrowser(value.Resource)
                : null;
            // The listing that was on screen is no longer spared, so one of a
            // container that stopped or went away is dropped now.
            ForgetFileBrowsersOfIdleContainers();

            ResetShellState();
            Inspection = null;
            ResetLogs();
            PublishSelectionState();
            if (!IsDetailAvailable(Detail))
            {
                Detail = DockerPanelDetail.Info;
            }

            if (Detail == DockerPanelDetail.Files)
            {
                _ = FileBrowser?.StartInitialization();
            }

            _ = LoadSelectedResourceAsync();
        }
    }

    public TerminalRuntimePanelViewModel? InlineShell
    {
        get => _inlineShell;
        private set
        {
            if (SetProperty(ref _inlineShell, value))
            {
                OnPropertyChanged(nameof(HasInlineShell));
                NotifyShellPresentation();
            }
        }
    }

    public FileRuntimePanelViewModel? FileBrowser
    {
        get => _fileBrowser;
        private set
        {
            if (SetProperty(ref _fileBrowser, value))
            {
                OnPropertyChanged(nameof(HasFileBrowser));
            }
        }
    }

    public DockerEngineSnapshot? Snapshot
    {
        get => _snapshot;
        private set
        {
            if (SetProperty(ref _snapshot, value))
            {
                ForgetFileBrowsersOfIdleContainers();
                PublishSnapshotState();
            }
        }
    }

    public DockerResourceInspection? Inspection
    {
        get => _inspection;
        private set
        {
            if (SetProperty(ref _inspection, value))
            {
                OnPropertyChanged(nameof(HasInspection));
                OnPropertyChanged(nameof(InspectionRows));
            }
        }
    }

    /// <summary>The Info view's rows, dates and sizes written the application's way.</summary>
    public IReadOnlyList<DockerInspectionRow> InspectionRows => Inspection is { } inspection
        ? [.. inspection.Properties.Select(DockerInspectionRow.From)]
        : [];

    public ObservableCollection<DockerLogRowViewModel> LogRows => _logRows;

    /// <summary>
    /// The search field's text. A search runs on Return; emptying the field —
    /// its clear button, Escape, or deleting the last character — ends the
    /// search that is showing, as clearing a search field does everywhere.
    /// </summary>
    public string LogSearchText
    {
        get => _logSearchText;
        set
        {
            if (SetProperty(ref _logSearchText, value ?? string.Empty)
                && _logSearchText.Length == 0
                && IsLogSearchActive)
            {
                _ = ClearLogSearchAsync();
            }
        }
    }

    public int LogSearchContext
    {
        get => _logSearchContext;
        set
        {
            if (SetProperty(ref _logSearchContext, Math.Clamp(value, 0, 100)))
            {
                OnPropertyChanged(nameof(LogSearchContextInput));
            }
        }
    }

    /// <summary>
    /// Matches Avalonia's nullable decimal editor value so an empty or partial
    /// numeric edit never requires a failing string-to-int binding conversion.
    /// </summary>
    public decimal? LogSearchContextInput
    {
        get => LogSearchContext;
        set => LogSearchContext = value is null
            ? 0
            : decimal.ToInt32(decimal.Truncate(Math.Clamp(value.Value, 0m, 100m)));
    }

    public string? LogIssueMessage
    {
        get => _logIssueMessage;
        private set
        {
            if (SetProperty(ref _logIssueMessage, value))
            {
                ReportError(value, DockerText.LogsErrorTitle);
                OnPropertyChanged(nameof(HasLogIssue));
            }
        }
    }

    public bool HasOlderLogs
    {
        get => _hasOlderLogs;
        private set => SetProperty(ref _hasOlderLogs, value);
    }

    public bool IsLoadingLogs
    {
        get => _isLoadingLogs;
        private set => SetProperty(ref _isLoadingLogs, value);
    }

    public bool FollowLogs
    {
        get => _followLogs;
        set
        {
            if (!SetProperty(ref _followLogs, value))
            {
                return;
            }

            if (value)
            {
                RequestLogScrollToEnd();
                StartFollowingLogs();
            }
            else
            {
                StopFollowingLogs();
            }
        }
    }

    public bool IsDownloadingLogs
    {
        get => _isDownloadingLogs;
        private set => SetProperty(ref _isDownloadingLogs, value);
    }

    public long LogScrollToEndRequest
    {
        get => _logScrollToEndRequest;
        private set => SetProperty(ref _logScrollToEndRequest, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string? IssueTitle
    {
        get => _issueTitle;
        private set
        {
            if (SetProperty(ref _issueTitle, value))
            {
                OnPropertyChanged(nameof(HasIssue));
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    public string? IssueMessage
    {
        get => _issueMessage;
        private set
        {
            if (SetProperty(ref _issueMessage, value))
            {
                ReportError(value, IssueTitle);
            }
        }
    }

    public bool ShowsDockerInstallHelp
    {
        get => _showsDockerInstallHelp;
        private set => SetProperty(ref _showsDockerInstallHelp, value);
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (SetProperty(ref _isRefreshing, value))
            {
                PublishEngineStatus();
                _refreshCommand.RaiseCanExecuteChanged();
                PublishContainerActionState();
                RaiseContainerActionCanExecuteChanged();
                OnPropertyChanged(nameof(ShowLoading));
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(ShowResourceProgress));
            }
        }
    }

    public bool IsLoadingDetail
    {
        get => _isLoadingDetail;
        private set => SetProperty(ref _isLoadingDetail, value);
    }

    public bool IsResolvingShell
    {
        get => _isResolvingShell;
        private set
        {
            if (SetProperty(ref _isResolvingShell, value))
            {
                NotifyShellPresentation();
            }
        }
    }

    /// <summary>
    /// Finding or starting the shell failed. Only then does the Shell view
    /// offer Retry; while the shell is still being found it shows progress.
    /// </summary>
    public bool HasShellFailure
    {
        get => _hasShellFailure;
        private set
        {
            if (SetProperty(ref _hasShellFailure, value))
            {
                NotifyShellPresentation();
            }
        }
    }

    /// <summary>The shell is being found or opened: a progress state, no Retry.</summary>
    public bool ShowShellProgress => !HasInlineShell && !HasShellFailure && (IsResolvingShell || CanOpenShell);

    public bool ShowShellFailure => !HasInlineShell && HasShellFailure;

    /// <summary>Nothing to open: the selected container isn't running.</summary>
    public bool ShowShellIdle => !HasInlineShell && !HasShellFailure && !ShowShellProgress;

    private void NotifyShellPresentation()
    {
        OnPropertyChanged(nameof(CanRetryShell));
        OnPropertyChanged(nameof(ShowShellProgress));
        OnPropertyChanged(nameof(ShowShellFailure));
        OnPropertyChanged(nameof(ShowShellIdle));
    }

    public bool IsCalculatingVolumeSizes
    {
        get => _isCalculatingVolumeSizes;
        private set
        {
            if (SetProperty(ref _isCalculatingVolumeSizes, value))
            {
                OnPropertyChanged(nameof(ResourceSummary));
                OnPropertyChanged(nameof(ShowVolumeSizeLoading));
                OnPropertyChanged(nameof(ShowResourceProgress));
            }
        }
    }

    public Task VolumeUsageLoading => _volumeUsageLoading;

    public string ShellStateTitle
    {
        get => _shellStateTitle;
        private set => SetProperty(ref _shellStateTitle, value);
    }

    public string ShellStateMessage
    {
        get => _shellStateMessage;
        private set => SetProperty(ref _shellStateMessage, value);
    }

    public bool IsContainersSection => Section == DockerPanelSection.Containers;

    public bool IsImagesSection => Section == DockerPanelSection.Images;

    public bool IsVolumesSection => Section == DockerPanelSection.Volumes;

    public bool IsNetworksSection => Section == DockerPanelSection.Networks;

    public bool IsInfoDetail => Detail == DockerPanelDetail.Info;

    public bool IsLogsDetail => Detail == DockerPanelDetail.Logs;

    public bool IsShellDetail => Detail == DockerPanelDetail.Shell;

    public bool IsFilesDetail => Detail == DockerPanelDetail.Files;

    public bool IsJsonDetail => Detail == DockerPanelDetail.Json;

    public bool HasSnapshot => Snapshot is not null;

    public bool HasIssue => IssueTitle is not null;

    public bool HasSelection => SelectedResource is not null;

    public bool HasInspection => Inspection is not null;

    public bool HasLogs => LogRows.Count > 0;

    public bool HasLogIssue => LogIssueMessage is not null;

    public bool IsLogSearchActive => _activeLogSearchText is not null;

    public bool CanFollowLogs => !IsLogSearchActive;

    public string LogResultSummary => _logWindowClipped
        ? DockerText.LogWindowClipped
        : IsLogSearchActive ? DockerText.MatchingRowCount(LogRows.Count) : DockerText.LoadedRowCount(LogRows.Count);

    public string LogDownloadFileName => SelectedResource?.Container is { } container
        ? string.Create(CultureInfo.InvariantCulture, $"{SanitizeFileName(container.Name)}-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.log")
        : "container.log";

    public bool HasInlineShell => InlineShell is not null;

    public bool HasFileBrowser => FileBrowser is not null;

    public bool CanRetryShell => HasShellFailure && !IsResolvingShell && !HasInlineShell;

    public bool ShowLoading => IsRefreshing && !HasSnapshot;

    public bool ShowEmptyState =>
        HasSnapshot && !IsRefreshing && !HasSelection && !HasIssue;

    public bool CanOpenShell => SelectedResource is { IsContainer: true, IsRunning: true };

    public bool CanStartSelectedContainer =>
        !IsRefreshing
        && SelectedResource is { IsContainer: true, IsRunning: false, IsPaused: false };

    public bool CanStopSelectedContainer =>
        !IsRefreshing
        && SelectedResource is
    { IsContainer: true, IsRunning: true }
            or { IsContainer: true, IsPaused: true };

    public bool CanRestartSelectedContainer =>
        !IsRefreshing
        && SelectedResource is
    { IsContainer: true, IsPaused: true }
            or { IsContainer: true, IsRunning: true };

    public bool CanPauseSelectedContainer =>
        !IsRefreshing
        && SelectedResource is { IsContainer: true, IsRunning: true, IsPaused: false };

    public bool CanResumeSelectedContainer =>
        !IsRefreshing
        && SelectedResource is { IsContainer: true, IsPaused: true };

    public bool SelectedContainerIsStopped =>
        SelectedResource is { IsContainer: true, IsRunning: false, IsPaused: false };

    public bool SelectedContainerIsActive =>
        SelectedResource is
    { IsContainer: true, IsRunning: true }
            or { IsContainer: true, IsPaused: true };

    /// <summary>
    /// A container's files are read through docker exec, so like its shell
    /// they need it running: a stopped one answered with the daemon's
    /// "container … is not running" as a failed file operation. Images and
    /// volumes are read through a throwaway container and are always
    /// browsable.
    /// </summary>
    public bool CanBrowseFiles =>
        SelectedResource is { IsContainer: true, IsRunning: true }
        || SelectedResource?.Resource.Kind is DockerResourceKind.Image or DockerResourceKind.Volume;

    /// <summary>Why a dimmed view is dimmed, where starting the container would help.</summary>
    public string ShellTabToolTip => SelectedResource switch
    {
        { IsContainer: true, IsPaused: true } => DockerText.ShellNeedsResume,
        { IsContainer: true, IsRunning: false } => DockerText.ShellNeedsStart,
        _ => DockerText.ShellView,
    };

    public string FilesTabToolTip => SelectedResource switch
    {
        { IsContainer: true, IsPaused: true } => DockerText.FilesNeedResume,
        { IsContainer: true, IsRunning: false } => DockerText.FilesNeedStart,
        _ => DockerText.FilesView,
    };

    /// <summary>
    /// Whether each view applies to the selection. The views stay in place
    /// and are dimmed when they do not apply, so none moves under the pointer
    /// as the selection changes.
    /// </summary>
    public bool CanShowLogs => SelectedResource?.IsContainer == true;

    public bool CanShowShell => CanOpenShell;

    public bool CanShowFiles => CanBrowseFiles;

    public bool CanShowJson => HasSelection;

    /// <summary>The detail view's position in the segmented control.</summary>
    public int DetailIndex => (int)Detail;

    /// <summary>The current view's name, which the narrow view pop-up shows.</summary>
    public string DetailTitle => Detail switch
    {
        DockerPanelDetail.Logs => DockerText.LogsView,
        DockerPanelDetail.Shell => DockerText.ShellView,
        DockerPanelDetail.Files => DockerText.FilesView,
        DockerPanelDetail.Json => "JSON",
        _ => DockerText.InfoView,
    };

    /// <summary>
    /// The engine's state for the header's status mark: reachable, still
    /// being reached, or not answering. It was a green dot whatever happened.
    /// </summary>
    public StatusTone EngineStatusTone => _isEngineUnavailable
        ? StatusTone.Danger
        : HasSnapshot ? StatusTone.Success
        : IsRefreshing ? StatusTone.Warning
        : StatusTone.Neutral;

    public string EngineStatusLabel => EngineStatusTone switch
    {
        StatusTone.Success => DockerText.EngineConnectedStatus(ConnectionDisplayName),
        StatusTone.Danger => DockerText.EngineUnavailableStatus(ConnectionDisplayName),
        StatusTone.Warning => DockerText.EngineConnectingStatus(ConnectionDisplayName),
        _ => DockerText.EngineNotConnectedStatus(ConnectionDisplayName),
    };

    public Symbol EngineStatusGlyph => StatusToneGlyph.For(EngineStatusTone);

    public int ContainerCount => Snapshot?.Containers.Count ?? 0;

    public int RunningContainerCount => Snapshot?.Containers.Count(item => item.IsRunning) ?? 0;

    public int ImageCount => Snapshot?.Images.Count ?? 0;

    public int VolumeCount => Snapshot?.Volumes.Count ?? 0;

    public int NetworkCount => Snapshot?.Networks.Count ?? 0;

    public string EngineVersion => Snapshot?.Engine.Version ?? "—";

    public string EnginePlatform => Snapshot is { } snapshot
        ? $"{snapshot.Engine.OperatingSystem} · {snapshot.Engine.Architecture}"
        : DockerText.EnginePlatformUnknown;

    public ICommand RefreshCommand => _refreshCommand;

    public ICommand StartCommand => _startCommand;

    public ICommand StopCommand => _stopCommand;

    public ICommand RestartCommand => _restartCommand;

    public ICommand PauseCommand => _pauseCommand;

    public ICommand ResumeCommand => _resumeCommand;

    public async Task RunStackActionAsync(
        DockerContainerStackViewModel stack,
        DockerContainerAction action)
    {
        ArgumentNullException.ThrowIfNull(stack);
        if (_disposed
            || IsRefreshing
            || _isRunningStackAction
            || !ContainerStacks.Contains(stack))
        {
            return;
        }

        var targets = stack.Containers
            .Where(container => CanApplyStackAction(container, action))
            .ToArray();
        if (targets.Length == 0)
        {
            return;
        }

        _isRunningStackAction = true;
        IssueTitle = null;
        IssueMessage = null;
        DockerError? firstFailure = null;
        try
        {
            foreach (var target in targets)
            {
                var result = await _client.RunContainerActionAsync(
                    _connection,
                    target.Resource.Id,
                    action,
                    _lifetime.Token);
                if (result is DockerResult<bool>.Failure failure)
                {
                    firstFailure ??= failure.Error;
                }
            }

            await RefreshAsync();
            if (firstFailure is not null)
            {
                PresentFailure(
                    firstFailure,
                    DockerText.StackActionFailed(ActionVerb(action), stack.Name));
                return;
            }

            StatusText = DockerText.StackActionDone(ActionVerb(action), stack.Name, targets.Length);
        }
        finally
        {
            _isRunningStackAction = false;
        }
    }

    public void SelectSection(DockerPanelSection section)
    {
        if (_disposed || Section == section)
        {
            return;
        }

        Section = section;
        ProjectResources(section);
        SelectedResource = Resources.FirstOrDefault();
        Detail = DockerPanelDetail.Info;
        if (section == DockerPanelSection.Volumes)
        {
            StartVolumeUsageLoad();
        }
    }

    public void SelectDetail(DockerPanelDetail detail)
    {
        if (_disposed || Detail == detail)
        {
            return;
        }

        if (!IsDetailAvailable(detail))
        {
            return;
        }

        Detail = detail;
        if (detail == DockerPanelDetail.Logs && _loadedLogContainerId is null)
        {
            _ = LoadInitialLogsAsync();
        }

        else if (detail == DockerPanelDetail.Files)
        {
            _ = FileBrowser?.StartInitialization();
        }
    }

    public void SelectResource(DockerResourceItemViewModel resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        if (!Resources.Contains(resource))
        {
            throw new ArgumentOutOfRangeException(
                nameof(resource),
                "The selected Docker resource must belong to this panel.");
        }

        SelectedResource = resource;
    }

    public void AttachInlineShell(
        string containerId,
        TerminalRuntimePanelViewModel shell)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(containerId);
        ArgumentNullException.ThrowIfNull(shell);
        if (_disposed)
        {
            shell.Dispose();
            return;
        }

        if (_inlineShells.Remove(containerId, out var previous))
        {
            previous.Dispose();
        }

        _inlineShells.Add(containerId, shell);
        if (string.Equals(SelectedResource?.Container?.Id, containerId, StringComparison.Ordinal))
        {
            InlineShell = shell;
            ResetShellState();
        }
    }

    public void BeginShellResolution(string containerId)
    {
        if (!string.Equals(SelectedResource?.Container?.Id, containerId, StringComparison.Ordinal))
        {
            return;
        }

        ShellStateTitle = DockerText.ShellFindingTitle;
        ShellStateMessage = DockerText.ShellFindingMessage;
        HasShellFailure = false;
        IsResolvingShell = true;
    }

    public void PresentShellResolutionFailure(string containerId, DockerError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (!string.Equals(SelectedResource?.Container?.Id, containerId, StringComparison.Ordinal))
        {
            return;
        }

        Detail = DockerPanelDetail.Shell;
        ShellStateTitle = error.Code == DockerErrorCode.ShellUnavailable
            ? DockerText.ShellNotFoundTitle
            : DockerText.ShellUnavailableTitle;
        ShellStateMessage = error.Message;
        HasShellFailure = true;
        IsResolvingShell = false;
    }

    public void CompleteShellResolution(string containerId)
    {
        if (string.Equals(SelectedResource?.Container?.Id, containerId, StringComparison.Ordinal))
        {
            ResetShellState();
        }
    }

    public async Task RefreshAsync()
    {
        if (_disposed || !await _refreshGate.WaitAsync(0, _lifetime.Token))
        {
            return;
        }

        IsRefreshing = true;
        IssueTitle = null;
        IssueMessage = null;
        ShowsDockerInstallHelp = false;
        CancelVolumeUsageLoad();
        _volumeUsageLoaded = false;
        try
        {
            var selected = SelectedResource?.Resource;
            var result = await _client.ReadSnapshotAsync(_connection, _lifetime.Token);
            if (result is DockerResult<DockerEngineSnapshot>.Failure failure)
            {
                SetEngineUnavailable(true);
                PresentFailure(failure.Error, DockerText.UnavailableTitle);
                return;
            }

            SetEngineUnavailable(false);
            Snapshot = ((DockerResult<DockerEngineSnapshot>.Success)result).Value;
            ProjectResources(Section);
            SelectedResource = selected is null
                ? Resources.FirstOrDefault()
                : Resources.FirstOrDefault(item =>
                    item.Resource.Kind == selected.Kind
                    && string.Equals(item.Resource.Id, selected.Id, StringComparison.Ordinal))
                    ?? Resources.FirstOrDefault();
            StatusText = DockerText.EngineRunningStatus(RunningContainerCount, EngineVersion);
            QueueHostedSessionEnsure();
            if (Section == DockerPanelSection.Volumes)
            {
                StartVolumeUsageLoad();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        finally
        {
            IsRefreshing = false;
            _refreshGate.Release();
        }
    }

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _hostedSession?.Dispose();
        _lifetime.Cancel();
        CancelVolumeUsageLoad();
        _detailCancellation?.Cancel();
        _detailCancellation?.Dispose();
        CancelLogLoad();
        StopFollowingLogs();
        foreach (var shell in _inlineShells.Values)
        {
            shell.Dispose();
        }

        _inlineShells.Clear();
        foreach (var browser in _fileBrowsers.Values)
        {
            browser.Dispose();
        }

        _fileBrowsers.Clear();
        InlineShell = null;
        FileBrowser = null;
        _lifetime.Dispose();
        base.Dispose();
    }

    private async Task InitializeHostedSessionAsync()
    {
        try
        {
            await Initialization.ConfigureAwait(true);
            if (_disposed || Snapshot is null || _hostedSession?.IsLinked == true)
            {
                return;
            }

            await EnsureHostedSessionAsync(_lifetime.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch
        {
            // Docker's direct human client is independent of the governed
            // hosted projection, so the panel stays usable when hosting fails.
        }
    }

    private void QueueHostedSessionEnsure()
    {
        if (_hostedSession is not null && _hostSessionClient is not null)
        {
            _ = EnsureHostedSessionAsync(_lifetime.Token);
        }
    }

    private Task<bool> EnsureHostedSessionAsync(CancellationToken cancellationToken)
    {
        var hosted = _hostedSession;
        var sessionClient = _hostSessionClient;
        if (hosted is null || sessionClient is null || _disposed)
        {
            return Task.FromResult(false);
        }

        var target = new DockerSessionTarget(_connection, bindingRevision: 0);
        return hosted.EnsureAsync(
            (sessionId, context, token) =>
                sessionClient.EnsureDockerSessionAsync(
                    new EnsureDockerSessionRequest(
                        sessionId,
                        hosted.Owner,
                        Title,
                        target),
                    context,
                    token),
            cancellationToken);
    }

    private AsyncActionCommand ActionCommand(
        DockerContainerAction action,
        Func<bool> canExecute) => new(
        () => RunContainerActionAsync(action),
        () => !_disposed && !IsRefreshing && canExecute());

    private async Task RunContainerActionAsync(DockerContainerAction action)
    {
        if (SelectedResource?.Container is not { } container)
        {
            return;
        }

        IssueTitle = null;
        IssueMessage = null;
        var result = await _client.RunContainerActionAsync(
            _connection,
            container.Id,
            action,
            _lifetime.Token);
        if (result is DockerResult<bool>.Failure failure)
        {
            PresentFailure(failure.Error, DockerText.ContainerActionFailed(ActionVerb(action)));
            return;
        }

        StatusText = DockerText.ContainerActionDone(ActionVerb(action));
        await RefreshAsync();
    }

    private async Task LoadSelectedResourceAsync()
    {
        var selected = SelectedResource;
        if (selected is null || _disposed)
        {
            return;
        }

        var cancellation = BeginDetailLoad();
        IsLoadingDetail = true;
        try
        {
            var result = await _client.InspectAsync(
                _connection,
                selected.Resource,
                cancellation.Token);
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            if (result is DockerResult<DockerResourceInspection>.Failure failure)
            {
                PresentFailure(failure.Error, DockerText.InspectFailedTitle);
                return;
            }

            Inspection = ((DockerResult<DockerResourceInspection>.Success)result).Value;
            if (Detail == DockerPanelDetail.Logs && _loadedLogContainerId is null)
            {
                await LoadInitialLogsAsync();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (!cancellation.IsCancellationRequested)
            {
                IsLoadingDetail = false;
            }
        }
    }

    public async Task SearchLogsAsync()
    {
        if (_disposed)
        {
            return;
        }

        var query = LogSearchText.Trim();
        if (query.Length == 0)
        {
            await ClearLogSearchAsync();
            return;
        }

        _activeLogSearchText = query;
        PublishLogModeState();
        StopFollowingLogs();
        await LoadInitialLogsAsync(force: true);
    }

    public async Task ClearLogSearchAsync()
    {
        if (_activeLogSearchText is null)
        {
            LogSearchText = string.Empty;
            return;
        }

        _activeLogSearchText = null;
        LogSearchText = string.Empty;
        PublishLogModeState();
        await LoadInitialLogsAsync(force: true);
    }

    public async Task<bool> LoadOlderLogsAsync()
    {
        if (_disposed
            || !HasOlderLogs
            || _oldestLogTimestamp is null
            || SelectedResource?.Container is not { } container)
        {
            return false;
        }

        try
        {
            if (!await _logGate.WaitAsync(0, _lifetime.Token))
            {
                return false;
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return false;
        }

        IsLoadingLogs = true;
        try
        {
            var expectedContainerId = container.Id;
            var result = await _client.ReadContainerLogsAsync(
                _connection,
                CreateLogRequest(container.Id, beforeTimestamp: _oldestLogTimestamp),
                _lifetime.Token);
            if (_disposed || !string.Equals(SelectedResource?.Container?.Id, expectedContainerId, StringComparison.Ordinal))
            {
                return false;
            }

            if (result is DockerResult<DockerContainerLogPage>.Failure failure)
            {
                LogIssueMessage = failure.Error.Message;
                return false;
            }

            var page = ((DockerResult<DockerContainerLogPage>.Success)result).Value;
            var prependCount = PrependWithoutOverlap(page.Lines);
            // A cursor shared by more than a page of rows may never move.
            // Stop retrying the same page and leave the download route visible.
            var advanced = page.OldestTimestamp is { } older
                && !string.Equals(_oldestLogTimestamp, older, StringComparison.Ordinal);
            _oldestLogTimestamp = page.OldestTimestamp ?? _oldestLogTimestamp;
            HasOlderLogs = page.HasOlder && advanced;
            _logWindowClipped |= page.HasOlder && !advanced;
            PublishLogRowsState();
            return prependCount > 0;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            IsLoadingLogs = false;
            _logGate.Release();
        }
    }

    public async Task<DockerResult<bool>> DownloadLogsAsync(
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (SelectedResource?.Container is not { } container || _disposed)
        {
            return new DockerResult<bool>.Failure(new DockerError(
                DockerErrorCode.CommandFailed,
                DockerText.DownloadLogsNoSelection,
                false));
        }

        IsDownloadingLogs = true;
        LogIssueMessage = null;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            _lifetime.Token,
            cancellationToken);
        try
        {
            var result = await _client.DownloadContainerLogsAsync(
                _connection,
                container.Id,
                destination,
                linked.Token);
            if (result is DockerResult<bool>.Failure failure)
            {
                LogIssueMessage = failure.Error.Message;
            }

            return result;
        }
        finally
        {
            IsDownloadingLogs = false;
        }
    }

    private async Task LoadInitialLogsAsync(bool force = false)
    {
        if (SelectedResource?.Container is not { } container
            || _disposed
            || (!force && string.Equals(_loadedLogContainerId, container.Id, StringComparison.Ordinal)))
        {
            return;
        }

        try
        {
            await _logGate.WaitAsync(_lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        if (!force && string.Equals(_loadedLogContainerId, container.Id, StringComparison.Ordinal))
        {
            _logGate.Release();
            return;
        }

        CancelLogLoad();
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _logCancellation = cancellation;
        IsLoadingLogs = true;
        LogIssueMessage = null;
        try
        {
            var expectedContainerId = container.Id;
            var emptyLogCursor = DateTimeOffset.UtcNow.ToString("O");
            var result = await _client.ReadContainerLogsAsync(
                _connection,
                CreateLogRequest(container.Id),
                cancellation.Token);
            if (cancellation.IsCancellationRequested
                || _disposed
                || !string.Equals(SelectedResource?.Container?.Id, expectedContainerId, StringComparison.Ordinal))
            {
                return;
            }

            if (result is DockerResult<DockerContainerLogPage>.Failure failure)
            {
                LogIssueMessage = failure.Error.Message;
                return;
            }

            var page = ((DockerResult<DockerContainerLogPage>.Success)result).Value;
            _logWindowClipped = _logRows.Replace(page.Lines.Select(ToLogRow), keepNewest: true);
            _loadedLogContainerId = expectedContainerId;
            _oldestLogTimestamp = _logWindowClipped ? _logRows.OldestTimestamp : page.OldestTimestamp;
            _newestLogTimestamp = page.NewestTimestamp ?? emptyLogCursor;
            HasOlderLogs = page.HasOlder || _logWindowClipped;
            PublishLogRowsState();
            RequestLogScrollToEnd();
            StartFollowingLogs();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_logCancellation, cancellation))
            {
                _logCancellation = null;
            }

            cancellation.Dispose();
            IsLoadingLogs = false;
            _logGate.Release();
        }
    }

    private DockerContainerLogRequest CreateLogRequest(
        string containerId,
        string? beforeTimestamp = null,
        string? sinceTimestamp = null) => new(
        containerId,
        LogPageSize,
        beforeTimestamp,
        sinceTimestamp,
        _activeLogSearchText,
        LogSearchContext);

    private int PrependWithoutOverlap(IReadOnlyList<DockerContainerLogLine> lines)
    {
        var overlap = FindPrependOverlap(lines);
        var count = lines.Count - overlap;
        if (count > 0 && _logRows.Replace(lines.Take(count).Select(ToLogRow).Concat(_logRows), keepNewest: false))
        {
            _logWindowClipped = true;
            // Resuming follow starts at the actual tail, not a discarded one.
            _newestLogTimestamp = _logRows.NewestTimestamp ?? _newestLogTimestamp;
        }

        return count;
    }

    private int FindPrependOverlap(IReadOnlyList<DockerContainerLogLine> lines)
    {
        var maximum = Math.Min(lines.Count, _logRows.Count);
        for (var length = maximum; length > 0; length--)
        {
            var matches = true;
            for (var index = 0; index < length; index++)
            {
                if (!SameLogLine(lines[lines.Count - length + index], _logRows[index]))
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                return length;
            }
        }

        return 0;
    }

    private int AppendWithoutOverlap(IReadOnlyList<DockerContainerLogLine> lines)
    {
        var maximum = Math.Min(lines.Count, _logRows.Count);
        var overlap = 0;
        for (var length = maximum; length > 0; length--)
        {
            var matches = true;
            for (var index = 0; index < length; index++)
            {
                if (!SameLogLine(lines[index], _logRows[_logRows.Count - length + index]))
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                overlap = length;
                break;
            }
        }

        if (overlap < lines.Count
            && _logRows.Replace(_logRows.Concat(lines.Skip(overlap).Select(ToLogRow)), keepNewest: true))
        {
            _logWindowClipped = true;
            _oldestLogTimestamp = _logRows.OldestTimestamp;
            HasOlderLogs = true;
        }

        return lines.Count - overlap;
    }

    private void StartFollowingLogs()
    {
        if (_disposed
            || !FollowLogs
            || IsLogSearchActive
            || !IsLogsDetail
            || _loadedLogContainerId is null
            || _logFollowCancellation is not null)
        {
            return;
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _logFollowCancellation = cancellation;
        _ = FollowLogsAsync(cancellation);
    }

    private async Task FollowLogsAsync(CancellationTokenSource cancellation)
    {
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                await Task.Delay(LogFollowInterval, cancellation.Token);
                await LoadNewerLogsAsync(cancellation.Token);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_logFollowCancellation, cancellation))
            {
                _logFollowCancellation = null;
            }

            cancellation.Dispose();
        }
    }

    internal async Task LoadNewerLogsAsync(CancellationToken cancellationToken)
    {
        if (_disposed || !FollowLogs || IsLogSearchActive || !IsLogsDetail
            || _newestLogTimestamp is null
            || SelectedResource?.Container is not { } container
            || !await _logGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        try
        {
            var expectedContainerId = container.Id;
            var result = await _client.ReadContainerLogsAsync(
                _connection,
                CreateLogRequest(container.Id, sinceTimestamp: _newestLogTimestamp),
                cancellationToken);
            if (_disposed || cancellationToken.IsCancellationRequested || !FollowLogs || IsLogSearchActive
                || !IsLogsDetail || !string.Equals(SelectedResource?.Container?.Id, expectedContainerId, StringComparison.Ordinal))
            {
                return;
            }

            if (result is DockerResult<DockerContainerLogPage>.Failure failure)
            {
                LogIssueMessage = failure.Error.Message;
                return;
            }

            var page = ((DockerResult<DockerContainerLogPage>.Success)result).Value;
            LogIssueMessage = null;
            if (page.HasOlder)
            {
                // Docker returns the newest page since the cursor. Do not splice
                // it onto unrelated rows across a silent gap. Start a contiguous
                // window here and let upward paging recover the omitted range.
                _logWindowClipped = true;
                _logRows.Replace(page.Lines.Select(ToLogRow), keepNewest: true);
                _oldestLogTimestamp = _logRows.OldestTimestamp;
                HasOlderLogs = true;
            }
            else if (AppendWithoutOverlap(page.Lines) == 0)
            {
                return;
            }

            _newestLogTimestamp = page.NewestTimestamp ?? _newestLogTimestamp;
            PublishLogRowsState();
            RequestLogScrollToEnd();
        }
        finally
        {
            _logGate.Release();
        }
    }

    private void ResetLogs()
    {
        CancelLogLoad();
        StopFollowingLogs();
        _logRows.Clear();
        _logWindowClipped = false;
        _loadedLogContainerId = null;
        _oldestLogTimestamp = null;
        _newestLogTimestamp = null;
        _activeLogSearchText = null;
        LogSearchText = string.Empty;
        HasOlderLogs = false;
        LogIssueMessage = null;
        PublishLogRowsState();
        PublishLogModeState();
    }

    private void CancelLogLoad()
    {
        var cancellation = Interlocked.Exchange(ref _logCancellation, null);
        cancellation?.Cancel();
    }

    private void StopFollowingLogs()
    {
        var cancellation = Interlocked.Exchange(ref _logFollowCancellation, null);
        cancellation?.Cancel();
    }

    private void RequestLogScrollToEnd() =>
        LogScrollToEndRequest = unchecked(LogScrollToEndRequest + 1);

    private void PublishLogRowsState()
    {
        OnPropertyChanged(nameof(HasLogs));
        OnPropertyChanged(nameof(LogResultSummary));
    }

    private void PublishLogModeState()
    {
        OnPropertyChanged(nameof(IsLogSearchActive));
        OnPropertyChanged(nameof(CanFollowLogs));
        OnPropertyChanged(nameof(LogResultSummary));
    }

    private DockerLogRowViewModel ToLogRow(DockerContainerLogLine line)
    {
        var segments = BuildLogMessageSegments(line.Message, _activeLogSearchText);
        return new(line.Timestamp, line.Message, line.StartsContextBlock, segments)
        {
            // A search shows lines around each match; those are context, and
            // step back so the matches lead.
            IsContextLine = !string.IsNullOrEmpty(_activeLogSearchText)
                && !segments.Any(segment => segment.IsMatch),
        };
    }

    private static IReadOnlyList<DockerLogTextSegmentViewModel> BuildLogMessageSegments(
        string message,
        string? searchText)
    {
        if (string.IsNullOrEmpty(searchText))
        {
            return Array.AsReadOnly(
                [new DockerLogTextSegmentViewModel(message, false)]);
        }

        var segments = new List<DockerLogTextSegmentViewModel>();
        var position = 0;
        while (position < message.Length)
        {
            // Highlighting a one-character search must not allocate millions
            // of view models on a long line. Preserve the entire remaining text.
            if (segments.Count >= 256)
            {
                segments.Add(new DockerLogTextSegmentViewModel(message[position..], false));
                break;
            }

            var match = message.IndexOf(
                searchText,
                position,
                StringComparison.OrdinalIgnoreCase);
            if (match < 0)
            {
                segments.Add(new DockerLogTextSegmentViewModel(message[position..], false));
                break;
            }

            if (match > position)
            {
                segments.Add(new DockerLogTextSegmentViewModel(
                    message[position..match],
                    false));
            }

            var matchEnd = match + searchText.Length;
            segments.Add(new DockerLogTextSegmentViewModel(message[match..matchEnd], true));
            position = matchEnd;
        }

        return segments.AsReadOnly();
    }

    private static bool SameLogLine(
        DockerContainerLogLine left,
        DockerLogRowViewModel right) =>
        string.Equals(left.Timestamp, right.Timestamp, StringComparison.Ordinal)
        && string.Equals(left.Message, right.Message, StringComparison.Ordinal);

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var characters = value.Select(character => invalid.Contains(character) ? '-' : character);
        return new string([.. characters]);
    }

    private CancellationTokenSource BeginDetailLoad()
    {
        var previous = Interlocked.Exchange(ref _detailCancellation, null);
        previous?.Cancel();
        previous?.Dispose();
        var current = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _detailCancellation = current;
        return current;
    }

    private void StartVolumeUsageLoad()
    {
        if (_disposed
            || _volumeUsageLoaded
            || _volumeUsageCancellation is not null
            || Snapshot is not { } snapshot)
        {
            return;
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _volumeUsageCancellation = cancellation;
        _volumeUsageLoading = LoadVolumeUsageAsync(snapshot, cancellation);
    }

    private async Task LoadVolumeUsageAsync(
        DockerEngineSnapshot expectedSnapshot,
        CancellationTokenSource cancellation)
    {
        IsCalculatingVolumeSizes = true;
        try
        {
            var result = await _client.ReadVolumeUsageAsync(
                _connection,
                cancellation.Token);
            if (cancellation.IsCancellationRequested
                || _disposed
                || !ReferenceEquals(Snapshot, expectedSnapshot))
            {
                return;
            }

            _volumeUsageLoaded = true;
            if (result is not DockerResult<IReadOnlyList<DockerVolumeUsage>>.Success success)
            {
                return;
            }

            var usageByName = success.Value
                .GroupBy(item => item.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var selected = SelectedResource?.Resource;
            Snapshot = expectedSnapshot with
            {
                Volumes = Array.AsReadOnly(expectedSnapshot.Volumes
                    .Select(volume => usageByName.TryGetValue(volume.Name, out var usage)
                        ? volume with { Size = usage.Size, SizeBytes = usage.SizeBytes }
                        : volume)
                    .ToArray()),
            };
            if (Section == DockerPanelSection.Volumes)
            {
                ProjectResources(Section);
                SelectedResource = selected is null
                    ? Resources.FirstOrDefault()
                    : Resources.FirstOrDefault(item =>
                        item.Resource.Kind == selected.Kind
                        && string.Equals(item.Resource.Id, selected.Id, StringComparison.Ordinal))
                        ?? Resources.FirstOrDefault();
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_volumeUsageCancellation, cancellation))
            {
                _volumeUsageCancellation = null;
                IsCalculatingVolumeSizes = false;
            }

            cancellation.Dispose();
        }
    }

    private void CancelVolumeUsageLoad()
    {
        var cancellation = Interlocked.Exchange(ref _volumeUsageCancellation, null);
        cancellation?.Cancel();
        IsCalculatingVolumeSizes = false;
    }

    private void ProjectResources(DockerPanelSection section)
    {
        if (Snapshot is not { } snapshot)
        {
            ContainerStacks = [];
            Resources = [];
            return;
        }

        if (section == DockerPanelSection.Containers)
        {
            ContainerStacks = Array.AsReadOnly(snapshot.Containers
                .GroupBy(container => container.StackName, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var containers = Array.AsReadOnly(group
                        .OrderByDescending(container => container.IsRunning)
                        .ThenByDescending(container => container.IsPaused)
                        .ThenBy(container => container.Name, DisplayOrder.Instance)
                        .Select(DockerResourceItemViewModel.From)
                        .ToArray());
                    return new DockerContainerStackViewModel(
                        group.Key,
                        containers,
                        containers.Count(container => container.IsRunning),
                        group.All(container => container.IsStandalone));
                })
                .OrderBy(stack => stack.IsStandalone)
                .ThenByDescending(stack => stack.HasRunningContainers)
                .ThenBy(stack => stack.Name, DisplayOrder.Instance)
                .ToArray());
            Resources = Array.AsReadOnly(ContainerStacks
                .SelectMany(stack => stack.Containers)
                .ToArray());
            return;
        }

        ContainerStacks = [];
        Resources = ResourcesFor(section, snapshot);
    }

    private static IReadOnlyList<DockerResourceItemViewModel> ResourcesFor(
        DockerPanelSection section,
        DockerEngineSnapshot snapshot)
    {

        return section switch
        {
            DockerPanelSection.Containers => throw new ArgumentOutOfRangeException(
                nameof(section), section, "Containers are projected by stack."),
            DockerPanelSection.Images => Array.AsReadOnly(
                snapshot.Images.Select(DockerResourceItemViewModel.From).ToArray()),
            DockerPanelSection.Volumes => Array.AsReadOnly(
                snapshot.Volumes
                    .OrderByDescending(volume => volume.SizeBytes.HasValue)
                    .ThenByDescending(volume => volume.SizeBytes)
                    .ThenBy(volume => volume.Name, DisplayOrder.Instance)
                    .Select(DockerResourceItemViewModel.From)
                    .ToArray()),
            DockerPanelSection.Networks => Array.AsReadOnly(
                snapshot.Networks.Select(DockerResourceItemViewModel.From).ToArray()),
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    private void ResetShellState()
    {
        if (SelectedResource is { IsContainer: true, IsRunning: false })
        {
            ShellStateTitle = DockerText.ShellNotRunningTitle;
            ShellStateMessage = DockerText.ShellNotRunningMessage;
        }
        else
        {
            ShellStateTitle = DockerText.ShellOpeningTitle;
            ShellStateMessage = InlineShellMessage;
        }

        HasShellFailure = false;
        IsResolvingShell = false;
        NotifyShellPresentation();
    }

    /// <summary>
    /// A container that stopped while another resource was selected kept its
    /// file listing, and choosing it after a restart showed that listing, or
    /// the error from reading it stopped, instead of reading it afresh. Each
    /// snapshot and each selection drop the listings of containers that are
    /// not running or no longer exist, except the one on screen: the
    /// selection that follows a snapshot replaces it, then drops it.
    /// </summary>
    private void ForgetFileBrowsersOfIdleContainers()
    {
        var running = (_snapshot?.Containers ?? [])
            .Where(container => container.IsRunning)
            .Select(container => FileBrowserKey(DockerResourceKind.Container, container.Id))
            .ToHashSet(StringComparer.Ordinal);
        var idle = _fileBrowsers
            .Where(entry => entry.Key.StartsWith(FileBrowserKey(DockerResourceKind.Container, string.Empty), StringComparison.Ordinal)
                && !running.Contains(entry.Key)
                && !ReferenceEquals(entry.Value, FileBrowser))
            .ToArray();
        foreach (var (key, browser) in idle)
        {
            _fileBrowsers.Remove(key);
            browser.Dispose();
        }
    }

    private static string FileBrowserKey(DockerResourceKind kind, string id) => $"{kind}:{id}";

    private FileRuntimePanelViewModel GetOrCreateFileBrowser(
        DockerResourceReference resource)
    {
        var key = FileBrowserKey(resource.Kind, resource.Id);
        if (_fileBrowsers.TryGetValue(key, out var browser))
        {
            return browser;
        }

        browser = new FileRuntimePanelViewModel(
            PanelInstanceId.New(),
            DockerText.FilesBrowserTitle(resource.DisplayName),
            new DockerFilePanelClient(_client, _connection, resource),
            deferInitialization: true,
            connection: _connection);
        _fileBrowsers.Add(key, browser);
        return browser;
    }

    private bool IsDetailAvailable(DockerPanelDetail detail) => detail switch
    {
        DockerPanelDetail.Info => HasSelection,
        DockerPanelDetail.Logs => CanShowLogs,
        DockerPanelDetail.Shell => CanShowShell,
        DockerPanelDetail.Files => CanShowFiles,
        DockerPanelDetail.Json => CanShowJson,
        _ => false,
    };

    private void PresentFailure(DockerError error, string title)
    {
        IssueTitle = title;
        IssueMessage = error.Message;
        ShowsDockerInstallHelp = error.Code == DockerErrorCode.RuntimeUnavailable;
        StatusText = error.Retryable ? DockerText.StatusRetryAvailable : CommonText.Unavailable;
    }

    private void PublishSectionState()
    {
        OnPropertyChanged(nameof(IsContainersSection));
        OnPropertyChanged(nameof(IsImagesSection));
        OnPropertyChanged(nameof(IsVolumesSection));
        OnPropertyChanged(nameof(IsNetworksSection));
        OnPropertyChanged(nameof(SectionIndex));
        OnPropertyChanged(nameof(SectionTitle));
        OnPropertyChanged(nameof(ResourceSummary));
        OnPropertyChanged(nameof(ShowVolumeSizeLoading));
        OnPropertyChanged(nameof(ShowResourceProgress));
    }

    private void PublishDetailState()
    {
        OnPropertyChanged(nameof(IsInfoDetail));
        OnPropertyChanged(nameof(IsLogsDetail));
        OnPropertyChanged(nameof(IsShellDetail));
        OnPropertyChanged(nameof(IsFilesDetail));
        OnPropertyChanged(nameof(IsJsonDetail));
        OnPropertyChanged(nameof(DetailIndex));
        OnPropertyChanged(nameof(DetailTitle));
    }

    private void PublishSelectionState()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanOpenShell));
        OnPropertyChanged(nameof(CanBrowseFiles));
        OnPropertyChanged(nameof(CanShowLogs));
        OnPropertyChanged(nameof(CanShowShell));
        OnPropertyChanged(nameof(CanShowFiles));
        OnPropertyChanged(nameof(CanShowJson));
        OnPropertyChanged(nameof(ShellTabToolTip));
        OnPropertyChanged(nameof(FilesTabToolTip));
        OnPropertyChanged(nameof(ShowEmptyState));
        PublishContainerActionState();
        RaiseContainerActionCanExecuteChanged();
    }

    private void PublishContainerActionState()
    {
        OnPropertyChanged(nameof(CanStartSelectedContainer));
        OnPropertyChanged(nameof(CanStopSelectedContainer));
        OnPropertyChanged(nameof(CanRestartSelectedContainer));
        OnPropertyChanged(nameof(CanPauseSelectedContainer));
        OnPropertyChanged(nameof(CanResumeSelectedContainer));
        OnPropertyChanged(nameof(SelectedContainerIsStopped));
        OnPropertyChanged(nameof(SelectedContainerIsActive));
    }

    private void RaiseContainerActionCanExecuteChanged()
    {
        _startCommand.RaiseCanExecuteChanged();
        _stopCommand.RaiseCanExecuteChanged();
        _restartCommand.RaiseCanExecuteChanged();
        _pauseCommand.RaiseCanExecuteChanged();
        _resumeCommand.RaiseCanExecuteChanged();
    }

    private void SetEngineUnavailable(bool unavailable)
    {
        if (_isEngineUnavailable != unavailable)
        {
            _isEngineUnavailable = unavailable;
            PublishEngineStatus();
        }
    }

    private void PublishEngineStatus()
    {
        OnPropertyChanged(nameof(EngineStatusTone));
        OnPropertyChanged(nameof(EngineStatusLabel));
        OnPropertyChanged(nameof(EngineStatusGlyph));
    }

    private void PublishSnapshotState()
    {
        PublishEngineStatus();
        OnPropertyChanged(nameof(HasSnapshot));
        OnPropertyChanged(nameof(ShowLoading));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ContainerCount));
        OnPropertyChanged(nameof(RunningContainerCount));
        OnPropertyChanged(nameof(ImageCount));
        OnPropertyChanged(nameof(VolumeCount));
        OnPropertyChanged(nameof(NetworkCount));
        OnPropertyChanged(nameof(EngineVersion));
        OnPropertyChanged(nameof(EnginePlatform));
    }

    /// <summary>The action as the select key of the Docker action messages.</summary>
    private static string ActionVerb(DockerContainerAction action) => action switch
    {
        DockerContainerAction.Start => "start",
        DockerContainerAction.Stop => "stop",
        DockerContainerAction.Restart => "restart",
        DockerContainerAction.Pause => "pause",
        DockerContainerAction.Resume => "resume",
        _ => "update",
    };

    private static bool CanApplyStackAction(
        DockerResourceItemViewModel container,
        DockerContainerAction action) => action switch
        {
            DockerContainerAction.Start => !container.IsRunning && !container.IsPaused,
            DockerContainerAction.Stop => container.IsRunning || container.IsPaused,
            DockerContainerAction.Restart => container.IsRunning || container.IsPaused,
            DockerContainerAction.Pause => container.IsRunning && !container.IsPaused,
            DockerContainerAction.Resume => container.IsPaused,
            _ => false,
        };
}
