using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public enum SystemMonitorPanelState
{
    Waiting,
    Live,
    Stale,
    Failed,
    Disposed,
}

internal static class SystemMonitorPolling
{
    internal static readonly TimeSpan NormalInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MaximumRemoteBackoff = TimeSpan.FromSeconds(30);

    public static TimeSpan Delay(
        ConnectionKind connectionKind,
        int consecutiveFailures)
    {
        if (connectionKind == ConnectionKind.Local || consecutiveFailures <= 0)
        {
            return NormalInterval;
        }

        var exponent = Math.Min(consecutiveFailures, 4);
        var delay = TimeSpan.FromTicks(NormalInterval.Ticks * (1L << exponent));
        return delay <= MaximumRemoteBackoff ? delay : MaximumRemoteBackoff;
    }
}

public sealed class StatisticsRuntimePanelViewModel : RuntimePanelViewModel
{
    internal const int HistoryCapacity = 60;
    private readonly ISessionHostClient _sessionClient;
    private readonly ConnectionProfile _connection;
    private readonly ClientId _clientId;
    private SessionOwner _owner;
    private readonly IUiThreadDispatcher _dispatcher;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly AsyncActionCommand _refreshCommand;
    private readonly List<double?> _cpuSamples = [];
    private readonly List<double?> _memorySamples = [];
    private readonly List<double?> _networkReceivedSamples = [];
    private readonly List<double?> _networkSentSamples = [];
    private IReadOnlyList<double?> _cpuHistory = [];
    private IReadOnlyList<double?> _memoryHistory = [];
    private IReadOnlyList<double?> _networkReceivedHistory = [];
    private IReadOnlyList<double?> _networkSentHistory = [];
    private SystemStatisticsSnapshot? _snapshot;
    private SystemMonitorPanelState _state = SystemMonitorPanelState.Waiting;
    private string _statusText = MonitorText.WaitingForFirstSample;
    private string? _issueTitle;
    private string? _issueMessage;
    private bool _isRefreshing;
    private bool _hasHostedSession;
    private bool _started;
    private bool _disposed;
    private long _hostRevision;
    private Task? _polling;
    private readonly string? _connectionDisplayName;

    public StatisticsRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        ISessionHostClient sessionClient,
        ClientId clientId,
        SessionOwner owner,
        IUiThreadDispatcher dispatcher,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        string? connectionDisplayName = null)
        : this(
            id,
            title,
            sessionClient,
            clientId,
            owner,
            BuiltInConnections.Local,
            dispatcher,
            delay,
            connectionDisplayName)
    {
    }

    public StatisticsRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        ISessionHostClient sessionClient,
        ClientId clientId,
        SessionOwner owner,
        ConnectionProfile connection,
        IUiThreadDispatcher dispatcher,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        string? connectionDisplayName = null)
        : base(id, PanelKind.Statistics, title, PanelTypes.Statistics)
    {
        _sessionClient = sessionClient ?? throw new ArgumentNullException(nameof(sessionClient));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _clientId = clientId;
        _owner = owner;
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _delay = delay ?? Task.Delay;
        _connectionDisplayName = connectionDisplayName;
        SessionId = SessionId.New();
        _refreshCommand = new AsyncActionCommand(
            RetryAsync,
            () => !_disposed
                && !IsRefreshing
                && (HasHostedSession || State == SystemMonitorPanelState.Failed));
    }

    internal override void UpdateSessionOwner(SessionOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    public SessionId SessionId { get; }

    public ConnectionId ConnectionId => _connection.Id;

    public string ConnectionDisplayName =>
        _connectionDisplayName
        ?? (_connection.Endpoint is ConnectionEndpoint.Local ? CommonText.Local : _connection.Name);

    public Task Initialization { get; private set; } = Task.CompletedTask;

    public ICommand RefreshCommand => _refreshCommand;

    public SystemStatisticsSnapshot? Snapshot
    {
        get => _snapshot;
        private set
        {
            if (SetProperty(ref _snapshot, value))
            {
                if (value is not null)
                {
                    AppendHistory(value);
                }

                OnPropertyChanged(nameof(HasSnapshot));
                OnPropertyChanged(nameof(ShowLoading));
                OnPropertyChanged(nameof(ShowContent));
                OnPropertyChanged(nameof(ShowTerminalError));
                OnPropertyChanged(nameof(ShowUnavailable));
                OnPropertyChanged(nameof(ShowStaleNotice));
                _refreshCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(CpuText));
                OnPropertyChanged(nameof(MemoryText));
                OnPropertyChanged(nameof(NetworkReceivedText));
                OnPropertyChanged(nameof(NetworkSentText));
                OnPropertyChanged(nameof(ProcessCountText));
                OnPropertyChanged(nameof(ProcessDetailText));
                OnPropertyChanged(nameof(UptimeText));
                OnPropertyChanged(nameof(ProcessorCountText));
                OnPropertyChanged(nameof(CapturedAtText));
            }
        }
    }

    public SystemMonitorPanelState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StatusTone));
                OnPropertyChanged(nameof(ShowLoading));
                OnPropertyChanged(nameof(ShowContent));
                OnPropertyChanged(nameof(ShowTerminalError));
                OnPropertyChanged(nameof(ShowUnavailable));
                OnPropertyChanged(nameof(ShowStaleNotice));
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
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
                OnPropertyChanged(nameof(ShowStaleNotice));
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

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (SetProperty(ref _isRefreshing, value))
            {
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasHostedSession
    {
        get => _hasHostedSession;
        private set
        {
            if (SetProperty(ref _hasHostedSession, value))
            {
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSnapshot => Snapshot is not null;

    public bool HasIssue => IssueTitle is not null;

    public bool ShowLoading => !HasSnapshot && State == SystemMonitorPanelState.Waiting;

    public bool ShowContent => HasSnapshot;

    public bool ShowTerminalError => !HasSnapshot && State == SystemMonitorPanelState.Failed;

    /// <summary>
    /// No sample and nothing on the way: the panel stopped before its first
    /// sample. Without this the area would be blank, because neither the wait
    /// nor the failure applies.
    /// </summary>
    public bool ShowUnavailable => !HasSnapshot && !ShowLoading && !ShowTerminalError;

    /// <summary>
    /// The last refresh failed while older charts stay on screen: the reason
    /// is shown in a notice under the header rather than over the charts.
    /// </summary>
    public bool ShowStaleNotice => HasSnapshot && HasIssue;

    public StatusTone StatusTone => State switch
    {
        SystemMonitorPanelState.Live => StatusTone.Success,
        SystemMonitorPanelState.Stale => StatusTone.Warning,
        SystemMonitorPanelState.Failed => StatusTone.Danger,
        _ => StatusTone.Neutral,
    };

    public string CpuText => Snapshot?.ObservedCpuPercent is { } value
        ? PercentText.Format(value, "0.0")
        : CommonText.Unavailable;

    public string MemoryText => MonitorPanelPresentation.FormatBytes(
        Snapshot?.ObservedWorkingSetBytes);

    public string NetworkReceivedText => MonitorPanelPresentation.FormatBytesPerSecond(
        Snapshot?.NetworkReceivedBytesPerSecond);

    public string NetworkSentText => MonitorPanelPresentation.FormatBytesPerSecond(
        Snapshot?.NetworkSentBytesPerSecond);

    public string ProcessCountText => Snapshot is { } snapshot
        ? snapshot.EnumeratedProcessCount.ToString("N0", CultureInfo.CurrentCulture)
        : CommonText.Unavailable;

    public string ProcessDetailText => Snapshot is { } snapshot
        ? snapshot.ObservedProcessCount == snapshot.EnumeratedProcessCount
            ? MonitorText.ResourceDetailsForAll
            : MonitorText.ResourceDetailsForSome(snapshot.ObservedProcessCount, snapshot.EnumeratedProcessCount)
        : MonitorText.ProcessDetailsUnavailable;

    public string UptimeText => Snapshot is { } snapshot
        ? DurationText.Compact(snapshot.HostUptime)
        : CommonText.Unavailable;

    public string ProcessorCountText => Snapshot?.LogicalProcessorCount is { } count
        ? count.ToString(CultureInfo.CurrentCulture)
        : CommonText.Unavailable;

    public string CapturedAtText => Snapshot is { } snapshot
        ? MonitorText.CapturedAt(DateText.FormatTime(snapshot.CapturedAtUtc))
        : MonitorText.NoSampleCaptured;

    /// <summary>
    /// How far apart the history's samples are, so a chart can say how long
    /// ago the one under the pointer was taken.
    /// </summary>
    public TimeSpan SampleInterval => SystemMonitorPolling.NormalInterval;

    public IReadOnlyList<double?> CpuHistory => _cpuHistory;

    public IReadOnlyList<double?> MemoryHistory => _memoryHistory;

    public IReadOnlyList<double?> NetworkReceivedHistory => _networkReceivedHistory;

    public IReadOnlyList<double?> NetworkSentHistory => _networkSentHistory;

    public Task Start()
    {
        if (_disposed || _started)
        {
            return Initialization;
        }

        _started = true;
        Initialization = InitializeAsync();
        return Initialization;
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        RefreshCoreAsync(cancellationToken);

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        State = SystemMonitorPanelState.Disposed;
        StatusText = MonitorText.MonitoringStopped;
        _refreshCommand.RaiseCanExecuteChanged();
        base.Dispose();
    }

    private async Task InitializeAsync()
    {
        HostResult<SessionSnapshot> result;
        try
        {
            result = await _sessionClient.EnsureStatisticsSessionAsync(
                new EnsureStatisticsSessionRequest(SessionId, _owner, Title, _connection),
                OperationContext.ForHuman(
                    _clientId,
                    idempotencyKey: IdempotencyKey.New()),
                _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        catch (Exception)
        {
            await ApplyHostFailureAsync(
                MonitorText.StatisticsUnavailableTitle,
                MonitorText.StatisticsStartFailed(ConnectionDisplayName));
            return;
        }

        if (result is HostResult<SessionSnapshot>.Failure failure)
        {
            // The session host's message is written for its log ("Expected revision 3,
            // but the current revision is 4."), so the panel says what to check instead.
            SecretSafeDiagnosticProjection.WriteTrace(
                $"monitor.host.{failure.Error.Code.ToString().ToLowerInvariant()}", SecretSafeDiagnosticKind.Unexpected);
            await ApplyHostFailureAsync(
                MonitorText.StatisticsUnavailableTitle,
                MonitorText.StatisticsStartFailed(ConnectionDisplayName));
            return;
        }

        var success = (HostResult<SessionSnapshot>.Success)result;
        _hostRevision = success.ResultingRevision;
        await _dispatcher.InvokeAsync(
            () => HasHostedSession = true,
            _lifetime.Token);
        await RefreshCoreAsync(_lifetime.Token);
        if (!_lifetime.IsCancellationRequested)
        {
            _polling = PollAsync(_lifetime.Token);
        }
    }

    private async Task RetryAsync()
    {
        if (HasHostedSession)
        {
            await RefreshCoreAsync(CancellationToken.None);
            return;
        }

        await _dispatcher.InvokeAsync(
            () =>
            {
                IssueTitle = null;
                IssueMessage = null;
                State = SystemMonitorPanelState.Waiting;
                StatusText = MonitorText.StartingStatistics(ConnectionDisplayName);
            },
            CancellationToken.None);
        Initialization = InitializeAsync();
        await Initialization;
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        var consecutiveFailures = State == SystemMonitorPanelState.Live ? 0 : 1;
        try
        {
            while (true)
            {
                await _delay(
                    SystemMonitorPolling.Delay(
                        _connection.ConnectionKind,
                        consecutiveFailures),
                    cancellationToken);
                await RefreshCoreAsync(cancellationToken);
                consecutiveFailures = State == SystemMonitorPanelState.Live
                    ? 0
                    : Math.Min(consecutiveFailures + 1, 5);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        if (!HasHostedSession || _disposed)
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);
        try
        {
            await _refreshGate.WaitAsync(linked.Token);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await _dispatcher.InvokeAsync(() => IsRefreshing = true, linked.Token);
            HostResult<MonitorPanelResult<SystemStatisticsSnapshot>> result;
            try
            {
                result = await _sessionClient.ReadStatisticsAsync(
                    SessionId,
                    OperationContext.ForHuman(_clientId, _hostRevision),
                    linked.Token);
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                await ApplyCaptureFailureAsync(
                    MonitorText.StatisticsRefreshFailed,
                    MonitorText.StatisticsReadFailed(ConnectionDisplayName),
                    linked.Token);
                return;
            }

            if (result is HostResult<MonitorPanelResult<SystemStatisticsSnapshot>>.Failure failure)
            {
                if (failure.Error.Code == HostErrorCode.RevisionConflict)
                {
                    // Ownership transfer advances the host revision. Refreshes
                    // are read-only, so the next poll can safely use that fence.
                    _hostRevision = failure.CurrentRevision;
                }
                // The session host's message is written for its log ("Expected revision 3,
                // but the current revision is 4."), so the panel says what to check instead.
                SecretSafeDiagnosticProjection.WriteTrace(
                    $"monitor.host.{failure.Error.Code.ToString().ToLowerInvariant()}", SecretSafeDiagnosticKind.Unexpected);
                await ApplyCaptureFailureAsync(
                    MonitorText.StatisticsRefreshFailed,
                    MonitorText.StatisticsReadFailed(ConnectionDisplayName),
                    linked.Token);
                return;
            }

            var monitorResult =
                ((HostResult<MonitorPanelResult<SystemStatisticsSnapshot>>.Success)result).Value;
            if (!monitorResult.IsSuccess)
            {
                if (monitorResult.Error!.Code != MonitorPanelErrorCode.Cancelled)
                {
                    await ApplyCaptureFailureAsync(
                        MonitorText.StatisticsRefreshFailed,
                        monitorResult.Error.Message,
                        linked.Token);
                }

                return;
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    Snapshot = monitorResult.Value;
                    IssueTitle = null;
                    IssueMessage = null;
                    State = SystemMonitorPanelState.Live;
                    StatusText = MonitorText.LiveStatus(ConnectionDisplayName);
                },
                linked.Token);
        }
        finally
        {
            _refreshGate.Release();
            if (!_disposed)
            {
                try
                {
                    await _dispatcher.InvokeAsync(
                        () => IsRefreshing = false,
                        _lifetime.Token);
                }
                catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
                {
                }
            }
        }
    }

    private Task ApplyHostFailureAsync(string title, string message) =>
        ApplyFailureAsync(title, message, CancellationToken.None);

    private Task ApplyCaptureFailureAsync(
        string title,
        string message,
        CancellationToken cancellationToken) =>
        ApplyFailureAsync(title, message, cancellationToken);

    private Task ApplyFailureAsync(
        string title,
        string message,
        CancellationToken cancellationToken) =>
        _dispatcher.InvokeAsync(
            () =>
            {
                if (_disposed)
                {
                    return;
                }

                IssueTitle = title;
                IssueMessage = message;
                State = HasSnapshot
                    ? SystemMonitorPanelState.Stale
                    : SystemMonitorPanelState.Failed;
                StatusText = HasSnapshot ? MonitorText.StaleStatus : CommonText.Unavailable;
            },
            cancellationToken);

    private void AppendHistory(SystemStatisticsSnapshot snapshot)
    {
        AppendBounded(_cpuSamples, snapshot.ObservedCpuPercent);
        AppendBounded(_memorySamples, snapshot.ObservedWorkingSetBytes);
        AppendBounded(_networkReceivedSamples, snapshot.NetworkReceivedBytesPerSecond);
        AppendBounded(_networkSentSamples, snapshot.NetworkSentBytesPerSecond);
        _cpuHistory = [.. _cpuSamples];
        _memoryHistory = [.. _memorySamples];
        _networkReceivedHistory = [.. _networkReceivedSamples];
        _networkSentHistory = [.. _networkSentSamples];
        OnPropertyChanged(nameof(CpuHistory));
        OnPropertyChanged(nameof(MemoryHistory));
        OnPropertyChanged(nameof(NetworkReceivedHistory));
        OnPropertyChanged(nameof(NetworkSentHistory));
    }

    private static void AppendBounded(List<double?> samples, double? value)
    {
        if (samples.Count == HistoryCapacity)
        {
            samples.RemoveAt(0);
        }

        samples.Add(value);
    }
}

public sealed class ProcessMonitorEntryViewModel : ObservableObject
{
    private ProcessMonitorEntry _entry;

    public ProcessMonitorEntryViewModel(ProcessMonitorEntry entry)
    {
        _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    public ProcessMonitorEntry Entry => _entry;

    public int ProcessId => Entry.ProcessId;

    public string Name => Entry.Name;

    public string Cpu => Entry.CpuPercent is { } value
        ? PercentText.Format(value, "0.0")
        : "—";

    public string Memory => MonitorPanelPresentation.FormatBytes(Entry.WorkingSetBytes);

    public string Started => DateText.Format(Entry.StartedAtUtc, CommonText.Unknown);

    public string AccessibleSummary =>
        MonitorText.ProcessAccessibleSummary(
            ProcessId.ToString(CultureInfo.InvariantCulture),
            Name,
            MonitorPanelPresentation.AccessiblePercent(Entry.CpuPercent),
            Memory,
            Started);

    /// <summary>Type-to-select and plain copies read a process as its name.</summary>
    public override string ToString() => Name;

    internal void Update(ProcessMonitorEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_entry == entry)
        {
            return;
        }

        _entry = entry;
        // Avalonia treats an empty property name as "all properties changed".
        // One row notification lets its compiled bindings refresh together;
        // emitting one event per displayed field multiplies the UI-thread work.
        OnPropertyChanged(string.Empty);
    }
}

public sealed class ProcessMonitorRuntimePanelViewModel : RuntimePanelViewModel
{
    private readonly ISessionHostClient _sessionClient;
    private readonly ConnectionProfile _connection;
    private readonly ClientId _clientId;
    private SessionOwner _owner;
    private readonly IUiThreadDispatcher _dispatcher;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private readonly AsyncActionCommand _refreshCommand;
    private IReadOnlyList<ProcessMonitorEntry> _latestEntries = [];
    private ProcessMonitorSnapshot? _snapshot;
    private ProcessMonitorEntryViewModel? _selectedProcess;

    /// <summary>
    /// The processes the table has selected, by identity rather than by row:
    /// rows are reused slots that show a different process after a re-sort,
    /// so a selection held by row would wander to whatever took its place.
    /// </summary>
    private readonly Dictionary<int, ProcessMonitorEntry> _selectedIdentities = [];
    private int _queryRevision;
    private CancellationTokenSource? _activeRead;
    private string? _sampleSearch;
    private bool _isApplyingRows;
    private ProcessMonitorSort _sort = ProcessMonitorSort.CpuDescending;
    private SystemMonitorPanelState _state = SystemMonitorPanelState.Waiting;
    private string _filter = string.Empty;
    private string _statusText = MonitorText.WaitingForFirstSample;
    private string? _issueTitle;
    private string? _issueMessage;
    private bool _isRefreshing;
    private bool _hasHostedSession;
    private bool _started;
    private bool _disposed;
    private long _hostRevision;
    private Task? _polling;
    private readonly string? _connectionDisplayName;

    public ProcessMonitorRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        ISessionHostClient sessionClient,
        ClientId clientId,
        SessionOwner owner,
        IUiThreadDispatcher dispatcher,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        string? connectionDisplayName = null)
        : this(
            id,
            title,
            sessionClient,
            clientId,
            owner,
            BuiltInConnections.Local,
            dispatcher,
            delay,
            connectionDisplayName)
    {
    }

    public ProcessMonitorRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        ISessionHostClient sessionClient,
        ClientId clientId,
        SessionOwner owner,
        ConnectionProfile connection,
        IUiThreadDispatcher dispatcher,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        string? connectionDisplayName = null)
        : base(id, PanelKind.ProcessMonitor, title, PanelTypes.Processes)
    {
        _sessionClient = sessionClient ?? throw new ArgumentNullException(nameof(sessionClient));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _clientId = clientId;
        _owner = owner;
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _delay = delay ?? Task.Delay;
        _connectionDisplayName = connectionDisplayName;
        SessionId = SessionId.New();
        _refreshCommand = new AsyncActionCommand(
            RetryAsync,
            () => !_disposed
                && !IsRefreshing
                && (HasHostedSession || State == SystemMonitorPanelState.Failed));
    }

    public ObservableCollection<ProcessMonitorEntryViewModel> Processes { get; } = [];

    internal override void UpdateSessionOwner(SessionOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    public SessionId SessionId { get; }

    public ConnectionId ConnectionId => _connection.Id;

    public string ConnectionDisplayName =>
        _connectionDisplayName
        ?? (_connection.Endpoint is ConnectionEndpoint.Local ? CommonText.Local : _connection.Name);

    public Task Initialization { get; private set; } = Task.CompletedTask;

    public ICommand RefreshCommand => _refreshCommand;

    public ProcessMonitorSnapshot? Snapshot
    {
        get => _snapshot;
        private set
        {
            if (SetProperty(ref _snapshot, value))
            {
                OnPropertyChanged(nameof(HasSnapshot));
                OnPropertyChanged(nameof(ShowLoading));
                OnPropertyChanged(nameof(ShowContent));
                OnPropertyChanged(nameof(ShowTerminalError));
                OnPropertyChanged(nameof(ShowInlineIssue));
                OnPropertyChanged(nameof(ShowNoProcesses));
                OnPropertyChanged(nameof(ShowUnavailable));
                OnPropertyChanged(nameof(CapturedAtText));
            }
        }
    }

    public ProcessMonitorEntryViewModel? SelectedProcess
    {
        get => _selectedProcess;
        set => SetProperty(ref _selectedProcess, value);
    }

    /// <summary>
    /// The rows that show the selected processes, in table order. Raised
    /// after every refresh so the table can select the same processes again
    /// wherever the new order put them.
    /// </summary>
    public IReadOnlyList<ProcessMonitorEntryViewModel> SelectedProcesses =>
        _selectedIdentities.Count == 0
            ? []
            : [.. Processes.Where(process =>
                _selectedIdentities.TryGetValue(process.ProcessId, out var selected)
                && SameProcess(selected, process.Entry))];

    /// <summary>
    /// Records what the table has selected. Ignored while the panel itself is
    /// rewriting rows, when the table's selection is briefly stale.
    /// </summary>
    public void SetSelectedProcesses(IEnumerable<ProcessMonitorEntryViewModel> processes)
    {
        ArgumentNullException.ThrowIfNull(processes);
        if (_isApplyingRows)
        {
            return;
        }

        _selectedIdentities.Clear();
        foreach (var process in processes)
        {
            _selectedIdentities[process.ProcessId] = process.Entry;
        }
    }

    // ps reports elapsed time in whole seconds. Allow rounding jitter, but do
    // not follow a recycled PID or a counter which restarted.
    private static bool SameProcess(ProcessMonitorEntry previous, ProcessMonitorEntry current) =>
        previous.ProcessId == current.ProcessId
        && string.Equals(previous.Name, current.Name, StringComparison.Ordinal)
        && !(current.TotalProcessorTime < previous.TotalProcessorTime)
        && (previous.StartedAtUtc == current.StartedAtUtc
            || previous.StartedAtUtc is { } before && current.StartedAtUtc is { } after
                && (after - before).Duration() < TimeSpan.FromSeconds(1));

    public ProcessMonitorSort Sort
    {
        get => _sort;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, null);
            }

            if (!SetProperty(ref _sort, value))
            {
                return;
            }

            InvalidateQuery();
            NotifySortChanged();
            if (_started)
            {
                _ = RefreshAsync();
            }
        }
    }

    public bool IsSortingByCpu =>
        Sort is ProcessMonitorSort.CpuDescending or ProcessMonitorSort.CpuAscending;

    public bool IsSortingByMemory =>
        Sort is ProcessMonitorSort.MemoryDescending or ProcessMonitorSort.MemoryAscending;

    public bool IsSortingByName =>
        Sort is ProcessMonitorSort.NameAscending or ProcessMonitorSort.NameDescending;

    public bool IsSortingByProcessId =>
        Sort is ProcessMonitorSort.ProcessIdAscending or ProcessMonitorSort.ProcessIdDescending;

    public bool IsSortDescending =>
        Sort is ProcessMonitorSort.CpuDescending
            or ProcessMonitorSort.MemoryDescending
            or ProcessMonitorSort.NameDescending
            or ProcessMonitorSort.ProcessIdDescending;

    public void ChangeSort(ProcessMonitorSort sort)
    {
        if (!Enum.IsDefined(sort))
        {
            throw new ArgumentOutOfRangeException(nameof(sort), sort, null);
        }

        Sort = Sort == sort ? ReverseSort(sort) : sort;
    }

    public string Filter
    {
        get => _filter;
        set
        {
            if (SetProperty(ref _filter, value ?? string.Empty))
            {
                ApplyFilter();
                if (_started && HasHostedSession && !_disposed)
                {
                    InvalidateQuery();
                    _ = SearchAfterTypingAsync(_queryRevision);
                }
            }
        }
    }

    private void InvalidateQuery()
    {
        _queryRevision++;
        _activeRead?.Cancel();
    }

    private async Task SearchAfterTypingAsync(int revision)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(180), _lifetime.Token);
            if (revision == _queryRevision && !_disposed)
            {
                await RefreshCoreAsync(_lifetime.Token);
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
    }

    public SystemMonitorPanelState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StatusTone));
                OnPropertyChanged(nameof(ShowLoading));
                OnPropertyChanged(nameof(ShowContent));
                OnPropertyChanged(nameof(ShowTerminalError));
                OnPropertyChanged(nameof(ShowInlineIssue));
                OnPropertyChanged(nameof(ShowUnavailable));
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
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
                OnPropertyChanged(nameof(ShowInlineIssue));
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

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (SetProperty(ref _isRefreshing, value))
            {
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasHostedSession
    {
        get => _hasHostedSession;
        private set
        {
            if (SetProperty(ref _hasHostedSession, value))
            {
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSnapshot => Snapshot is not null;

    public bool HasIssue => IssueTitle is not null;

    public bool ShowLoading => !HasSnapshot && State == SystemMonitorPanelState.Waiting;

    public bool ShowContent => HasSnapshot;

    public bool ShowTerminalError => !HasSnapshot && State == SystemMonitorPanelState.Failed;

    public bool ShowInlineIssue => HasSnapshot && HasIssue;

    /// <summary>No sample and nothing on the way: the panel stopped before its first sample.</summary>
    public bool ShowUnavailable => !HasSnapshot && !ShowLoading && !ShowTerminalError;

    /// <summary>
    /// A sample arrived but no row is left to show — the filter excludes
    /// every process, or the host listed none. The table keeps its headers and
    /// says so under them instead of standing empty.
    /// </summary>
    public bool ShowNoProcesses => HasSnapshot && Processes.Count == 0;

    public string NoProcessesHeading => Snapshot is { SourceWasTruncated: true }
        ? KubernetesText.ResultsLimited
        : string.IsNullOrWhiteSpace(Filter) ? MonitorText.NoProcesses : MonitorText.NoProcessesMatch;

    public string NoProcessesBody => string.IsNullOrWhiteSpace(Filter)
        ? MonitorText.NoReadableProcesses
        : MonitorText.NoProcessesMatchBody;

    public StatusTone StatusTone => State switch
    {
        SystemMonitorPanelState.Live => StatusTone.Success,
        SystemMonitorPanelState.Stale => StatusTone.Warning,
        SystemMonitorPanelState.Failed => StatusTone.Danger,
        _ => StatusTone.Neutral,
    };

    public string CapturedAtText => Snapshot is { } snapshot
        ? MonitorText.CapturedAt(DateText.FormatTime(snapshot.CapturedAtUtc))
        : MonitorText.NoSampleCaptured;

    public string ShowingText
    {
        get
        {
            if (Snapshot is not { } snapshot)
            {
                return string.Empty;
            }

            // A bounded capture can miss matches even if the requested page fits.
            if (snapshot.SourceWasTruncated)
            {
                return KubernetesText.ResultsLimited;
            }

            return snapshot.IsTruncated && snapshot.MatchingProcessCount is { } count
                && count > Processes.Count && string.Equals(_sampleSearch, SearchText, StringComparison.Ordinal)
                    ? FilesText.ShownOfTotal(Processes.Count, MonitorText.ProcessCount(count))
                    : MonitorText.ProcessCount(Processes.Count);
        }
    }

    private string? SearchText => string.IsNullOrWhiteSpace(Filter) ? null : Filter.Trim();

    public Task Start()
    {
        if (_disposed || _started)
        {
            return Initialization;
        }

        _started = true;
        Initialization = InitializeAsync();
        return Initialization;
    }

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        RefreshCoreAsync(cancellationToken);

    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        State = SystemMonitorPanelState.Disposed;
        StatusText = MonitorText.MonitoringStopped;
        _refreshCommand.RaiseCanExecuteChanged();
        base.Dispose();
    }

    private async Task InitializeAsync()
    {
        HostResult<SessionSnapshot> result;
        try
        {
            result = await _sessionClient.EnsureProcessMonitorSessionAsync(
                new EnsureProcessMonitorSessionRequest(SessionId, _owner, Title, _connection),
                OperationContext.ForHuman(
                    _clientId,
                    idempotencyKey: IdempotencyKey.New()),
                _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }
        catch (Exception)
        {
            await ApplyFailureAsync(
                MonitorText.ProcessesUnavailableTitle,
                MonitorText.ProcessesStartFailed(ConnectionDisplayName),
                CancellationToken.None);
            return;
        }

        if (result is HostResult<SessionSnapshot>.Failure failure)
        {
            // The session host's message is written for its log ("Expected revision 3,
            // but the current revision is 4."), so the panel says what to check instead.
            SecretSafeDiagnosticProjection.WriteTrace(
                $"monitor.host.{failure.Error.Code.ToString().ToLowerInvariant()}", SecretSafeDiagnosticKind.Unexpected);
            await ApplyFailureAsync(
                MonitorText.ProcessesUnavailableTitle,
                MonitorText.ProcessesStartFailed(ConnectionDisplayName),
                CancellationToken.None);
            return;
        }

        var success = (HostResult<SessionSnapshot>.Success)result;
        _hostRevision = success.ResultingRevision;
        await _dispatcher.InvokeAsync(
            () => HasHostedSession = true,
            _lifetime.Token);
        await RefreshCoreAsync(_lifetime.Token);
        if (!_lifetime.IsCancellationRequested)
        {
            _polling = PollAsync(_lifetime.Token);
        }
    }

    private async Task RetryAsync()
    {
        if (HasHostedSession)
        {
            await RefreshCoreAsync(CancellationToken.None);
            return;
        }

        await _dispatcher.InvokeAsync(
            () =>
            {
                IssueTitle = null;
                IssueMessage = null;
                State = SystemMonitorPanelState.Waiting;
                StatusText = MonitorText.StartingProcesses(ConnectionDisplayName);
            },
            CancellationToken.None);
        Initialization = InitializeAsync();
        await Initialization;
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        var consecutiveFailures = State == SystemMonitorPanelState.Live ? 0 : 1;
        try
        {
            while (true)
            {
                await _delay(
                    SystemMonitorPolling.Delay(
                        _connection.ConnectionKind,
                        consecutiveFailures),
                    cancellationToken);
                await RefreshCoreAsync(cancellationToken);
                consecutiveFailures = State == SystemMonitorPanelState.Live
                    ? 0
                    : Math.Min(consecutiveFailures + 1, 5);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        if (!HasHostedSession || _disposed)
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);
        try
        {
            await _refreshGate.WaitAsync(linked.Token);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await _dispatcher.InvokeAsync(() => IsRefreshing = true, linked.Token);
            _activeRead = linked;
            var revision = _queryRevision;
            var search = SearchText;
            HostResult<MonitorPanelResult<ProcessMonitorSnapshot>> result;
            try
            {
                result = await _sessionClient.ListProcessesAsync(
                    new ProcessMonitorHostRequest(
                        SessionId,
                        new ProcessMonitorQuery(
                            ProcessMonitorQuery.DefaultMaximumResults,
                            Sort,
                            SearchText: search)),
                    OperationContext.ForHuman(_clientId, _hostRevision),
                    linked.Token);
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                await ApplyFailureAsync(
                    MonitorText.ProcessRefreshFailed,
                    MonitorText.ProcessesLoadFailed(ConnectionDisplayName),
                    linked.Token);
                return;
            }

            if (revision != _queryRevision || linked.IsCancellationRequested)
            {
                return;
            }

            if (result is HostResult<MonitorPanelResult<ProcessMonitorSnapshot>>.Failure failure)
            {
                if (failure.Error.Code == HostErrorCode.RevisionConflict)
                {
                    // Ownership transfer advances the host revision. Refreshes
                    // are read-only, so the next poll can safely use that fence.
                    _hostRevision = failure.CurrentRevision;
                }
                // The session host's message is written for its log ("Expected revision 3,
                // but the current revision is 4."), so the panel says what to check instead.
                SecretSafeDiagnosticProjection.WriteTrace(
                    $"monitor.host.{failure.Error.Code.ToString().ToLowerInvariant()}", SecretSafeDiagnosticKind.Unexpected);
                await ApplyFailureAsync(
                    MonitorText.ProcessRefreshFailed,
                    MonitorText.ProcessesLoadFailed(ConnectionDisplayName),
                    linked.Token);
                return;
            }

            var monitorResult =
                ((HostResult<MonitorPanelResult<ProcessMonitorSnapshot>>.Success)result).Value;
            if (!monitorResult.IsSuccess)
            {
                if (monitorResult.Error!.Code != MonitorPanelErrorCode.Cancelled)
                {
                    await ApplyFailureAsync(
                        MonitorText.ProcessRefreshFailed,
                        monitorResult.Error.Message,
                        linked.Token);
                }

                return;
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    if (revision != _queryRevision || _disposed)
                    {
                        return;
                    }

                    _sampleSearch = search;
                    Snapshot = monitorResult.Value;
                    _latestEntries = Snapshot!.Processes;
                    ApplyFilter();
                    IssueTitle = null;
                    IssueMessage = null;
                    State = SystemMonitorPanelState.Live;
                    StatusText = MonitorText.LiveStatus(ConnectionDisplayName);
                },
                linked.Token);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
        }
        finally
        {
            _activeRead = null;
            _refreshGate.Release();
            if (!_disposed)
            {
                try
                {
                    await _dispatcher.InvokeAsync(
                        () => IsRefreshing = false,
                        _lifetime.Token);
                }
                catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
                {
                }
            }
        }
    }

    private Task ApplyFailureAsync(
        string title,
        string message,
        CancellationToken cancellationToken) =>
        _dispatcher.InvokeAsync(
            () =>
            {
                if (_disposed)
                {
                    return;
                }

                IssueTitle = title;
                IssueMessage = message;
                State = HasSnapshot
                    ? SystemMonitorPanelState.Stale
                    : SystemMonitorPanelState.Failed;
                StatusText = HasSnapshot ? MonitorText.StaleStatus : CommonText.Unavailable;
            },
            cancellationToken);

    private void ApplyFilter()
    {
        var selected = SelectedProcess?.Entry;
        var visibleEntries = ProcessMonitorQuery.Search(_latestEntries, Filter).ToArray();

        // Rows are stable presentation slots. Rebuilding the collection every two
        // seconds makes Avalonia discard and recreate as many as 250 containers,
        // briefly starving other composited surfaces in the same window.
        _isApplyingRows = true;
        try
        {
            var retainedCount = Math.Min(Processes.Count, visibleEntries.Length);
            for (var index = 0; index < retainedCount; index++)
            {
                Processes[index].Update(visibleEntries[index]);
            }

            while (Processes.Count > visibleEntries.Length)
            {
                Processes.RemoveAt(Processes.Count - 1);
            }

            for (var index = retainedCount; index < visibleEntries.Length; index++)
            {
                Processes.Add(new ProcessMonitorEntryViewModel(visibleEntries[index]));
            }

            SelectedProcess = selected is null
                ? null
                : Processes.FirstOrDefault(process => SameProcess(selected, process.Entry));
            if (_selectedIdentities.Count > 0)
            {
                var retained = SelectedProcesses;
                _selectedIdentities.Clear();
                foreach (var process in retained)
                {
                    _selectedIdentities[process.ProcessId] = process.Entry;
                }
            }
        }
        finally
        {
            _isApplyingRows = false;
        }

        OnPropertyChanged(nameof(SelectedProcesses));
        OnPropertyChanged(nameof(ShowingText));
        OnPropertyChanged(nameof(ShowNoProcesses));
        OnPropertyChanged(nameof(NoProcessesHeading));
        OnPropertyChanged(nameof(NoProcessesBody));
    }

    private void NotifySortChanged()
    {
        OnPropertyChanged(nameof(IsSortingByCpu));
        OnPropertyChanged(nameof(IsSortingByMemory));
        OnPropertyChanged(nameof(IsSortingByName));
        OnPropertyChanged(nameof(IsSortingByProcessId));
        OnPropertyChanged(nameof(IsSortDescending));
    }

    private static ProcessMonitorSort ReverseSort(ProcessMonitorSort sort) =>
        sort switch
        {
            ProcessMonitorSort.CpuDescending => ProcessMonitorSort.CpuAscending,
            ProcessMonitorSort.CpuAscending => ProcessMonitorSort.CpuDescending,
            ProcessMonitorSort.MemoryDescending => ProcessMonitorSort.MemoryAscending,
            ProcessMonitorSort.MemoryAscending => ProcessMonitorSort.MemoryDescending,
            ProcessMonitorSort.NameAscending => ProcessMonitorSort.NameDescending,
            ProcessMonitorSort.NameDescending => ProcessMonitorSort.NameAscending,
            ProcessMonitorSort.ProcessIdAscending => ProcessMonitorSort.ProcessIdDescending,
            ProcessMonitorSort.ProcessIdDescending => ProcessMonitorSort.ProcessIdAscending,
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };
}

internal static class MonitorPanelPresentation
{
    // Sizes and rates are written by the application's one size formatter, so
    // a process's memory reads in the same units as a file in the Files panel.
    public static string FormatBytes(long? bytes) =>
        bytes is { } value ? ByteSize.Format(Math.Max(0, value)) : CommonText.Unavailable;

    public static string FormatBytesPerSecond(double? bytesPerSecond)
    {
        if (bytesPerSecond is not { } rate || !double.IsFinite(rate))
        {
            return CommonText.Unavailable;
        }

        var bytes = (long)Math.Min(Math.Round(Math.Max(0, rate)), long.MaxValue);
        return ByteSize.PerSecond(bytes);
    }

    public static string AccessiblePercent(double? value) => value is { } percent
        ? PercentText.Spoken(percent, "0.0")
        : MonitorText.SpokenUnavailable;
}
