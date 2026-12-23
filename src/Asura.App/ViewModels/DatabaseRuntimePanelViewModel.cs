using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Asura.App.Controls;
using Asura.Application;
using Asura.Application.Previews;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// A generic multi-driver database viewer: pick a driver, connect with an
/// ADO.NET connection string, browse tables, and run bounded queries. All
/// engine specifics stay behind <see cref="IDatabasePanelClient"/>; the panel
/// holds no open connection between operations.
/// </summary>
public sealed class DatabaseRuntimePanelViewModel : RuntimePanelViewModel, ISqlQueryEditorHost
{
    private enum DatabaseResultSource
    {
        None,
        StructuredTable,
        RawQuery,
    }

    /// <summary>Result sets are display pages, not exports; the cap keeps the grid honest.</summary>
    public const int MaxRows = 500;

    /// <summary>Largest page the database browser will materialize into the grid.</summary>
    public const int MaximumPageRows = 5000;

    /// <summary>Maximum UTF-8 payload returned by a clipboard-oriented string builder.</summary>
    public const int MaximumClipboardUtf8Bytes = DatabaseGridExport.MaximumClipboardUtf8Bytes;

    private const int PreviewRows = 200;
    private const int MaximumFilterListValues = 500;
    private const int MaximumFilterListCharacters = 64 * 1024;

    private readonly IDatabasePanelClient _client;
    private DatabaseValueContentStore? _resultContent;
    private IDisposable? _resultContentLease;
    private CancellationTokenSource? _clipboardBuildCancellation;
    private long _clipboardRevision;
    private readonly ISqlLanguageService? _sqlLanguageService;
    private readonly Func<DatabaseConnectionProfile, CancellationToken, Task<string?>>? _passwordResolver;
    private readonly Func<DatabaseConnectionProfileId, string, CancellationToken,
        Task<DatabaseConnectionProfile?>>? _passwordPersister;
    private readonly string? _forcedReadOnlyReason;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly string _hostBindingId = SessionId.New().Value;
    private HostedPanelSessionLink? _hostedSession;
    private ISessionHostClient? _hostSessionClient;
    private Task _hostInitialization = Task.CompletedTask;
    private long _hostBindingRevision;
    private bool _disposed;
    private bool _testingCredential;
    private ConnectionProfile? _tunnelConnection;
    private IReadOnlyList<string> _databases = [];
    private string? _selectedDatabase;
    private bool _suppressDatabaseSwitch;
    private DatabaseSessionInfo _sessionInfo = new();
    private bool _isPersistedConnection = true;
    private DatabaseConnectionProfile? _savedConnection;
    private string? _sessionPassword;
    private readonly DatabaseRecoveryPayload _initialRecoveryInput;
    private DatabaseRecoveryPayload? _acceptedInitialRecoveryBinding;
    private DatabaseRecoveryPayload? _latestResolvedRecoveryBinding;
    private readonly DatabaseRecoveryState? _recovery;
    private ConnectionProfile? _savedTunnel;
    private readonly bool _deferStoredCredentialAccess;
    private bool _initializationStarted;
    private bool _importedConnectionRequired;
    private DatabaseDriverOptionViewModel _selectedDriver;
    private string _connectionString = string.Empty;
    private string _queryText = string.Empty;
    private bool _isBusy;
    private bool _isConnected;
    private bool _connectionFailed;
    private string? _errorMessage;
    private string? _interchangeNotice;
    private string _resultSummary = string.Empty;
    private IReadOnlyList<DatabaseTableItemViewModel> _allTables = [];
    private string _tableFilter = string.Empty;
    private IReadOnlyList<DatabaseResultColumnViewModel> _resultColumns = [];
    private IReadOnlyList<DatabaseResultRowViewModel> _resultRows = [];
    private DatabaseResultRowViewModel? _selectedRow;
    private IReadOnlyList<DatabaseResultRowViewModel> _selectedRows = [];
    private IReadOnlyList<DatabaseRowFieldViewModel> _selectedRowFields = [];
    private DatabaseTableItemViewModel? _selectedObject;
    private DatabaseObjectDetails? _selectedObjectDetails;
    private DatabaseObjectDetails? _queryProvenanceCandidate;
    private DatabaseWorkspaceMode _selectedMode;
    private IReadOnlyList<DatabaseStructureColumnViewModel> _structureColumns = [];
    private IReadOnlyList<DatabaseIndexViewModel> _indexes = [];
    private IReadOnlyList<DatabaseFilterColumnViewModel> _filterColumns = [];
    private bool _isDatabaseOverview;
    private DatabaseObjectId? _pendingInitialObject;
    private DatabaseOverviewMode _databaseOverviewMode;
    private string _mermaidDiagramSource = string.Empty;
    private string _mermaidDiagramText = string.Empty;
    private DatabaseTableQuery _tableQuery = DatabaseTableQuery.FirstPage(PreviewRows);
    private DatabaseResultSource _resultSource;
    private string? _rawQuerySql;
    private IReadOnlyList<DatabaseColumnDescriptor> _rawQueryColumns = [];
    private bool _rawQueryCanBrowse;
    private bool _unknownQueryTotal;
    private int _shownQueryRows;
    private CancellationTokenSource? _statementCancellation;
    private bool _hasNextPage;
    private long _totalRows;
    private string _pageLimitText = PreviewRows.ToString(CultureInfo.InvariantCulture);
    private readonly List<DatabaseResultRowViewModel> _deletedRows = [];
    private CancellationTokenSource? _tableLoadCancellation;
    private long _tableLoadGeneration;
    private CancellationTokenSource? _sqlLanguageLoadCancellation;
    private ISqlLanguageSession? _sqlLanguageSession;
    private long _sqlLanguageLoadGeneration;
    private string _sqlLanguageStatus = DatabaseText.SqlLanguageNotInVersion;

    private static readonly IReadOnlyList<DatabaseFilterOperatorViewModel> AllFilterOperators =
    [
        new(DatabaseFilterOperator.Equal, DatabaseText.FilterOperatorEqual),
        new(DatabaseFilterOperator.NotEqual, DatabaseText.FilterOperatorNotEqual),
        new(DatabaseFilterOperator.LessThan, DatabaseText.FilterOperatorLessThan),
        new(DatabaseFilterOperator.GreaterThan, DatabaseText.FilterOperatorGreaterThan),
        new(DatabaseFilterOperator.LessThanOrEqual, DatabaseText.FilterOperatorAtMost),
        new(DatabaseFilterOperator.GreaterThanOrEqual, DatabaseText.FilterOperatorAtLeast),
        new(DatabaseFilterOperator.Contains, DatabaseText.FilterOperatorContains),
        new(DatabaseFilterOperator.NotContains, DatabaseText.FilterOperatorNotContains),
        new(DatabaseFilterOperator.StartsWith, DatabaseText.FilterOperatorStartsWith),
        new(DatabaseFilterOperator.EndsWith, DatabaseText.FilterOperatorEndsWith),
        new(DatabaseFilterOperator.In, DatabaseText.FilterOperatorIn),
        new(DatabaseFilterOperator.NotIn, DatabaseText.FilterOperatorNotIn),
        new(DatabaseFilterOperator.IsNull, DatabaseText.FilterOperatorIsNull),
        new(DatabaseFilterOperator.IsNotNull, DatabaseText.FilterOperatorIsNotNull),
    ];

    public DatabaseRuntimePanelViewModel(
        PanelInstanceId id,
        string title,
        IDatabasePanelClient client,
        string? driverId = null,
        string? connectionString = null,
        ConnectionProfile? tunnelConnection = null,
        DatabaseConnectionProfile? savedConnection = null,
        Func<DatabaseConnectionProfile, CancellationToken, Task<string?>>? passwordResolver = null,
        string? forcedReadOnlyReason = null,
        DatabaseObjectId? initialObject = null,
        ISqlLanguageService? sqlLanguageService = null,
        Func<DatabaseConnectionProfileId, string, CancellationToken,
            Task<DatabaseConnectionProfile?>>? passwordPersister = null,
        string? passwordStoreLabel = null,
        bool deferStoredCredentialAccess = false,
        string? sessionPassword = null,
        DatabaseRecoveryState? recovery = null,
        bool persistedConnection = true,
        bool transientConnection = false)
        : base(id, PanelKind.DatabaseViewer, title, DatabaseText.PanelKindLabel)
    {
        _pendingInitialObject = initialObject;
        _tunnelConnection = tunnelConnection?.Endpoint is ConnectionEndpoint.Ssh
            ? tunnelConnection
            : null;
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _sqlLanguageService = sqlLanguageService;
        _passwordResolver = passwordResolver;
        _sessionPassword = sessionPassword;
        IsTransientConnection = transientConnection;
        _recovery = transientConnection ? null : recovery;
        _savedTunnel = tunnelConnection;
        _isPersistedConnection = persistedConnection;
        _deferStoredCredentialAccess = deferStoredCredentialAccess;
        _passwordPersister = passwordPersister;
        PasswordStoreLabel = string.IsNullOrWhiteSpace(passwordStoreLabel)
            ? PlatformTerms.SaveInSecretStore
            : passwordStoreLabel;
        _forcedReadOnlyReason = string.IsNullOrWhiteSpace(forcedReadOnlyReason)
            ? null
            : forcedReadOnlyReason;
        DriverOptions = [.. client.Drivers.Select(descriptor => new DatabaseDriverOptionViewModel(descriptor))];
        if (DriverOptions.Count == 0)
        {
            throw new ArgumentException(
                "The database client exposes no drivers.",
                nameof(client));
        }

        _savedConnection = savedConnection;
        var effectiveDriverId = driverId ?? savedConnection?.DriverId;
        _selectedDriver = DriverOptions.FirstOrDefault(option =>
                string.Equals(option.Id, effectiveDriverId, StringComparison.Ordinal))
            ?? DriverOptions[0];
        _connectionString = connectionString ?? savedConnection?.ConnectionString ?? string.Empty;
        _initialRecoveryInput = CaptureRecoveryInput();
        ConnectCommand = new AsyncActionCommand(
            ConnectAsync,
            () => CanChangeConnection && HasConnectionTarget);
        DisconnectCommand = new AsyncActionCommand(
            () =>
            {
                Disconnect();
                return Task.CompletedTask;
            },
            () => IsConnected && CanChangeConnection);
        ToggleConnectionCommand = new AsyncActionCommand(
            () =>
            {
                if (!IsConnected)
                {
                    return ConnectAsync();
                }

                Disconnect();
                return Task.CompletedTask;
            },
            () => CanChangeConnection && (IsConnected || HasConnectionTarget));
        ReconnectCommand = new AsyncActionCommand(
            ConnectAsync,
            () => IsConnected && CanChangeConnection && HasConnectionTarget);
        RunQueryCommand = new AsyncActionCommand(
            RunQueryAsync,
            () => !IsBusy && IsConnected && !HasPendingChanges);
        CountQueryCommand = new AsyncActionCommand(
            CountQueryAsync,
            () => CanCountQuery);
        StopQueryCommand = new AsyncActionCommand(
            StopQueryAsync,
            () => _statementCancellation is { IsCancellationRequested: false });
        // Recovery may construct this panel during application startup. A
        // stored database or tunnel credential must not make that construction
        // open the OS credential store before the user presses Connect.
        Initialization = recovery is null && !string.IsNullOrWhiteSpace(_connectionString)
            && (savedConnection is not null || driverId is not null)
            && !NeedsPasswordPrompt
            && !(deferStoredCredentialAccess && RequiresStoredCredentialAccess)
            ? ConnectAsync()
            : Task.CompletedTask;
    }

    /// <summary>Raised when connecting needs a password only the user can supply.</summary>
    public event EventHandler? PasswordRequested;

    public SessionId? HostedSessionId => _hostedSession?.SessionId;

    public CapabilitySet HostedCapabilities =>
        _hostedSession?.Capabilities ?? CapabilitySet.Empty;

    public bool HasHostedSession => _hostedSession?.IsLinked == true;

    /// <summary>
    /// Admits agent reachability only after MainWindow has registered the
    /// panel's exact workspace owner with SessionHost.
    /// </summary>
    internal override void UpdateSessionOwner(SessionOwner owner) =>
        _hostedSession?.UpdateOwner(owner);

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
            PanelKind.DatabaseViewer);
        _hostInitialization = InitializeHostedSessionAsync();
        return _hostInitialization;
    }

    public bool IsSavedConnection => _savedConnection is not null;

    public DatabaseConnectionProfileId? SavedConnectionId => _savedConnection?.Id;

    public string? SavedConnectionName => _savedConnection?.Name;

    // Use only display identities here. Never put the connection string or
    // its driver-specific options in a label, even on an unsaved connection.
    public string QueryDestination
    {
        get
        {
            if (!IsConnected)
            {
                return string.Empty;
            }

            string? endpoint = null;
            try
            {
                var details = ParseConnectionDetails();
                var kind = Uri.CheckHostName(details.Host);
                if (details.Host is { Length: > 0 } host && kind != UriHostNameType.Unknown)
                {
                    var label = kind == UriHostNameType.IPv6 ? $"[{host.Trim('[', ']')}]" : host;
                    endpoint = details.Port is > 0 and <= 65535
                        ? string.Create(CultureInfo.InvariantCulture, $"{label}:{details.Port}")
                        : label;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException)
            {
                // A driver may only expose a database name.
            }

            return string.Join(" · ", new[] { SavedConnectionName, _tunnelConnection?.Name, endpoint, CurrentDatabaseLabel }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal));
        }
    }

    /// <summary>Snapshot the actual panel binding, including edits since the saved profile was selected.</summary>
    public PostgresCredentialTarget? GetCredentialTarget(IPostgresCredentialTest test)
    {
        ArgumentNullException.ThrowIfNull(test);
        return !_disposed && !IsConnected && !IsTransientConnection && !HasPendingChanges
            && (!IsBusy || _testingCredential) && UsesUnmodifiedSavedTarget && _savedTunnel is null
            && _savedConnection is { HasTunnel: false, PasswordSecret: null, DriverId: "postgres" } profile
            ? test.Describe(profile, _hostBindingId, _hostBindingRevision)
            : null;
    }

    /// <summary>
    /// A test grants no continuing access. Keep it separate from ConnectAsync and its
    /// session, recovery, worker, language-service and hosted-session bindings.
    /// </summary>
    public async Task<bool> TestCredentialAsync(
        IPostgresCredentialTest test,
        PostgresCredentialTarget target,
        SecretMaterial password,
        Func<bool> isCurrent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(isCurrent);
        if (IsBusy || _testingCredential || cancellationToken.IsCancellationRequested
            || GetCredentialTarget(test) != target || !isCurrent())
        {
            return false;
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        _testingCredential = true;
        IsBusy = true;
        try
        {
            return await test.TestAsync(target, password, CheckBindingAsync, lifetime.Token)
                && !lifetime.IsCancellationRequested && GetCredentialTarget(test) == target && isCurrent();
        }
        finally
        {
            _testingCredential = false;
            IsBusy = false;
        }

        async ValueTask<bool> CheckBindingAsync(CancellationToken token)
        {
            var valid = false;
            await AvaloniaUiThreadDispatcher.Instance.InvokeAsync(
                () => valid = _testingCredential && GetCredentialTarget(test) == target && isCurrent(),
                token);
            return valid;
        }
    }

    public bool CanStorePassword =>
        _passwordPersister is not null
        && _isPersistedConnection
        && _savedConnection is { PasswordSecret: null };

    public string PasswordStoreLabel { get; }

    /// <summary>What the address bar shows: the saved name, or the masked string.</summary>
    public string AddressBarText => _savedConnection?.Name ?? MaskedConnectionString;

    /// <summary>
    /// Binds this panel to a connection profile: driver, address, and tunnel
    /// become the profile's, and connecting resolves the stored password — or
    /// asks for one. A session password supplied by the editor avoids
    /// re-asking for what the user just typed. A non-persisted profile (the
    /// editor's "connect without saving") behaves identically but recovers as
    /// a raw target rather than a dangling saved reference.
    /// </summary>
    public void ApplySavedConnection(
        DatabaseConnectionProfile profile,
        string? sessionPassword = null,
        ConnectionProfile? tunnel = null,
        bool persisted = true)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeConnectionChange;
            return;
        }

        InvalidateHostedBinding();
        _savedConnection = profile;
        _isPersistedConnection = persisted;
        _savedTunnel = tunnel;
        _sessionPassword = string.IsNullOrEmpty(sessionPassword) ? null : sessionPassword;
        _tunnelConnection = tunnel?.Endpoint is ConnectionEndpoint.Ssh ? tunnel : null;
        var driver = DriverOptions.FirstOrDefault(option =>
            string.Equals(option.Id, profile.DriverId, StringComparison.Ordinal));
        if (driver is not null)
        {
            _selectedDriver = driver;
            OnPropertyChanged(nameof(SelectedDriver));
        }

        SetDatabases([]);
        SessionInfo = new DatabaseSessionInfo();
        ConnectionString = profile.ConnectionString;
        OnPropertyChanged(nameof(IsSavedConnection));
        OnPropertyChanged(nameof(SavedConnectionName));
        OnPropertyChanged(nameof(CanStorePassword));
        OnPropertyChanged(nameof(AddressBarText));
        OnPropertyChanged(nameof(RecoveryTarget));
        OnPropertyChanged(nameof(TunnelConnectionId));
        OnPropertyChanged(nameof(ConnectionDisplayName));
        PublishConnectionStatus();
        _ = ConnectAsync();
    }

    /// <summary>The prompt's answer; an empty value means connect without one.</summary>
    public void SetSessionPassword(string password)
    {
        InvalidateHostedBinding();
        _sessionPassword = password ?? string.Empty;
    }

    public async Task<bool> StoreSessionPasswordAsync(
        string password,
        CancellationToken cancellationToken = default)
    {
        if (!CanStorePassword
            || _savedConnection is not { } profile
            || string.IsNullOrEmpty(password))
        {
            return false;
        }

        var saved = await _passwordPersister!(profile.Id, password, cancellationToken);
        if (saved is null)
        {
            return false;
        }

        InvalidateHostedBinding();
        _savedConnection = saved;
        _sessionPassword = null;
        OnPropertyChanged(nameof(CanStorePassword));
        return true;
    }

    private bool NeedsPasswordPrompt =>
        _savedConnection is not null
        && !SelectedDriver.IsFileBased
        && _savedConnection.PasswordSecret is null
        && _sessionPassword is null
        && _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString).Password is null;

    private bool RequiresStoredCredentialAccess =>
        _savedConnection?.PasswordSecret is not null
        || _tunnelConnection?.Authentication is
            ConnectionAuthentication.Password or ConnectionAuthentication.PrivateKey;

    /// <summary>
    /// The string handed to the engine: a saved connection gets its password
    /// injected from the session or the vault; everything else passes through.
    /// </summary>
    private async Task<string> ResolveEffectiveConnectionStringAsync(
        CancellationToken cancellationToken)
    {
        if (SelectedDriver.IsFileBased)
        {
            return ConnectionString;
        }

        var details = _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString);
        if (details.Password is not null)
        {
            return ConnectionString;
        }

        var password = _sessionPassword;
        if (string.IsNullOrEmpty(password)
            && _savedConnection?.PasswordSecret is not null
            && _passwordResolver is not null)
        {
            password = await _passwordResolver(_savedConnection, cancellationToken);
        }

        if (string.IsNullOrEmpty(password))
        {
            return ConnectionString;
        }

        return _client.BuildConnectionString(SelectedDriver.Id, details with { Password = password });
    }

    public IReadOnlyList<DatabaseDriverOptionViewModel> DriverOptions { get; }

    public ObservableCollection<DatabaseTableItemViewModel> Tables { get; } = [];

    /// <summary>Lets tests and restore await the initial automatic connection.</summary>
    public Task Initialization { get; private set; }

    public void StartInitialization()
    {
        if (_initializationStarted || _recovery is null || _disposed)
        {
            return;
        }
        _initializationStarted = true;
        if (HasConnectionTarget && !NeedsPasswordPrompt
            && !(_deferStoredCredentialAccess && RequiresStoredCredentialAccess))
        {
            Initialization = ConnectAsync();
        }
    }

    public ICommand ConnectCommand { get; }

    public ICommand DisconnectCommand { get; }

    /// <summary>
    /// The toolbar's one connection button: it connects without a session and
    /// disconnects with one. Connect and Disconnect side by side, both
    /// enabled while connected, asked people to work out which applied.
    /// </summary>
    public ICommand ToggleConnectionCommand { get; }

    /// <summary>
    /// Opens the session again on the same target. A secondary action, so it
    /// lives in the connection button's context menu, not beside it.
    /// </summary>
    public ICommand ReconnectCommand { get; }

    public ICommand RunQueryCommand { get; }

    public ICommand CountQueryCommand { get; }

    public ICommand StopQueryCommand { get; }

    public bool IsStatementRunning => _statementCancellation is not null;

    public bool ShowQueryCount => _unknownQueryTotal && _rawQueryCanBrowse && _resultSource == DatabaseResultSource.RawQuery;

    private bool CanCountQuery => ShowQueryCount && CanRefreshTable && IsConnected && _rawQuerySql is not null;

    public DatabaseWorkspaceMode SelectedMode
    {
        get => _selectedMode;
        private set
        {
            if (SetProperty(ref _selectedMode, value))
            {
                OnPropertyChanged(nameof(ShowData));
                OnPropertyChanged(nameof(ShowStructure));
                OnPropertyChanged(nameof(ShowIndexes));
                // The data surface derives from the mode too; without this the
                // data grid stays visible underneath the structure view.
                OnPropertyChanged(nameof(ShowDataSurface));
            }
        }
    }

    public bool ShowData => SelectedMode == DatabaseWorkspaceMode.Data;

    public bool ShowStructure => SelectedMode == DatabaseWorkspaceMode.Structure;

    public bool ShowIndexes => SelectedMode == DatabaseWorkspaceMode.Indexes;

    public DatabaseOverviewMode SelectedDatabaseOverviewMode
    {
        get => _databaseOverviewMode;
        private set
        {
            if (SetProperty(ref _databaseOverviewMode, value))
            {
                OnPropertyChanged(nameof(IsDatabaseObjectsOverview));
                OnPropertyChanged(nameof(IsDatabaseDiagramOverview));
                OnPropertyChanged(nameof(ShowQueryEditor));
                OnPropertyChanged(nameof(ShowDataSurface));
            }
        }
    }

    public bool IsDatabaseObjectsOverview => IsDatabaseOverview
        && SelectedDatabaseOverviewMode == DatabaseOverviewMode.Objects;

    public bool IsDatabaseDiagramOverview => IsDatabaseOverview
        && SelectedDatabaseOverviewMode == DatabaseOverviewMode.ErDiagram;

    public bool ShowQueryEditor => ShowData && !IsDatabaseDiagramOverview;

    public bool ShowDataSurface => ShowData && !IsDatabaseDiagramOverview;

    /// <summary>The raw Mermaid source consumed by the native SVG renderer.</summary>
    public string MermaidDiagramSource
    {
        get => _mermaidDiagramSource;
        private set => SetProperty(ref _mermaidDiagramSource, value);
    }

    public string MermaidDiagramText
    {
        get => _mermaidDiagramText;
        private set => SetProperty(ref _mermaidDiagramText, value);
    }

    private IDatabaseDiagramSession? _diagramSession;
    private CancellationTokenSource? _diagramCancellation;

    public IDatabaseDiagramSession? DiagramSession => _diagramSession;

    public bool HasMermaidDiagram => _diagramSession is not null;

    public void SuspendDatabaseDiagram()
    {
        var mode = SelectedDatabaseOverviewMode;
        ResetDatabaseDiagram();
        SelectedDatabaseOverviewMode = mode;
    }

    public async Task ExportDatabaseDiagramAsync(Stream destination, DatabaseDiagramExport format, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        if (_diagramSession is { } session)
        {
            await session.ExportAsync(destination, format, linked.Token);
            return;
        }

        if (format != DatabaseDiagramExport.MermaidMarkdown)
        {
            throw FailureReason.Readable(new InvalidOperationException(DatabaseText.DiagramMustRenderForSvg));
        }

        await _client.ExportDatabaseSchemaSourceAsync(SelectedDriver.Id,
            await ResolveEffectiveConnectionStringAsync(linked.Token), _tunnelConnection, destination, linked.Token);
    }

    /// <summary>
    /// The optional, credential-free Calcite session consumed directly by the
    /// AvaloniaEdit surface. It appears only after the detached catalog loads;
    /// database browsing remains usable when the native worker is absent.
    /// </summary>
    public ISqlLanguageSession? SqlLanguageSession
    {
        get => _sqlLanguageSession;
        private set
        {
            if (SetProperty(ref _sqlLanguageSession, value))
            {
                OnPropertyChanged(nameof(HasSqlLanguageSession));
            }
        }
    }

    public bool HasSqlLanguageSession => SqlLanguageSession?.IsAvailable == true;

    public string SqlLanguageStatus
    {
        get => _sqlLanguageStatus;
        private set => SetProperty(ref _sqlLanguageStatus, value);
    }

    /// <summary>
    /// Request-scoped completion preference from the sidebar. The selected
    /// object never changes SQL validation or the worker catalog's defaults.
    /// </summary>
    public SqlCompletionContext SqlLanguageCompletionContext =>
        new(SelectedObject?.Descriptor.Id);

    /// <summary>Observable by tests and diagnostics; never blocks connecting.</summary>
    public Task SqlLanguageInitialization { get; private set; } = Task.CompletedTask;

    public DatabaseTableItemViewModel? SelectedObject => _selectedObject;

    public bool HasSelectedObject => _selectedObject is not null;

    public string SelectedObjectName => _selectedObject?.Name ?? DatabaseText.QueryResultsTitle;

    public string ObjectPickerLabel => _selectedObject?.Name ?? DatabaseText.ObjectPickerPlaceholder;

    public IReadOnlyList<DatabaseStructureColumnViewModel> StructureColumns
    {
        get => _structureColumns;
        private set => SetProperty(ref _structureColumns, value);
    }

    public IReadOnlyList<DatabaseIndexViewModel> Indexes
    {
        get => _indexes;
        private set => SetProperty(ref _indexes, value);
    }

    public IReadOnlyList<DatabaseFilterColumnViewModel> FilterColumns
    {
        get => _filterColumns;
        private set
        {
            if (SetProperty(ref _filterColumns, value))
            {
                RebuildFilterRows();
            }
        }
    }

    /// <summary>
    /// The stackable filter bar: one row per condition, each with its own
    /// include switch. Applying reads every included, complete row.
    /// </summary>
    public ObservableCollection<DatabaseFilterRowViewModel> FilterRows { get; } = [];

    /// <summary>The first row, which the single-filter surface reads and writes.</summary>
    private DatabaseFilterRowViewModel PrimaryFilterRow
    {
        get
        {
            if (FilterRows.Count == 0)
            {
                FilterRows.Add(CreateFilterRow());
            }

            return FilterRows[0];
        }
    }

    public void AddFilterRow(DatabaseFilterRowViewModel? after = null)
    {
        var index = after is null ? FilterRows.Count - 1 : FilterRows.IndexOf(after);
        FilterRows.Insert(index + 1, CreateFilterRow());
    }

    /// <summary>Removing the last row leaves one blank row, never an empty bar.</summary>
    public void RemoveFilterRow(DatabaseFilterRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        FilterRows.Remove(row);
        if (FilterRows.Count == 0)
        {
            FilterRows.Add(CreateFilterRow());
        }

        RaisePrimaryFilterChanged();
    }

    private DatabaseFilterRowViewModel CreateFilterRow()
    {
        var row = new DatabaseFilterRowViewModel(
            _filterColumns,
            kind => FilterOperatorsFor(kind, includeListOperators: true));
        row.PropertyChanged += (sender, _) =>
        {
            if (FilterRows.Count > 0 && ReferenceEquals(sender, FilterRows[0]))
            {
                RaisePrimaryFilterChanged();
            }
        };
        return row;
    }

    /// <summary>
    /// The columns changed under the bar: keep every condition that still names
    /// a live column, drop the rest, and never present an empty bar.
    /// </summary>
    private void RebuildFilterRows()
    {
        var kept = FilterRows
            .Where(row => row.Column is not null)
            .Select(row => (
                ColumnName: row.Column!.Name,
                Operator: row.Operator?.Operator,
                row.Value,
                row.IsIncluded))
            .ToArray();
        FilterRows.Clear();
        foreach (var previous in kept)
        {
            var column = _filterColumns.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, previous.ColumnName, StringComparison.Ordinal));
            if (column is null)
            {
                continue;
            }

            var row = CreateFilterRow();
            row.Column = column;
            if (previous.Operator is { } filterOperator)
            {
                row.Operator = row.Operators.FirstOrDefault(option =>
                        option.Operator == filterOperator)
                    ?? row.Operator;
            }

            row.Value = previous.Value;
            row.IsIncluded = previous.IsIncluded;
            FilterRows.Add(row);
        }

        if (FilterRows.Count == 0)
        {
            FilterRows.Add(CreateFilterRow());
        }

        RaisePrimaryFilterChanged();
    }

    private void RaisePrimaryFilterChanged()
    {
        OnPropertyChanged(nameof(FilterColumn));
        OnPropertyChanged(nameof(FilterOperator));
        OnPropertyChanged(nameof(FilterValue));
        OnPropertyChanged(nameof(FilterOperators));
        OnPropertyChanged(nameof(FilterNeedsValue));
    }

    public IReadOnlyList<DatabaseFilterOperatorViewModel> FilterOperators =>
        PrimaryFilterRow.Operators;

    public DatabaseFilterColumnViewModel? FilterColumn
    {
        get => PrimaryFilterRow.Column;
        set => PrimaryFilterRow.Column = value;
    }

    public DatabaseFilterOperatorViewModel? FilterOperator
    {
        get => PrimaryFilterRow.Operator;
        set => PrimaryFilterRow.Operator = value;
    }

    public string FilterValue
    {
        get => PrimaryFilterRow.Value;
        set => PrimaryFilterRow.Value = value;
    }

    public bool FilterNeedsValue => PrimaryFilterRow.NeedsValue;

    public bool CanEditRows => _forcedReadOnlyReason is null
        && _selectedObjectDetails?.CanEdit == true;

    public bool CanMutateRows => CanEditRows && !IsBusy;

    public bool CanDeleteSelectedRow => CanMutateRows && SelectedRow is not null;

    /// <summary>
    /// The Add Row button's tooltip, naming its key as the context menu does:
    /// ⌥⌘N on a Mac, Ctrl+Shift+N elsewhere.
    /// </summary>
    public static string AddRowTip { get; } = KeySequenceDisplay.WithShortcut(
        DatabaseText.AddRowTooltip,
        new KeyStroke(
            "N",
            HostPlatform.Current == HostOperatingSystem.MacOS
                ? KeyModifiers.Alt | KeyModifiers.Meta
                : KeyModifiers.Control | KeyModifiers.Shift));

    /// <summary>
    /// Duplicate copies one row. With several selected it is unavailable
    /// rather than quietly copying only the inspected one.
    /// </summary>
    public bool CanDuplicateSelectedRow => CanMutateRows
        && SelectedRow?.IsValid == true
        && !HasMultipleSelectedRows;

    public bool CanCopySelectedRowAsInsert => _selectedObjectDetails?.Object.Kind
        == DatabaseTableKind.Table
        && SelectedRow?.IsValid == true;

    public bool CanSetSelectedCellNull => CanMutateRows
        && SelectedRow?.Cells.Any(cell => cell.CanSetNull) == true;

    public bool CanSetSelectedCellDefault => CanMutateRows
        && SelectedRow is { IsNew: true } row
        && row.Cells.Any(cell => cell.CanSetDefault);

    public bool CanChangeSelectedObject => !HasPendingChanges && !IsBusy;

    public bool CanChangeConnection => CanChangeSelectedObject;

    public bool CanFilterTable => CanBrowseCurrentResults
        && FilterColumns.Count > 0
        && !HasPendingChanges
        && !IsBusy;

    public bool CanRefreshTable => CanBrowseCurrentResults
        && !HasPendingChanges
        && !IsBusy;

    public bool CanSortTable => CanBrowseCurrentResults
        && ResultColumns.Count > 0
        && !HasPendingChanges
        && !IsBusy;

    public bool CanChangePageLimit => CanBrowseCurrentResults
        && ResultColumns.Count > 0
        && !HasPendingChanges
        && !IsBusy;

    private bool CanBrowseCurrentResults =>
        _resultSource == DatabaseResultSource.StructuredTable
        || (_resultSource == DatabaseResultSource.RawQuery && _rawQueryCanBrowse);

    public bool CanGoToPreviousPage => HasPreviousPage
        && CanFilterTable
        && CanPageCurrentResults;

    public bool CanGoToNextPage => HasNextPage
        && CanFilterTable
        && CanPageCurrentResults;

    public string? PagingHint
    {
        get
        {
            if (!HasNextPage || !CanBrowseCurrentResults || CanPageCurrentResults)
            {
                return null;
            }

            // A grid sort cannot make up for a missing part of a composite key.
            return HasCompleteRawResultKey ? DatabaseText.PagingRequiresSort : DatabaseText.PagingRequiresKey;
        }
    }

    private bool CanPageCurrentResults => _resultSource == DatabaseResultSource.StructuredTable
        || (_resultSource == DatabaseResultSource.RawQuery
            && _rawQueryCanBrowse
            && _tableQuery.Sorts.Count > 0
            && HasCompleteRawResultKey);

    private bool HasCompleteRawResultKey
    {
        get
        {
            var expectedKeys = _selectedObjectDetails?.PrimaryKey;
            if (expectedKeys is null || expectedKeys.Count == 0)
            {
                return false;
            }

            var projectedKeys = _rawQueryColumns
                .Where(column => column.IsKey)
                .Select(column => column.BaseColumnName ?? column.Name)
                .ToHashSet(StringComparer.Ordinal);
            return projectedKeys.Count == expectedKeys.Count
                && expectedKeys.All(key => projectedKeys.Contains(key.Name));
        }
    }

    public bool CanRevertChanges => HasPendingChanges && !IsBusy;

    public string? ReadOnlyReason => _forcedReadOnlyReason
        ?? (_selectedObjectDetails is null
            ? _resultSource == DatabaseResultSource.RawQuery
                ? _rawQueryCanBrowse
                    ? DatabaseText.ReadOnlyQueryNotOneTable
                    : DatabaseText.ReadOnlyStatementResult
                : DatabaseText.ReadOnlyRunPreview
            : _selectedObjectDetails.ReadOnlyReason);

    // A forced reason is a mode of the whole panel, not news about the
    // selected object: the embedded preview is read-only by construction, and
    // saying so beside disabled buttons was noise. Object-specific reasons
    // still show — they explain something the person could change.
    public bool HasReadOnlyReason => !CanEditRows
        && ReadOnlyReason is not null
        && _forcedReadOnlyReason is null;

    public bool HasPreviousPage => _tableQuery.Offset > 0;

    public bool HasNextPage => _hasNextPage;

    public long TotalRows => _totalRows;

    /// <summary>
    /// The matching-row count as the pager states it: "6 rows", in the reader's
    /// own digit grouping.
    /// </summary>
    public string TotalRowsText => _unknownQueryTotal
        ? DatabaseText.RowsShown(_shownQueryRows)
        : DatabaseText.RowCountPlain(TotalRows);

    /// <summary>
    /// Where the page on screen sits in the result: "Page 2 of 5" when the
    /// total is known, "Page 2" while it is not.
    /// </summary>
    public string PagePositionText => PagePosition(_tableQuery.Offset, _tableQuery.Limit, _unknownQueryTotal ? 0 : TotalRows);

    internal static string PagePosition(int offset, int limit, long totalRows)
    {
        var size = Math.Max(1, limit);
        var page = (offset / size) + 1;
        if (totalRows <= 0)
        {
            return DatabaseText.PagePosition(page);
        }

        var pages = Math.Max(page, (totalRows + size - 1) / size);
        return DatabaseText.PagePositionOfTotal(page, pages);
    }

    public string PageLimitText
    {
        get => _pageLimitText;
        set => SetProperty(ref _pageLimitText, value ?? string.Empty);
    }

    public bool HasPendingChanges => _deletedRows.Count > 0
        || ResultRows.Any(row => row.IsDirty);

    public bool CanSaveChanges => CanEditRows
        && !IsBusy
        && HasPendingChanges
        && ResultRows.All(row => row.IsValid);

    public DatabaseDriverOptionViewModel SelectedDriver
    {
        get => _selectedDriver;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (HasPendingChanges)
            {
                ErrorMessage = DatabaseText.PendingChangesBeforeDriverChange;
                OnPropertyChanged(nameof(SelectedDriver));
                return;
            }

            if (SetProperty(ref _selectedDriver, value))
            {
                InvalidateHostedBinding();
                SetConnected(false);
                ClearSelectedObject();
                OnPropertyChanged(nameof(RecoveryTarget));
            }
        }
    }

    public string ConnectionString
    {
        get => _connectionString;
        set
        {
            if (HasPendingChanges)
            {
                ErrorMessage = DatabaseText.PendingChangesBeforeConnectionChange;
                OnPropertyChanged(nameof(ConnectionString));
                OnPropertyChanged(nameof(MaskedConnectionString));
                OnPropertyChanged(nameof(AddressBarText));
                return;
            }

            if (SetProperty(ref _connectionString, value ?? string.Empty))
            {
                InvalidateHostedBinding();
                SetConnected(false);
                ClearSelectedObject();
                _connectionFailed = false;
                OnPropertyChanged(nameof(MaskedConnectionString));
                OnPropertyChanged(nameof(AddressBarText));
                PublishConnectionStatus();
                RaiseCommandStates();
            }
        }
    }

    private static readonly Regex PasswordAssignment = new(
        "(?<key>\\b(?:password|pwd|passphrase)\\s*=\\s*)[^;]*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// What the address bar shows while not being edited: the connection
    /// string with any password value replaced by dots. The real value stays
    /// in <see cref="ConnectionString"/>.
    /// </summary>
    public string MaskedConnectionString =>
        PasswordAssignment.Replace(ConnectionString, match =>
            match.Groups["key"].Value + "••••••");

    /// <summary>The current string decomposed for the details dialog.</summary>
    public DatabaseConnectionDetails ParseConnectionDetails() =>
        _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString);

    /// <summary>
    /// Applies dialog fields and probes the connection right away. Editing raw
    /// fields detaches the panel from any saved connection.
    /// </summary>
    public Task ApplyConnectionDetailsAsync(DatabaseConnectionDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeConnectionChange;
            return Task.CompletedTask;
        }

        _savedConnection = null;
        _sessionPassword = null;
        OnPropertyChanged(nameof(IsSavedConnection));
        OnPropertyChanged(nameof(SavedConnectionName));
        OnPropertyChanged(nameof(CanStorePassword));
        ConnectionString = _client.BuildConnectionString(SelectedDriver.Id, details);
        OnPropertyChanged(nameof(AddressBarText));
        OnPropertyChanged(nameof(RecoveryTarget));
        return string.IsNullOrWhiteSpace(ConnectionString)
            ? Task.CompletedTask
            : ConnectAsync();
    }

    public string QueryText
    {
        get => _queryText;
        set => SetProperty(ref _queryText, value ?? string.Empty);
    }

    /// <summary>Filters the objects sidebar by substring, TablePlus-style.</summary>
    public string TableFilter
    {
        get => _tableFilter;
        set
        {
            if (SetProperty(ref _tableFilter, value ?? string.Empty))
            {
                RefreshTables();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
                PublishInteractionStates();
                PublishConnectionStatus();
            }
        }
    }

    public bool IsConnected => _isConnected;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                ReportError(value, DatabaseText.ErrorNoticeTitle);
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => ErrorMessage is not null;

    public string? InterchangeNotice
    {
        get => _interchangeNotice;
        private set
        {
            if (SetProperty(ref _interchangeNotice, value))
            {
                OnPropertyChanged(nameof(HasInterchangeNotice));
            }
        }
    }

    public bool HasInterchangeNotice => InterchangeNotice is not null;

    public string StatusText => IsBusy
        ? DatabaseText.StatusWorking
        : IsConnected
            ? DatabaseText.StatusConnectedObjects(Tables.Count)
            : DatabaseText.StatusNotConnected;

    public string ResultSummary
    {
        get => _resultSummary;
        private set => SetProperty(ref _resultSummary, value);
    }

    public IReadOnlyList<DatabaseResultColumnViewModel> ResultColumns
    {
        get => _resultColumns;
        private set
        {
            if (SetProperty(ref _resultColumns, value))
            {
                OnPropertyChanged(nameof(HasResults));
                OnPropertyChanged(nameof(ShowEmptyHint));
            }
        }
    }

    public IReadOnlyList<DatabaseResultRowViewModel> ResultRows
    {
        get => _resultRows;
        private set
        {
            if (SetProperty(ref _resultRows, value))
            {
                OnPropertyChanged(nameof(HasResults));
                OnPropertyChanged(nameof(ShowEmptyHint));
                // A selection is of rows on this page; a row the page no
                // longer holds is no longer selected.
                if (_selectedRows.Count > 0)
                {
                    var onPage = value.ToHashSet(ReferenceEqualityComparer.Instance);
                    PublishSelectedRows([.. _selectedRows.Where(onPage.Contains)]);
                }
            }
        }
    }

    public bool HasResults => ResultColumns.Count > 0;

    public bool ShowEmptyHint => !HasResults;

    public DatabaseResultRowViewModel? SelectedRow => _selectedRow;

    public bool HasSelectedRow => _selectedRow is not null;

    /// <summary>
    /// Every row the grid has selected, in page order. The SQL result grid
    /// selects the way a Mac table does — Shift and Command extend it — so
    /// Copy and Delete act on all of them, while <see cref="SelectedRow"/>
    /// is the one the inspector shows.
    /// </summary>
    public IReadOnlyList<DatabaseResultRowViewModel> SelectedRows => _selectedRows;

    /// <summary>Whether the grid's selection is more than one row.</summary>
    public bool HasMultipleSelectedRows => _selectedRows.Count > 1;

    public string SelectedRowTitle => _selectedRow is not { } row
        ? string.Empty
        : _selectedRows.Count > 1
            ? DatabaseText.SelectedRowsTitle(row.Number, _selectedRows.Count)
            : DatabaseText.SelectedRowTitle(row.Number);

    public IReadOnlyList<DatabaseRowFieldViewModel> SelectedRowFields
    {
        get => _selectedRowFields;
        private set => SetProperty(ref _selectedRowFields, value);
    }

    /// <summary>
    /// Selects one row for the field inspector; selecting the current row again
    /// or passing null clears the inspector.
    /// </summary>
    public void SelectRow(DatabaseResultRowViewModel? row)
    {
        if (ReferenceEquals(_selectedRow, row))
        {
            row = null;
        }

        _selectedRow?.IsSelected = false;

        _selectedRow = row;
        row?.IsSelected = true;
        _selectedRows = row is null ? [] : [row];

        RefreshSelectedRowFields();
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(HasSelectedRow));
        OnPropertyChanged(nameof(SelectedRowTitle));
        OnPropertyChanged(nameof(SelectedRows));
        OnPropertyChanged(nameof(HasMultipleSelectedRows));
        PublishInteractionStates();
    }

    /// <summary>
    /// Takes the grid's whole selection. Rows that are not on this page are
    /// ignored, and the inspected row stays part of the selection.
    /// </summary>
    public void SelectRows(IEnumerable<DatabaseResultRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var chosen = rows.ToHashSet(ReferenceEqualityComparer.Instance);
        if (_selectedRow is { } inspected)
        {
            chosen.Add(inspected);
        }

        PublishSelectedRows([.. ResultRows.Where(chosen.Contains)]);
    }

    private void PublishSelectedRows(IReadOnlyList<DatabaseResultRowViewModel> rows)
    {
        if (rows.SequenceEqual(_selectedRows, ReferenceEqualityComparer.Instance))
        {
            return;
        }

        _selectedRows = rows;
        OnPropertyChanged(nameof(SelectedRows));
        OnPropertyChanged(nameof(HasMultipleSelectedRows));
        OnPropertyChanged(nameof(SelectedRowTitle));
        OnPropertyChanged(nameof(CanDuplicateSelectedRow));
    }

    private void RefreshSelectedRowFields()
    {
        foreach (var field in SelectedRowFields)
        {
            field.Dispose();
        }

        SelectedRowFields = _selectedRow is null
            ? []
            : ResultColumns
                .Zip(
                    _selectedRow.Cells,
                    (column, cell) => new DatabaseRowFieldViewModel(column, cell))
                .ToArray();
    }

    /// <summary>
    /// An unchanged saved profile can retain its catalog address. Any live target
    /// change needs an immutable confidential recovery entry instead.
    /// </summary>
    private bool UsesUnmodifiedSavedTarget => _savedConnection is { } saved && _isPersistedConnection
        && string.Equals(SelectedDriver.Id, saved.DriverId, StringComparison.Ordinal)
        && string.Equals(ConnectionString, saved.ConnectionString, StringComparison.Ordinal)
        && _tunnelConnection == _savedTunnel
        && _sessionPassword is null;

    public bool IsTransientConnection { get; }

    public string? RecoveryTarget => IsTransientConnection ? null : UsesUnmodifiedSavedTarget && _savedConnection is { } saved
        ? $"saved:{saved.Id.Value}"
        : _importedConnectionRequired && !HasConnectionTarget
            ? DatabaseRecoveryToken.ReconnectTarget
            : _recovery?.Target;

    internal bool CanPreserveInitialSourceConnection => _acceptedInitialRecoveryBinding is not null
        && _latestResolvedRecoveryBinding == _acceptedInitialRecoveryBinding
        && CaptureRecoveryInput() == _initialRecoveryInput
        && SourceDefinition is { } source
        && _initialRecoveryInput.MatchesSourceTarget(source, RecoveryTarget);

    private DatabaseRecoveryPayload CaptureRecoveryInput() =>
        new(SelectedDriver.Id, ConnectionString, _sessionPassword, _tunnelConnection, _savedConnection);

    internal void RequireImportedConnection()
    {
        _importedConnectionRequired = true;
        ErrorMessage = DatabaseText.ImportedPanelNeedsConnection;
        OnPropertyChanged(nameof(RecoveryTarget));
    }

    public Task RecoveryPersistence { get; private set; } = Task.CompletedTask;

    private async Task PersistRecoveryAsync(string? effectiveConnectionString = null)
    {
        if (_recovery is null || UsesUnmodifiedSavedTarget || !HasConnectionTarget || _disposed)
        {
            return;
        }
        try
        {
            var saved = await _recovery.SaveAsync(new(SelectedDriver.Id, effectiveConnectionString ?? ConnectionString,
                _sessionPassword, _tunnelConnection, _savedConnection), _lifetime.Token);
            if (!_disposed)
            {
                if (!saved)
                {
                    ErrorMessage = DatabaseText.SaveConnectionFailed(PlatformTerms.SecretStore);
                    if (_recovery.CleanupIncomplete)
                    {
                        ErrorMessage = DatabaseText.SaveConnectionFailedCleanup(PlatformTerms.SecretStore);
                    }
                }
                OnPropertyChanged(nameof(RecoveryTarget));
            }
        }
        catch (OperationCanceledException) when (_disposed || _lifetime.IsCancellationRequested)
        {
        }
    }

    /// <summary>The SSH connection queries tunnel through, or null for direct.</summary>
    public ConnectionId? TunnelConnectionId => _tunnelConnection?.Id;

    /// <summary>
    /// The tunnel profile itself — a twin panel on the same connection needs
    /// the profile, because an inline tunnel is not in any catalog.
    /// </summary>
    public ConnectionProfile? TunnelConnection => _tunnelConnection;

    internal DatabaseConnectionProfile? BoundConnectionProfile => _savedConnection;

    internal string? SessionPassword => _sessionPassword;

    /// <summary>
    /// The connection pill's label: the profile this panel is bound to, or an
    /// invitation when it has nothing to connect to yet.
    /// </summary>
    public string ConnectionDisplayName => _savedConnection?.Name
        ?? (string.IsNullOrWhiteSpace(ConnectionString)
            ? DatabaseText.SelectConnection
            : SelectedDriver.DisplayName);

    /// <summary>Something to connect to exists — a target, saved or raw.</summary>
    public bool HasConnectionTarget => !string.IsNullOrWhiteSpace(ConnectionString);

    /// <summary>One button reads as the action it would perform.</summary>
    public string ConnectionActionLabel => IsConnected ? DatabaseText.Disconnect : CommonText.Connect;

    /// <summary>
    /// The header's status mark: what the connection is doing, as a tone the
    /// dot draws and, with Differentiate Without Color, a glyph.
    /// </summary>
    public StatusTone ConnectionStatusTone => IsConnected
        ? StatusTone.Success
        : _connectionFailed
            ? StatusTone.Danger
            : IsConnecting
                ? StatusTone.Warning
                : StatusTone.Neutral;

    /// <summary>
    /// A connection attempt is in flight: not yet connected or failed, with a
    /// target to reach and the panel busy reaching it.
    /// </summary>
    private bool IsConnecting => !IsConnected && IsBusy && HasConnectionTarget;

    /// <summary>The same state in words, for the mark's tooltip and VoiceOver.</summary>
    public string ConnectionStatusLabel => IsConnected
        ? DatabaseText.ConnectionStatusConnected(ConnectionDisplayName)
        : _connectionFailed
            ? DatabaseText.ConnectionStatusFailed(ConnectionDisplayName)
            : IsConnecting
                ? DatabaseText.ConnectionStatusConnecting(ConnectionDisplayName)
                : HasConnectionTarget
                    ? DatabaseText.StatusNotConnected
                    : DatabaseText.ConnectionStatusNone;

    /// <summary>Session facts read after connecting; empty when unknown.</summary>
    public DatabaseSessionInfo SessionInfo
    {
        get => _sessionInfo;
        private set
        {
            if (SetProperty(ref _sessionInfo, value))
            {
                OnPropertyChanged(nameof(ConnectionSummary));
            }
        }
    }

    /// <summary>Databases the connected principal may switch to.</summary>
    public IReadOnlyList<string> Databases => _databases;

    /// <summary>The selector shows only when there is a real choice to make.</summary>
    public bool HasDatabaseChoices => _databases.Count > 0;

    /// <summary>
    /// The database the session is in. Picking another rebuilds the address
    /// with it and reconnects — which is what USE means everywhere.
    /// </summary>
    public string? SelectedDatabase
    {
        get => _selectedDatabase;
        set
        {
            if (!SetProperty(ref _selectedDatabase, value)
                || _suppressDatabaseSwitch
                || value is null)
            {
                return;
            }

            _ = SwitchDatabaseAsync(value);
        }
    }

    /// <summary>
    /// The status bar's account of the session: engine and version, transport
    /// security, route, principal, database, and selected object. Never the
    /// connection string.
    /// </summary>
    public string ConnectionSummary
    {
        get
        {
            if (!IsConnected)
            {
                return string.Empty;
            }

            var details = _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString);
            var facts = new List<string>
            {
                SessionInfo.ServerVersion is { } version
                    ? $"{SelectedDriver.DisplayName} {version}"
                    : SelectedDriver.DisplayName,
            };
            if (SessionInfo.TlsProtocol is { } tls)
            {
                facts.Add(tls);
            }

            if (_tunnelConnection is { } tunnel)
            {
                facts.Add($"SSH {tunnel.Name}");
            }

            if (details.Username is { } user)
            {
                facts.Add(user);
            }

            var database = SelectedDatabase ?? details.Database;
            if (!string.IsNullOrEmpty(database))
            {
                facts.Add(database);
            }

            if (_selectedObject is { } selected)
            {
                facts.Add(selected.Name);
            }

            // The middle dot is the status bar's one separator in every panel.
            return string.Join(" · ", facts);
        }
    }

    private void SetDatabases(IReadOnlyList<string> databases)
    {
        _databases = databases;
        OnPropertyChanged(nameof(Databases));
        OnPropertyChanged(nameof(HasDatabaseChoices));
    }

    /// <summary>
    /// Reads the optional session facts after a proven connection: version and
    /// TLS for the status bar, the database list for the selector. A probe the
    /// server refuses leaves the facts empty — the connection itself already
    /// succeeded.
    /// </summary>
    private async Task RefreshSessionFactsAsync(CancellationToken cancellationToken)
    {
        var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
        try
        {
            SessionInfo = await _client.DescribeSessionAsync(
                SelectedDriver.Id,
                connectionString,
                _tunnelConnection,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            SessionInfo = new DatabaseSessionInfo();
        }

        var databases = Array.Empty<string>() as IReadOnlyList<string>;
        if (SelectedDriver.CanListDatabases)
        {
            try
            {
                databases = await _client.ListDatabasesAsync(
                    SelectedDriver.Id,
                    connectionString,
                    _tunnelConnection,
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                databases = [];
            }
        }

        SetDatabases(databases);
        _suppressDatabaseSwitch = true;
        try
        {
            SelectedDatabase = _client
                .ParseConnectionDetails(SelectedDriver.Id, ConnectionString)
                .Database;
        }
        finally
        {
            _suppressDatabaseSwitch = false;
        }

        OnPropertyChanged(nameof(ConnectionSummary));
    }

    private async Task SwitchDatabaseAsync(string database)
    {
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeDatabaseSwitch;
            return;
        }

        var details = _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString);
        if (string.Equals(details.Database, database, StringComparison.Ordinal))
        {
            return;
        }

        // Keep the saved profile unchanged; persist the selected database as a
        // separate confidential session target.
        ConnectionString = _client.BuildConnectionString(
            SelectedDriver.Id,
            details with { Database = database });
        await ConnectAsync();
    }

    /// <summary>
    /// The database overview is on screen: the sidebar header highlights and
    /// the object perspectives (Data/Structure/Indexes) do not apply.
    /// </summary>
    public bool IsDatabaseOverview => _isDatabaseOverview;

    /// <summary>
    /// The one place the selected object changes: the sidebar highlight and
    /// the overview flag follow it everywhere.
    /// </summary>
    private void SetSelectedObjectItem(DatabaseTableItemViewModel? item)
    {
        _selectedObject = item;
        _isDatabaseOverview = false;
        foreach (var table in _allTables)
        {
            table.IsSelected = ReferenceEquals(table, item);
        }

        // A restored object may not be in the sidebar list; it still reads
        // as selected wherever it is shown.
        item?.IsSelected = true;

        OnPropertyChanged(nameof(IsDatabaseOverview));
        OnPropertyChanged(nameof(IsDatabaseObjectsOverview));
        OnPropertyChanged(nameof(IsDatabaseDiagramOverview));
        OnPropertyChanged(nameof(ShowQueryEditor));
        OnPropertyChanged(nameof(ShowDataSurface));
        OnPropertyChanged(nameof(SqlLanguageCompletionContext));
    }

    /// <summary>The name the sidebar's database header wears.</summary>
    public string CurrentDatabaseLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                return SelectedDriver.DisplayName;
            }

            try
            {
                var details = _client.ParseConnectionDetails(SelectedDriver.Id, ConnectionString);
                return SelectedDatabase
                    ?? details.Database
                    ?? (details.FilePath is { } path ? Path.GetFileName(path) : null)
                    ?? SelectedDriver.DisplayName;
            }
            catch (Exception exception)
                when (exception is ArgumentException or FormatException)
            {
                return SelectedDriver.DisplayName;
            }
        }
    }

    /// <summary>
    /// The database itself as the selected object: a read-only catalog of its
    /// objects — schema, name, kind — in the result grid. Built from what
    /// connecting already listed, so every engine answers identically.
    /// </summary>
    public void ShowDatabaseOverview()
    {
        if (IsDatabaseDiagramOverview)
        {
            ResetDatabaseDiagram();
        }

        if (IsBusy || !IsConnected)
        {
            return;
        }

        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeLeavingObject;
            return;
        }

        ClearSelectedObject();
        SelectedDatabaseOverviewMode = DatabaseOverviewMode.Objects;
        // An engine without schemas — SQLite — gets no Schema column at all
        // rather than one that says NULL on every row; one with them shows an
        // empty cell for an object that has none.
        var hasSchemas = _allTables.Any(table =>
            !string.IsNullOrEmpty(table.Descriptor.Schema ?? table.Descriptor.Catalog));
        DatabaseColumnDescriptor[] columns = hasSchemas
            ?
            [
                new(DatabaseText.OverviewSchemaHeader, "TEXT", DatabaseValueKind.Text),
                new(CommonText.Name, "TEXT", DatabaseValueKind.Text),
                new(CommonText.Kind, "TEXT", DatabaseValueKind.Text),
            ]
            :
            [
                new(CommonText.Name, "TEXT", DatabaseValueKind.Text),
                new(CommonText.Kind, "TEXT", DatabaseValueKind.Text),
            ];
        double[] widths = hasSchemas ? [180, 280, 100] : [280, 100];
        ResultColumns = [.. columns.Select((column, ordinal) => new DatabaseResultColumnViewModel(column, widths[ordinal]))];
        ResultRows = [.. _allTables
            .Select((table, index) => new DatabaseResultRowViewModel(
                index + 1,
                hasSchemas
                    ?
                    [
                        table.Descriptor.Schema ?? table.Descriptor.Catalog ?? string.Empty,
                        table.Descriptor.Name,
                        table.KindLabel,
                    ]
                    : [table.Descriptor.Name, table.KindLabel],
                widths))];
        // The pager counts what the grid shows: every object, on one page.
        _unknownQueryTotal = false;
        _totalRows = _allTables.Count;
        _hasNextPage = false;
        _tableQuery = _tableQuery with { Offset = 0 };
        OnPropertyChanged(nameof(TotalRows));
        OnPropertyChanged(nameof(TotalRowsText));
        OnPropertyChanged(nameof(PagePositionText));
        OnPropertyChanged(nameof(HasPreviousPage));
        OnPropertyChanged(nameof(HasNextPage));
        ResultSummary = $"{DatabaseText.ObjectCount(_allTables.Count)} · {CurrentDatabaseLabel}";
        _isDatabaseOverview = true;
        OnPropertyChanged(nameof(IsDatabaseOverview));
        OnPropertyChanged(nameof(IsDatabaseObjectsOverview));
        OnPropertyChanged(nameof(IsDatabaseDiagramOverview));
        OnPropertyChanged(nameof(ShowQueryEditor));
        OnPropertyChanged(nameof(ShowDataSurface));
    }

    /// <summary>
    /// Opens the database-wide Mermaid ER source. The graph is loaded lazily
    /// and cached for this connected catalog; reconnecting invalidates it.
    /// </summary>
    public async Task ShowDatabaseDiagramAsync()
    {
        if (IsBusy || !IsConnected)
        {
            return;
        }

        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeLeavingObject;
            return;
        }

        if (!IsDatabaseOverview)
        {
            ShowDatabaseOverview();
        }

        SelectedDatabaseOverviewMode = DatabaseOverviewMode.ErDiagram;
        if (HasMermaidDiagram)
        {
            return;
        }

        await RunGuardedAsync(DatabaseOperation.OpenDiagram, async cancellationToken =>
        {
            _diagramCancellation?.Cancel();
            _diagramCancellation?.Dispose();
            _diagramCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var diagramToken = _diagramCancellation.Token;
            IDatabaseDiagramSession session;
            try
            {
                session = await _client.OpenDatabaseDiagramAsync(
                    SelectedDriver.Id,
                    await ResolveEffectiveConnectionStringAsync(diagramToken),
                    _tunnelConnection,
                    diagramToken);
            }
            catch (OperationCanceledException) when (diagramToken.IsCancellationRequested)
            {
                return;
            }

            if (diagramToken.IsCancellationRequested || !IsDatabaseDiagramOverview)
            {
                await session.DisposeAsync();
                return;
            }

            _diagramSession = session;
            OnPropertyChanged(nameof(DiagramSession));
            OnPropertyChanged(nameof(HasMermaidDiagram));
        });
    }

    /// <summary>
    /// Forgets the session without touching what it pointed at: tables, the
    /// database list, and session facts clear; the bound connection stays so
    /// Connect brings it back.
    /// </summary>
    public void Disconnect()
    {
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeDisconnect;
            return;
        }

        SetConnected(false);
        ClearSelectedObject();
        _allTables = [];
        RefreshTables();
        SetDatabases([]);
        SessionInfo = new DatabaseSessionInfo();
        ErrorMessage = null;
        _connectionFailed = false;
        PublishConnectionStatus();
        InvalidateHostedSession();
    }

    /// <summary>
    /// Routes queries through an SSH local port-forward over the given
    /// connection; a null or non-SSH connection means a direct connection. A
    /// connected panel re-probes through the new route immediately.
    /// </summary>
    public void SetTunnel(ConnectionProfile? connection)
    {
        var tunnel = connection?.Endpoint is ConnectionEndpoint.Ssh ? connection : null;
        if (tunnel == _tunnelConnection)
        {
            return;
        }

        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeRouteChange;
            return;
        }

        _tunnelConnection = tunnel;
        InvalidateHostedBinding();
        OnPropertyChanged(nameof(TunnelConnectionId));
        OnPropertyChanged(nameof(ConnectionDisplayName));
        PublishConnectionStatus();
        SetConnected(false);
        ClearSelectedObject();
        if (!string.IsNullOrWhiteSpace(ConnectionString))
        {
            _ = ConnectAsync();
        }
    }

    public async Task ConnectAsync()
    {
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeReconnect;
            return;
        }

        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            ErrorMessage = DatabaseText.EnterConnectionStringFirst;
            return;
        }

        if (NeedsPasswordPrompt)
        {
            PasswordRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        // A new attempt is in flight, not the last one's failure.
        _connectionFailed = false;
        await RunGuardedAsync(DatabaseOperation.Connect, async cancellationToken =>
        {
            _latestResolvedRecoveryBinding = null;
            var input = CaptureRecoveryInput();
            var connectionString =
                await ResolveEffectiveConnectionStringAsync(cancellationToken);
            RecoveryPersistence = PersistRecoveryAsync(connectionString);
            await RecoveryPersistence;
            var tables = await _client.ListTablesAsync(
                SelectedDriver.Id,
                connectionString,
                _tunnelConnection,
                cancellationToken);
            _latestResolvedRecoveryBinding = input with { ConnectionString = connectionString };
            if (input == _initialRecoveryInput && CaptureRecoveryInput() == input)
            {
                _acceptedInitialRecoveryBinding ??= _latestResolvedRecoveryBinding;
            }
            ResetDatabaseDiagram();
            _allTables = [.. tables.Select(table => new DatabaseTableItemViewModel(table))];
            RefreshTables();
            SetConnected(true);
            OnPropertyChanged(nameof(RecoveryTarget));
            await RefreshSessionFactsAsync(cancellationToken);
            QueueHostedSessionEnsure(connectionString);
        });

        // An attempt that ended without a session and with an error failed;
        // the mark says so until the next attempt or a disconnect.
        _connectionFailed = !IsConnected && HasError;
        PublishConnectionStatus();
        if (IsConnected)
        {
            BeginSqlLanguageInitialization();

            // A panel born pointing at one object opens straight onto it —
            // "open in new tab/panel" means that object, not the overview.
            if (_pendingInitialObject is { } target)
            {
                _pendingInitialObject = null;
                if (_allTables.FirstOrDefault(table => table.Descriptor.Id == target)
                    is { } table)
                {
                    await PreviewTableAsync(table);
                    return;
                }
            }

            // A connected database is itself the initial selection. This
            // avoids the contradictory startup state where the database was
            // highlighted in the sidebar but table perspectives were active.
            ShowDatabaseOverview();
        }
    }

    public async Task RunQueryAsync()
    {
        if (HasPendingChanges)
        {
            ErrorMessage = DatabaseText.PendingChangesBeforeRunningSql;
            return;
        }

        if (string.IsNullOrWhiteSpace(QueryText))
        {
            ErrorMessage = DatabaseText.EnterStatement;
            return;
        }

        await ExecuteQueryAsync(QueryText);
    }

    public async Task PreviewTableAsync(DatabaseTableItemViewModel table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (IsBusy)
        {
            return;
        }

        if (HasPendingChanges)
        {
            ErrorMessage ??= DatabaseText.PendingChangesBeforeOpeningObject;
            return;
        }

        var preview = _client.BuildTablePreviewQuery(
            SelectedDriver.Id,
            table.Descriptor.Id,
            PreviewRows);
        SetSelectedObjectItem(table);
        _selectedObjectDetails = null;
        _queryProvenanceCandidate = null;
        _tableQuery = DatabaseTableQuery.FirstPage(PreviewRows);
        _resultSource = DatabaseResultSource.None;
        _rawQuerySql = null;
        _rawQueryColumns = [];
        _rawQueryCanBrowse = false;
        ResultRows = [];
        ResultColumns = [];
        SelectRow(null);
        QueryText = preview;
        SelectedMode = DatabaseWorkspaceMode.Data;
        OnPropertyChanged(nameof(SelectedObject));
        OnPropertyChanged(nameof(HasSelectedObject));
        OnPropertyChanged(nameof(SelectedObjectName));
        OnPropertyChanged(nameof(ObjectPickerLabel));
        PublishTableCapabilities();
        await LoadSelectedTableAsync(loadDetails: true);
    }

    public void SetMode(DatabaseWorkspaceMode mode)
    {
        SelectedMode = mode == DatabaseWorkspaceMode.Data || SelectedObject is not null
            ? mode
            : DatabaseWorkspaceMode.Data;
    }

    public async Task ApplyFilterAsync()
    {
        if (IsBusy || !CanDiscardCurrentPage())
        {
            return;
        }

        if (FilterRows.All(row => !row.IsComplete))
        {
            ErrorMessage = DatabaseText.ChooseFilterColumnAndOperator;
            return;
        }

        var conditions = new List<DatabaseFilterCondition>();
        foreach (var row in FilterRows)
        {
            if (!row.IsIncluded || !row.IsComplete)
            {
                continue;
            }

            if (!TryParseFilterValue(
                    row.Value,
                    row.Column!.ValueKind,
                    row.Operator!.Operator,
                    out var value,
                    out var validationError))
            {
                ErrorMessage = $"{row.Column.Name}: {validationError}";
                return;
            }

            conditions.Add(new DatabaseFilterCondition(
                row.Column.Name,
                row.Operator.Operator,
                value));
        }

        // Every row unchecked is a deliberate "none of these": the query runs
        // unfiltered rather than refusing.
        var query = new DatabaseTableQuery(
            conditions,
            _tableQuery.Sorts,
            Offset: 0,
            Limit: _tableQuery.Limit);
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    /// <summary>
    /// Operators valid for the selected cell's semantic type. NULL has its own
    /// two predicates; presenting comparisons against a fake text token would
    /// change its database meaning.
    /// </summary>
    public IReadOnlyList<DatabaseFilterOperatorViewModel> GetQuickFilterOperators(int ordinal)
    {
        var cell = GetSelectedCell(ordinal);
        if (cell is null || cell.IsDefault)
        {
            return [];
        }

        return cell.IsNull
            ? [.. AllFilterOperators.Where(option => option.Operator is
                DatabaseFilterOperator.IsNull or DatabaseFilterOperator.IsNotNull)]
            : FilterOperatorsFor(cell.Column.ValueKind, includeListOperators: true);
    }

    public async Task ApplyQuickFilterAsync(
        int ordinal,
        DatabaseFilterOperator filterOperator)
    {
        if (IsBusy || !CanDiscardCurrentPage())
        {
            return;
        }

        var cell = GetSelectedCell(ordinal);
        if (cell is null
            || ordinal >= ResultColumns.Count)
        {
            return;
        }

        var option = GetQuickFilterOperators(ordinal).FirstOrDefault(candidate =>
            candidate.Operator == filterOperator);
        if (option is null)
        {
            ErrorMessage = DatabaseText.QuickFilterUnavailable(
                AllFilterOperators.First(candidate => candidate.Operator == filterOperator).Label,
                cell.Column.Name);
            return;
        }

        var filterColumn = FilterColumns.FirstOrDefault(column =>
            string.Equals(column.Name, cell.Column.Name, StringComparison.Ordinal));
        if (filterColumn is null)
        {
            ErrorMessage = DatabaseText.FilterColumnGone(cell.Column.Name);
            return;
        }

        object? value = filterOperator switch
        {
            DatabaseFilterOperator.IsNull or DatabaseFilterOperator.IsNotNull => null,
            DatabaseFilterOperator.In or DatabaseFilterOperator.NotIn =>
                new object?[] { cell.RawValue },
            _ => cell.RawValue,
        };
        if (value is null
            && filterOperator is not (DatabaseFilterOperator.IsNull
                or DatabaseFilterOperator.IsNotNull))
        {
            ErrorMessage = DatabaseText.QuickFilterNoValue(cell.Column.Name);
            return;
        }

        // A quick filter replaces the whole stack: it is "show me rows like
        // this cell", not another condition on top of the current ones.
        FilterRows.Clear();
        var quickRow = CreateFilterRow();
        quickRow.Column = filterColumn;
        quickRow.Operator = option;
        quickRow.Value = cell.IsNull
            ? string.Empty
            : filterOperator is DatabaseFilterOperator.In or DatabaseFilterOperator.NotIn
                ? QuoteCsvField(cell.EditText)
                : cell.EditText;
        FilterRows.Add(quickRow);
        RaisePrimaryFilterChanged();
        var query = new DatabaseTableQuery(
            [new DatabaseFilterCondition(cell.Column.Name, filterOperator, value)],
            _tableQuery.Sorts,
            Offset: 0,
            Limit: _tableQuery.Limit);
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    public async Task ClearFilterAsync()
    {
        if (IsBusy || !CanDiscardCurrentPage())
        {
            return;
        }

        FilterRows.Clear();
        FilterRows.Add(CreateFilterRow());
        RaisePrimaryFilterChanged();
        var query = new DatabaseTableQuery([], _tableQuery.Sorts, 0, _tableQuery.Limit);
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    public async Task ToggleTableSortAsync(string columnName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        if (!CanSortTable
            || ResultColumns.All(column =>
                !string.Equals(column.Name, columnName, StringComparison.Ordinal)))
        {
            return;
        }

        var current = _tableQuery.Sorts.Count == 1
            && string.Equals(
                _tableQuery.Sorts[0].ColumnName,
                columnName,
                StringComparison.Ordinal)
                ? _tableQuery.Sorts[0]
                : null;
        var query = _tableQuery with
        {
            Sorts = [new DatabaseSort(columnName, current is { Descending: false })],
            Offset = 0,
        };
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    public async Task ApplyPageLimitAsync()
    {
        if (!CanChangePageLimit)
        {
            return;
        }

        if (!int.TryParse(
                PageLimitText,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var limit)
            || limit is < 1 or > MaximumPageRows)
        {
            ErrorMessage = DatabaseText.PageSizeOutOfRange(MaximumPageRows.ToString(CultureInfo.InvariantCulture));
            return;
        }

        if (limit == _tableQuery.Limit)
        {
            PageLimitText = limit.ToString(CultureInfo.InvariantCulture);
            ErrorMessage = null;
            return;
        }

        var query = _tableQuery with { Offset = 0, Limit = limit };
        await LoadResultQueryAsync(query, loadDetails: false);
        if (_tableQuery.Limit != limit)
        {
            PageLimitText = _tableQuery.Limit.ToString(CultureInfo.InvariantCulture);
        }
    }

    public async Task NextPageAsync()
    {
        if (IsBusy || !CanDiscardCurrentPage() || !CanGoToNextPage)
        {
            return;
        }

        var query = _tableQuery with { Offset = _tableQuery.Offset + _tableQuery.Limit };
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    public async Task PreviousPageAsync()
    {
        if (IsBusy || !CanDiscardCurrentPage() || !CanGoToPreviousPage)
        {
            return;
        }

        var query = _tableQuery with
        {
            Offset = Math.Max(0, _tableQuery.Offset - _tableQuery.Limit),
        };
        await LoadResultQueryAsync(query, loadDetails: false);
    }

    /// <summary>Re-reads the current structured page or successful result query.</summary>
    public async Task RefreshTableAsync()
    {
        if (IsBusy || !CanDiscardCurrentPage() || !CanRefreshTable)
        {
            return;
        }

        await LoadResultQueryAsync(_tableQuery, loadDetails: true);
    }

    public void AddRow()
    {
        if (!CanMutateRows || ResultColumns.Count == 0)
        {
            return;
        }

        var row = CreateNewRow(
            ResultRows.Select(candidate => candidate.Number).DefaultIfEmpty().Max() + 1);
        ObserveRow(row);
        ResultRows = [.. ResultRows, row];
        SelectRow(row);
        PublishPendingChanges();
    }

    public void DuplicateSelectedRow()
    {
        if (!CanDuplicateSelectedRow || SelectedRow is not { } source)
        {
            return;
        }

        var number = ResultRows.Select(candidate => candidate.Number).DefaultIfEmpty().Max() + 1;
        var duplicate = source.DuplicateAsNew(number);
        ObserveRow(duplicate);
        ResultRows = [.. ResultRows, duplicate];
        SelectRow(duplicate);
        PublishPendingChanges();
    }

    /// <summary>
    /// Stages a complete CSV document only after every header and value has
    /// validated. A malformed later row therefore cannot leave earlier rows dirty.
    /// </summary>
    public bool ImportCsv(string text)
    {
        if (!CanMutateRows || ResultColumns.Count == 0)
        {
            ErrorMessage = ReadOnlyReason ?? DatabaseText.ImportBusy;
            return false;
        }

        DatabaseGridCsvDocument document;
        try
        {
            document = DatabaseGridCsv.Parse(
                text,
                Math.Min(ResultColumns.Count, DatabaseGridCsv.MaximumColumns));
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
        {
            ErrorMessage = FailureReason.Refusal(
                "database.csv.parse.refused",
                exception,
                DatabaseText.CsvReadFailed);
            return false;
        }

        if (document.Rows.Count == 0)
        {
            ErrorMessage = DatabaseText.CsvNoRows;
            return false;
        }

        try
        {
            DatabaseGridCsv.ValidateStagingSize(
                document.Rows.Count,
                ResultColumns.Count);
        }
        catch (InvalidDataException exception)
        {
            ErrorMessage = FailureReason.Refusal(
                "database.csv.size.refused",
                exception,
                DatabaseText.CsvTooLargeToStage);
            return false;
        }

        var columnsByName = ResultColumns
            .Select((column, ordinal) => (column, ordinal))
            .ToDictionary(item => item.column.Name, item => item, StringComparer.Ordinal);
        var importedColumns = new (DatabaseResultColumnViewModel Column, int Ordinal)[
            document.Headers.Count];
        for (var index = 0; index < document.Headers.Count; index++)
        {
            var header = document.Headers[index];
            if (!columnsByName.TryGetValue(header, out var match))
            {
                ErrorMessage = DatabaseText.CsvUnknownColumn(DatabaseGridCsv.DescribeHeader(header));
                return false;
            }

            if (match.column.Descriptor.IsReadOnly || match.column.Descriptor.IsIdentity)
            {
                ErrorMessage = DatabaseText.CsvGeneratedColumn(DatabaseGridCsv.DescribeHeader(header));
                return false;
            }

            importedColumns[index] = (match.column, match.ordinal);
        }

        var firstNumber = ResultRows.Select(row => row.Number).DefaultIfEmpty().Max() + 1;
        var staged = new List<DatabaseResultRowViewModel>(document.Rows.Count);
        for (var rowIndex = 0; rowIndex < document.Rows.Count; rowIndex++)
        {
            var row = CreateNewRow(firstNumber + rowIndex);
            for (var columnIndex = 0; columnIndex < importedColumns.Length; columnIndex++)
            {
                var imported = importedColumns[columnIndex];
                var cell = row.Cells[imported.Ordinal];
                if (!cell.CanSetText)
                {
                    ErrorMessage = DatabaseText.CsvColumnNotText(imported.Column.Name);
                    return false;
                }

                var importedText = document.Rows[rowIndex][columnIndex];
                if (!TryValidateProviderTextValue(cell, importedText, out var cellProviderError))
                {
                    ErrorMessage = DatabaseText.CsvRowError(rowIndex + 2, cellProviderError ?? string.Empty);
                    return false;
                }

                cell.SetText(importedText);
            }

            if (!TryValidateProviderTextCells(
                    row.Cells.Where(cell => !cell.Column.IsReadOnly),
                    out var rowProviderError))
            {
                ErrorMessage = DatabaseText.CsvRowError(rowIndex + 2, rowProviderError ?? string.Empty);
                return false;
            }

            if (!row.IsValid)
            {
                var error = row.Cells.First(cell => !cell.IsValid).ValidationError;
                ErrorMessage = DatabaseText.CsvRowError(rowIndex + 2, error ?? string.Empty);
                return false;
            }

            staged.Add(row);
        }

        foreach (var row in staged)
        {
            ObserveRow(row);
        }

        ResultRows = [.. ResultRows, .. staged];
        SelectRow(staged[^1]);
        ErrorMessage = null;
        PublishPendingChanges();
        return true;
    }

    /// <summary>
    /// Stages the deletion of every selected row: one press for one row or
    /// for a Shift-selected run of them.
    /// </summary>
    public void DeleteSelectedRow()
    {
        if (!CanDeleteSelectedRow || SelectedRow is not { } row)
        {
            return;
        }

        var doomed = _selectedRows.Count > 0
            ? _selectedRows.ToHashSet(ReferenceEqualityComparer.Instance)
            : [row];
        doomed.Add(row);
        foreach (var candidate in ResultRows.Where(doomed.Contains))
        {
            if (!candidate.IsNew)
            {
                _deletedRows.Add(candidate);
            }
        }

        ResultRows = [.. ResultRows.Where(candidate => !doomed.Contains(candidate))];
        SelectRow(null);
        PublishPendingChanges();
    }

    public void SetSelectedCellNull(int ordinal)
    {
        var cell = GetSelectedCell(ordinal);
        if (CanMutateRows && cell?.CanSetNull == true)
        {
            cell.SetNull();
            RefreshSelectedRowFields();
            PublishPendingChanges();
        }
    }

    public void SetSelectedCellDefault(int ordinal)
    {
        var cell = GetSelectedCell(ordinal);
        if (CanMutateRows
            && SelectedRow is { IsNew: true }
            && cell?.CanSetDefault == true)
        {
            cell.SetDefault();
            RefreshSelectedRowFields();
            PublishPendingChanges();
        }
    }

    public bool CanSetSelectedCellEmpty(int ordinal) => CanMutateRows
        && !string.Equals(SelectedDriver.Id, "oracle", StringComparison.Ordinal)
        && GetSelectedCell(ordinal)?.CanSetEmpty == true;

    public void SetSelectedCellEmpty(int ordinal)
    {
        var cell = GetSelectedCell(ordinal);
        if (!CanMutateRows || cell?.CanSetEmpty != true)
        {
            return;
        }

        SetSelectedCellText(ordinal, string.Empty);
    }

    public void SetSelectedCellText(int ordinal, string text)
    {
        var cell = GetSelectedCell(ordinal);
        if (!CanMutateRows || cell?.CanSetText != true)
        {
            return;
        }

        var normalized = text ?? string.Empty;
        if (!TryValidateProviderTextValue(cell, normalized, out var providerError))
        {
            ErrorMessage = providerError;
            return;
        }

        cell.SetText(normalized);
        RefreshSelectedRowFields();
        PublishPendingChanges();
    }

    public void SetSelectedCellBinary(int ordinal, ReadOnlyMemory<byte> value)
    {
        var cell = GetSelectedCell(ordinal);
        if (!CanMutateRows || cell?.CanSetBinary != true)
        {
            return;
        }

        cell.SetBinary(value);
        RefreshSelectedRowFields();
        PublishPendingChanges();
    }

    public void ReportInteractionError(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ErrorMessage = message;
    }

    public async Task RevertChangesAsync()
    {
        if (CanRevertChanges)
        {
            await LoadResultQueryAsync(_tableQuery, loadDetails: false);
        }
    }

    public async Task SaveChangesAsync()
    {
        if (!CanSaveChanges || SelectedObject is null)
        {
            return;
        }

        if (!TryValidatePendingChangesForProvider(out var providerError))
        {
            ErrorMessage = providerError;
            return;
        }

        await RunGuardedAsync(DatabaseOperation.SaveChanges, async cancellationToken =>
        {
            var selectedObject = SelectedObject;
            if (selectedObject is null)
            {
                return;
            }

            var inserts = ResultRows.Where(row => row.IsNew).Select(row => row.BuildInsert()).ToArray();
            var updates = ResultRows
                .Where(row => !row.IsNew && row.IsDirty)
                .Select(row => row.BuildUpdate())
                .ToArray();
            var deletes = _deletedRows.Select(row => row.BuildDelete()).ToArray();
            var result = await _client.ApplyTableChangesAsync(
                SelectedDriver.Id,
                await ResolveEffectiveConnectionStringAsync(cancellationToken),
                _tunnelConnection,
                selectedObject.Descriptor,
                new DatabaseTableChanges(inserts, updates, deletes),
                cancellationToken);
            if (result.HasConflict)
            {
                ErrorMessage = result.Message
                    ?? DatabaseText.SaveConflict;
                return;
            }

            AcceptCommittedChanges();
            ResultSummary = DatabaseText.SavedChanges(result.TotalAffected);
            try
            {
                await ReloadResultsWithinOperationAsync(cancellationToken);
            }
            catch (Exception exception) when (IsRecoverableDatabaseException(exception))
            {
                // The commit stands; only the refresh after it failed.
                ErrorMessage = DatabaseErrorText.Describe(DatabaseOperation.ReloadAfterSave, exception);
            }
        });
    }

    private bool TryValidatePendingChangesForProvider(out string? error)
    {
        foreach (var row in ResultRows.Where(row => row.IsDirty))
        {
            var cells = row.IsNew
                ? row.Cells.Where(cell => !cell.Column.IsReadOnly)
                : row.Cells.Where(cell => cell.IsDirty && !cell.Column.IsReadOnly);
            if (!TryValidateProviderTextCells(cells, out error))
            {
                return false;
            }
        }

        error = null;
        return true;
    }

    private bool TryValidateProviderTextCells(
        IEnumerable<DatabaseResultCellViewModel> cells,
        out string? error)
    {
        foreach (var cell in cells)
        {
            if (cell.State == DatabaseEditValueState.Value
                && cell.RawValue is string text
                && !TryValidateProviderTextValue(cell, text, out error))
            {
                return false;
            }
        }

        error = null;
        return true;
    }

    private bool TryValidateProviderTextValue(
        DatabaseResultCellViewModel cell,
        string text,
        out string? error)
    {
        if (text.Length == 0
            && cell.Column.ValueKind == DatabaseValueKind.Text
            && string.Equals(SelectedDriver.Id, "oracle", StringComparison.Ordinal))
        {
            error = DatabaseText.OracleEmptyText(cell.Column.Name);
            return false;
        }

        error = null;
        return true;
    }

    public override void Dispose()
    {
        // Both the closing tab and the disposing window sweep panels, so a
        // second call must be a no-op.
        if (!_disposed)
        {
            _disposed = true;
            RetainResultContent(null);
            ResetDatabaseDiagram();
            _hostedSession?.Dispose();
            _tableLoadCancellation?.Cancel();
            _tableLoadCancellation?.Dispose();
            ResetSqlLanguageSession();
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose();
    }

    private async Task InitializeHostedSessionAsync()
    {
        try
        {
            await Initialization.ConfigureAwait(true);
            if (_disposed || !IsConnected || _hostedSession?.IsLinked == true)
            {
                return;
            }

            var connectionString =
                await ResolveEffectiveConnectionStringAsync(_lifetime.Token)
                    .ConfigureAwait(true);
            await EnsureHostedSessionAsync(connectionString, _lifetime.Token)
                .ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch
        {
            // Hosting is an optional governed projection. Provider and secret
            // failures must not replace the direct human panel's own state.
        }
    }

    private void QueueHostedSessionEnsure(string connectionString)
    {
        if (_hostedSession is not null && _hostSessionClient is not null)
        {
            _ = EnsureHostedSessionAsync(connectionString, _lifetime.Token);
        }
    }

    private Task<bool> EnsureHostedSessionAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        var hosted = _hostedSession;
        var sessionClient = _hostSessionClient;
        if (hosted is null || sessionClient is null || _disposed)
        {
            return Task.FromResult(false);
        }

        var target = new DatabaseSessionTarget(
            SelectedDriver.Id,
            connectionString,
            _hostBindingId,
            _hostBindingRevision,
            _tunnelConnection,
            _savedConnection?.PasswordSecret);
        return hosted.EnsureAsync(
            (sessionId, context, token) =>
                sessionClient.EnsureDatabaseSessionAsync(
                    new EnsureDatabaseSessionRequest(
                        sessionId,
                        hosted.Owner,
                        Title,
                        target),
                    context,
                    token),
            cancellationToken);
    }

    private void InvalidateHostedBinding()
    {
        _hostBindingRevision = checked(_hostBindingRevision + 1);
        InvalidateHostedSession();
    }

    private void InvalidateHostedSession()
    {
        if (_hostedSession is not null)
        {
            _ = _hostedSession.InvalidateAsync();
        }
    }

    private void BeginSqlLanguageInitialization()
    {
        ResetSqlLanguageSession();
        if (_sqlLanguageService?.IsAvailable != true || !IsConnected)
        {
            SqlLanguageStatus = DatabaseText.SqlLanguageNotInstalled;
            return;
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _sqlLanguageLoadCancellation = cancellation;
        var generation = _sqlLanguageLoadGeneration;
        SqlLanguageStatus = DatabaseText.SqlLanguageLoading;
        SqlLanguageInitialization = InitializeSqlLanguageAsync(
            generation,
            cancellation.Token);
        OnPropertyChanged(nameof(SqlLanguageInitialization));
    }

    private async Task InitializeSqlLanguageAsync(
        long generation,
        CancellationToken cancellationToken)
    {
        ISqlLanguageSession? opened = null;
        try
        {
            var catalog = await _client.GetSqlCatalogAsync(
                SelectedDriver.Id,
                await ResolveEffectiveConnectionStringAsync(cancellationToken),
                _tunnelConnection,
                cancellationToken);

            opened = await _sqlLanguageService!.OpenSessionAsync(
                catalog,
                cancellationToken);
            if (generation != _sqlLanguageLoadGeneration
                || cancellationToken.IsCancellationRequested
                || !IsConnected)
            {
                var stale = opened;
                opened = null;
                await stale.DisposeAsync();
                return;
            }

            SqlLanguageSession = opened;
            opened = null;
            var coverageStatus = SqlLanguageCoverageStatus(catalog);
            SqlLanguageStatus = HasSqlLanguageSession
                ? catalog.IsPartial
                    ? DatabaseText.SqlLanguageKnowsPartial(catalog.Objects.Count, catalog.Routines.Count, catalog.Limitation ?? string.Empty, coverageStatus).TrimEnd()
                    : DatabaseText.SqlLanguageKnows(catalog.Objects.Count, catalog.Routines.Count, coverageStatus).TrimEnd()
                : SqlLanguageSession?.UnavailableReason
                    ?? DatabaseText.SqlLanguageUnavailable;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A reconnect, disconnect, or closing panel superseded this catalog.
        }
        catch (Exception exception)
        {
            if (generation == _sqlLanguageLoadGeneration
                && !cancellationToken.IsCancellationRequested
                && IsConnected)
            {
                SecretSafeDiagnostics.WriteTrace("database.sql-language.catalog.failed", exception);
                SqlLanguageStatus = DatabaseText.SqlLanguageFailed;
            }
        }
        finally
        {
            if (opened is not null)
            {
                await opened.DisposeAsync();
            }
        }
    }

    private static string SqlLanguageCoverageStatus(SqlCatalogSnapshot catalog)
    {
        if (catalog.RoutineCoverage == SqlCatalogCoverage.None
            && catalog.IntrinsicCoverage == SqlCatalogCoverage.None)
        {
            return DatabaseText.SqlCoverageNoFunctions;
        }

        if (catalog.RoutineCoverage == SqlCatalogCoverage.UserDefinedOnly
            && catalog.IntrinsicCoverage == SqlCatalogCoverage.None)
        {
            return DatabaseText.SqlCoverageUserRoutinesOnly;
        }

        if (catalog.RoutineCoverage == SqlCatalogCoverage.Partial
            || catalog.IntrinsicCoverage == SqlCatalogCoverage.Partial)
        {
            return DatabaseText.SqlCoveragePartial;
        }

        if (catalog.IntrinsicCoverage == SqlCatalogCoverage.None)
        {
            return DatabaseText.SqlCoverageNoIntrinsics;
        }

        return string.Empty;
    }

    private void ResetSqlLanguageSession()
    {
        _sqlLanguageLoadGeneration++;
        _sqlLanguageLoadCancellation?.Cancel();
        _sqlLanguageLoadCancellation?.Dispose();
        _sqlLanguageLoadCancellation = null;
        if (SqlLanguageSession is { } session)
        {
            SqlLanguageSession = null;
            _ = DisposeSqlLanguageSessionAsync(session);
        }

        SqlLanguageStatus = DatabaseText.SqlLanguageConnectFirst;
    }

    private static async Task DisposeSqlLanguageSessionAsync(ISqlLanguageSession session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch
        {
            // The optional worker may already have exited. Panel teardown must
            // remain reliable and the process service owns final cleanup.
        }
    }

    private async Task StopQueryAsync()
    {
        if (_statementCancellation is { } cancellation)
        {
            await cancellation.CancelAsync();
        }
    }

    internal async Task CountQueryAsync()
    {
        if (!CanCountQuery || _rawQuerySql is not { } source)
        {
            return;
        }

        // Count the displayed source, never an unsent edit in the SQL box.
        var query = _tableQuery;
        var columns = _rawQueryColumns;
        await RunGuardedAsync(DatabaseOperation.RunStatement, async cancellationToken =>
        {
            var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
            var count = await _client.CountQueryRowsAsync(
                SelectedDriver.Id, connectionString, _tunnelConnection, source, columns, query.Filters, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(query, _tableQuery) || !ReferenceEquals(columns, _rawQueryColumns))
            {
                return;
            }

            _totalRows = count;
            _unknownQueryTotal = false;
            OnPropertyChanged(nameof(TotalRows));
            OnPropertyChanged(nameof(TotalRowsText));
            OnPropertyChanged(nameof(PagePositionText));
        });
    }

    private static bool HasUnambiguousColumns(DatabaseQueryPage result)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return result.Columns.All(column => !string.IsNullOrWhiteSpace(column.Name) && names.Add(column.Name));
    }

    private async Task<DatabaseObjectDetails?> ResolveQueryDetailsAsync(
        DatabaseQueryPage page,
        string connectionString,
        CancellationToken cancellationToken)
    {
        var source = DatabaseQueryProvenanceResolver.FindSourceTable(
            page, _allTables.Select(table => table.Descriptor));
        if (source is null)
        {
            return null;
        }

        var details = _queryProvenanceCandidate;
        if (details?.Object != source)
        {
            try
            {
                details = await _client.GetObjectDetailsAsync(
                    SelectedDriver.Id, connectionString, _tunnelConnection, source, cancellationToken);
            }
            catch (Exception exception) when (IsRecoverableDatabaseException(exception))
            {
                // The statement already succeeded. Keep its rows read-only if
                // metadata is unavailable, without executing the SQL again.
                return null;
            }
        }

        return DatabaseQueryProvenanceResolver.ResolveExactTableProjection(page, [source], details)?.Details;
    }

    private async Task ExecuteQueryAsync(string sql) =>
        await RunGuardedAsync(DatabaseOperation.RunStatement, async cancellationToken =>
        {
            var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
            var canBrowse = IsBrowsableResultQuery(sql);
            using var page = !canBrowse || _allTables.Count == 0
                ? await _client.QueryAsync(
                    SelectedDriver.Id,
                    connectionString,
                    _tunnelConnection,
                    sql,
                    MaxRows,
                    cancellationToken)
                : await _client.QueryWithProvenanceAsync(
                    SelectedDriver.Id,
                    connectionString,
                    _tunnelConnection,
                    sql,
                    MaxRows,
                    cancellationToken);
            // The grid uses ordinals, but sorting, filtering and edits use names.
            canBrowse = canBrowse && HasUnambiguousColumns(page);
            var details = canBrowse && !cancellationToken.IsCancellationRequested
                ? await ResolveQueryDetailsAsync(page, connectionString, cancellationToken)
                : null;
            // A Stop racing a confirmed response must not hide a committed
            // statement or suppress schema invalidation.
            if (_lifetime.IsCancellationRequested)
            {
                return;
            }

            var query = DatabaseTableQuery.FirstPage(MaxRows);
            ApplyRawQueryPage(
                new DatabaseTablePage(
                    page,
                    0,
                    MaxRows,
                    page.Truncated,
                    page.Truncated ? 0 : page.ValueRows.Count),
                details,
                sql,
                query,
                canBrowse);
            // Re-reading every table after ordinary DML makes editor
            // intelligence disappear precisely while the user is iterating.
            // Invalidate schema-derived features for explicit DDL/catalog
            // statements; unusual provider-specific mutations can still be
            // picked up by reconnecting.
            if (MayChangeDatabaseSchema(sql))
            {
                ResetDatabaseDiagram();
                BeginSqlLanguageInitialization();
            }
        });

    private async Task LoadResultQueryAsync(
        DatabaseTableQuery query,
        bool loadDetails)
    {
        if (_resultSource == DatabaseResultSource.RawQuery)
        {
            await LoadRawQueryAsync(query);
            return;
        }

        await LoadSelectedTableAsync(loadDetails, query);
    }

    private async Task LoadRawQueryAsync(DatabaseTableQuery requestedQuery)
    {
        if (!_rawQueryCanBrowse
            || _rawQuerySql is null
            || _rawQueryColumns.Count == 0
            || _lifetime.IsCancellationRequested)
        {
            return;
        }

        var generation = Interlocked.Increment(ref _tableLoadGeneration);
        var previous = _tableLoadCancellation;
        var loadCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _tableLoadCancellation = loadCancellation;
        previous?.Cancel();
        previous?.Dispose();
        var cancellationToken = loadCancellation.Token;
        IsBusy = true;
        ErrorMessage = null;
        OnPropertyChanged(nameof(StatusText));
        try
        {
            var page = await ReadRawQueryPageAsync(requestedQuery, cancellationToken);
            using var pageContent = page.Result;
            if (generation == _tableLoadGeneration && !cancellationToken.IsCancellationRequested)
            {
                ApplyRawQueryPage(page, _selectedObjectDetails, _rawQuerySql, requestedQuery);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (IsRecoverableDatabaseException(exception))
        {
            if (generation == _tableLoadGeneration)
            {
                ErrorMessage = DatabaseErrorText.Describe(DatabaseOperation.LoadRows, exception);
            }
        }
        finally
        {
            if (generation == _tableLoadGeneration)
            {
                IsBusy = false;
                OnPropertyChanged(nameof(StatusText));
                if (ReferenceEquals(_tableLoadCancellation, loadCancellation))
                {
                    _tableLoadCancellation = null;
                    loadCancellation.Dispose();
                }
            }
        }
    }

    private async Task LoadSelectedTableAsync(
        bool loadDetails,
        DatabaseTableQuery? requestedQuery = null)
    {
        var selectedObject = SelectedObject;
        if (selectedObject is null || _lifetime.IsCancellationRequested)
        {
            return;
        }

        var generation = Interlocked.Increment(ref _tableLoadGeneration);
        var previous = _tableLoadCancellation;
        var loadCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _tableLoadCancellation = loadCancellation;
        previous?.Cancel();
        previous?.Dispose();
        var cancellationToken = loadCancellation.Token;
        requestedQuery ??= _tableQuery;
        IsBusy = true;
        ErrorMessage = null;
        OnPropertyChanged(nameof(StatusText));
        try
        {
            var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
            var details = loadDetails || _selectedObjectDetails is null
                ? await _client.GetObjectDetailsAsync(
                    SelectedDriver.Id,
                    connectionString,
                    _tunnelConnection,
                    selectedObject.Descriptor,
                    cancellationToken)
                : _selectedObjectDetails;
            var page = await _client.ReadTableAsync(
                SelectedDriver.Id,
                connectionString,
                _tunnelConnection,
                selectedObject.Descriptor,
                requestedQuery,
                cancellationToken);
            using var pageContent = page.Result;
            if (generation == _tableLoadGeneration && !cancellationToken.IsCancellationRequested)
            {
                ApplyTablePage(details, page, requestedQuery);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (IsRecoverableDatabaseException(exception))
        {
            if (generation == _tableLoadGeneration)
            {
                ErrorMessage = DatabaseErrorText.Describe(DatabaseOperation.LoadRows, exception);
            }
        }
        finally
        {
            if (generation == _tableLoadGeneration)
            {
                IsBusy = false;
                OnPropertyChanged(nameof(StatusText));
                if (ReferenceEquals(_tableLoadCancellation, loadCancellation))
                {
                    _tableLoadCancellation = null;
                    loadCancellation.Dispose();
                }
            }
        }
    }

    private async Task ReloadResultsWithinOperationAsync(CancellationToken cancellationToken)
    {
        if (_resultSource == DatabaseResultSource.RawQuery)
        {
            if (_rawQuerySql is null || _rawQueryColumns.Count == 0)
            {
                return;
            }

            var rawPage = await ReadRawQueryPageAsync(_tableQuery, cancellationToken);
            using var pageContent = rawPage.Result;
            cancellationToken.ThrowIfCancellationRequested();
            ApplyRawQueryPage(rawPage, _selectedObjectDetails, _rawQuerySql, _tableQuery);
            return;
        }

        var selectedObject = SelectedObject;
        if (selectedObject is null)
        {
            return;
        }

        var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
        var details = _selectedObjectDetails
            ?? await _client.GetObjectDetailsAsync(
                SelectedDriver.Id,
                connectionString,
                _tunnelConnection,
                selectedObject.Descriptor,
                cancellationToken);
        var page = await _client.ReadTableAsync(
            SelectedDriver.Id,
            connectionString,
            _tunnelConnection,
            selectedObject.Descriptor,
            _tableQuery,
            cancellationToken);
        using var resultContent = page.Result;
        cancellationToken.ThrowIfCancellationRequested();
        ApplyTablePage(details, page, _tableQuery);
    }

    private async Task<DatabaseTablePage> ReadRawQueryPageAsync(
        DatabaseTableQuery query,
        CancellationToken cancellationToken)
    {
        var sourceSql = _rawQuerySql
            ?? throw new InvalidOperationException("The result query is no longer available.");
        var connectionString = await ResolveEffectiveConnectionStringAsync(cancellationToken);
        if (query.Offset == 0 && query.Filters.Count == 0 && query.Sorts.Count == 0)
        {
            var result = await _client.QueryAsync(
                SelectedDriver.Id,
                connectionString,
                _tunnelConnection,
                sourceSql,
                query.Limit,
                cancellationToken);
            try
            {
                return new DatabaseTablePage(
                    PreserveRawQueryColumnContext(result),
                    0,
                    query.Limit,
                    result.Truncated,
                    result.Truncated ? 0 : result.ValueRows.Count);
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        var page = await _client.ReadQueryAsync(
            SelectedDriver.Id,
            connectionString,
            _tunnelConnection,
            sourceSql,
            _rawQueryColumns,
            query with { SkipQueryCounts = true },
            cancellationToken);
        return page with { Result = PreserveRawQueryColumnContext(page.Result) };
    }

    private DatabaseQueryPage PreserveRawQueryColumnContext(DatabaseQueryPage result)
    {
        if (result.Columns.Count != _rawQueryColumns.Count)
        {
            return result;
        }

        var columns = result.Columns
            .Select((column, ordinal) =>
            {
                var source = _rawQueryColumns[ordinal];
                return string.Equals(column.Name, source.Name, StringComparison.Ordinal)
                    ? source with
                    {
                        DataTypeName = column.DataTypeName,
                        ValueKind = column.ValueKind,
                        ClrTypeName = column.ClrTypeName,
                        // This SELECT was already proven as the exact table
                        // projection. Some providers describe an ordinary
                        // ORDER BY/LIMIT execution as read-only even though
                        // its catalog-backed source remains writable. Row
                        // materialization is still revalidated below, so an
                        // unsafe provider-owned value continues to fail closed.
                        IsReadOnly = source.IsReadOnly,
                    }
                    : column;
            })
            .ToArray();
        return result with { Columns = columns };
    }

    private void ApplyRawQueryPage(
        DatabaseTablePage page,
        DatabaseObjectDetails? details,
        string sourceSql,
        DatabaseTableQuery requestedQuery,
        bool? canBrowse = null)
    {
        var result = page.Result;
        var isNewSource = !string.Equals(_rawQuerySql, sourceSql, StringComparison.Ordinal);
        if (canBrowse is null && !HasUnambiguousColumns(result))
        {
            details = null;
            _rawQueryCanBrowse = false;
        }
        var isExplicitSourceExecution = canBrowse is not null;
        _rawQuerySql = sourceSql;
        _rawQueryCanBrowse = canBrowse ?? _rawQueryCanBrowse;
        if (isNewSource || isExplicitSourceExecution || _rawQueryColumns.Count == 0)
        {
            _rawQueryColumns = [.. result.Columns];
        }

        if (result.Columns.Count == 0)
        {
            ClearSelectedObject();
            var elapsed = result.Elapsed.TotalMilliseconds
                .ToString("0", CultureInfo.InvariantCulture);
            ResultSummary = DatabaseText.RowsAffectedSummary(result.RowsAffected, elapsed);
            return;
        }

        if (details is not null)
        {
            SetSelectedObjectItem(_allTables
                .FirstOrDefault(table => table.Descriptor == details.Object)
                ?? new DatabaseTableItemViewModel(details.Object));
            OnPropertyChanged(nameof(SelectedObject));
            OnPropertyChanged(nameof(HasSelectedObject));
            OnPropertyChanged(nameof(SelectedObjectName));
            OnPropertyChanged(nameof(ObjectPickerLabel));
            ApplyTablePage(
                details,
                page,
                requestedQuery,
                DatabaseResultSource.RawQuery);
            if (isNewSource || isExplicitSourceExecution)
            {
                _rawQueryColumns = [.. ResultColumns.Select(column => column.Descriptor)];
            }
            return;
        }

        SetSelectedObjectItem(null);
        _selectedObjectDetails = null;
        RetainResultContent(result.ContentStore);
        StructureColumns = [];
        Indexes = [];
        _deletedRows.Clear();
        SelectRow(null);
        _resultSource = DatabaseResultSource.RawQuery;
        ApplyPagerState(page, requestedQuery);
        var selectedFilterColumnName = FilterColumn?.Name;
        var selectedFilterOperator = FilterOperator?.Operator;
        FilterColumns = [.. result.Columns
            .Select((column, ordinal) => new DatabaseFilterColumnViewModel(
                new DatabaseColumnSchema(
                    column.Name,
                    ordinal,
                    column.DataTypeName,
                    column.ValueKind,
                    column.ClrTypeName,
                    column.IsNullable,
                    IsPrimaryKey: column.IsKey,
                    IsIdentity: column.IsIdentity,
                    IsReadOnly: true,
                    DefaultExpression: column.DefaultExpression)))];
        FilterColumn = FilterColumns.FirstOrDefault(column =>
                string.Equals(column.Name, selectedFilterColumnName, StringComparison.Ordinal))
            ?? FilterColumns.FirstOrDefault();
        FilterOperator = FilterOperators.FirstOrDefault(option =>
                option.Operator == selectedFilterOperator)
            ?? FilterOperators.FirstOrDefault();

        var widths = ComputeColumnWidths(result);
        var nextColumns = result.Columns
            .Select((column, index) => new DatabaseResultColumnViewModel(
                column,
                widths[index],
                canEdit: false,
                SortDirectionFor(column.Name, requestedQuery)))
            .ToArray();
        // Detach realized rows only when the cell-template shape changes.
        // Same-shape filters/sorts can update their header state in place;
        // clearing and rebuilding a live DataGrid for every page causes
        // re-entrant layout with synchronously completing file providers.
        if (!HasCompatibleResultColumnShape(nextColumns))
        {
            ResultRows = [];
        }

        ResultColumns = nextColumns;
        ResultRows = [.. result.ValueRows
            .Select((row, index) => new DatabaseResultRowViewModel(
                page.Offset + index + 1,
                row,
                result.Columns,
                widths,
                canEdit: false))];
        var elapsedText = result.Elapsed.TotalMilliseconds
            .ToString("0", CultureInfo.InvariantCulture);
        ResultSummary = result.Truncated
            ? DatabaseText.QueryTruncatedSummary(result.ValueRows.Count, elapsedText)
            : DatabaseText.QuerySummary(result.ValueRows.Count, elapsedText);
        SelectedMode = DatabaseWorkspaceMode.Data;
        OnPropertyChanged(nameof(SelectedObject));
        OnPropertyChanged(nameof(HasSelectedObject));
        OnPropertyChanged(nameof(SelectedObjectName));
        OnPropertyChanged(nameof(ObjectPickerLabel));
        OnPropertyChanged(nameof(HasPreviousPage));
        OnPropertyChanged(nameof(HasNextPage));
        PublishTableCapabilities();
        PublishPendingChanges();
    }

    private void ApplyTablePage(
        DatabaseObjectDetails details,
        DatabaseTablePage page,
        DatabaseTableQuery requestedQuery,
        DatabaseResultSource resultSource = DatabaseResultSource.StructuredTable)
    {
        var result = page.Result;
        RetainResultContent(result.ContentStore);
        var valueRows = result.ValueRows;
        var normalizedColumns = details.Columns.Select(column =>
        {
            var materializedOrdinal = FindColumnOrdinal(result.Columns, column.Name);
            var materialized = materializedOrdinal >= 0
                ? result.Columns[materializedOrdinal]
                : null;
            if (materializedOrdinal >= 0 && HasDisplayOnlyValue(valueRows, materializedOrdinal))
            {
                // A provider-owned value that could not be detached safely is a
                // stronger signal than catalog metadata. Never turn its bounded
                // display text back into an editable/provider-bound value.
                return column with
                {
                    ValueKind = DatabaseValueKind.Other,
                    IsReadOnly = true,
                };
            }

            return column.ValueKind == DatabaseValueKind.Other
                && materialized is { ValueKind: not DatabaseValueKind.Other }
                    ? column with
                    {
                        ValueKind = materialized.ValueKind,
                        ClrTypeName = materialized.ClrTypeName ?? column.ClrTypeName,
                    }
                    : column;
        }).ToArray();
        var hasDisplayOnlyKey = normalizedColumns.Any(column =>
            column.IsPrimaryKey && column.ValueKind == DatabaseValueKind.Other);
        var disableForDisplayOnlyKey = details.CanEdit && hasDisplayOnlyKey;
        details = details with
        {
            Columns = normalizedColumns,
            CanEdit = details.CanEdit && !hasDisplayOnlyKey,
            ReadOnlyReason = disableForDisplayOnlyKey
                ? DatabaseText.ReadOnlyDisplayOnlyKey
                : details.ReadOnlyReason,
        };
        var effectiveColumns = result.Columns.Select((column, ordinal) =>
        {
            var metadata = details.Columns.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, column.Name, StringComparison.Ordinal));
            if (HasDisplayOnlyValue(valueRows, ordinal))
            {
                return column with
                {
                    ValueKind = DatabaseValueKind.Other,
                    IsReadOnly = true,
                };
            }

            return metadata is null
                ? column
                : column with
                {
                    ValueKind = metadata.ValueKind == DatabaseValueKind.Other
                        ? column.ValueKind
                        : metadata.ValueKind,
                    ClrTypeName = column.ClrTypeName ?? metadata.ClrTypeName,
                    IsNullable = metadata.IsNullable,
                    IsKey = metadata.IsPrimaryKey,
                    IsIdentity = metadata.IsIdentity,
                    IsReadOnly = column.IsReadOnly || !metadata.CanEdit,
                    BaseColumnName = metadata.Name,
                    DefaultExpression = metadata.DefaultExpression,
                };
        }).ToArray();
        result = result with { Columns = effectiveColumns };
        _selectedObjectDetails = details;
        _queryProvenanceCandidate = details;
        StructureColumns = [.. details.Columns
            .OrderBy(column => column.Ordinal)
            .Select(column => new DatabaseStructureColumnViewModel(column))];
        Indexes = [.. details.Indexes.Select(index => new DatabaseIndexViewModel(index))];
        var selectedFilterColumnName = FilterColumn?.Name;
        var selectedFilterOperator = FilterOperator?.Operator;
        FilterColumns = [.. details.Columns
            .OrderBy(column => column.Ordinal)
            .Select(column => new DatabaseFilterColumnViewModel(column))];
        FilterColumn = FilterColumns.FirstOrDefault(column =>
                string.Equals(column.Name, selectedFilterColumnName, StringComparison.Ordinal))
            ?? FilterColumns.FirstOrDefault();
        FilterOperator = FilterOperators.FirstOrDefault(option =>
                option.Operator == selectedFilterOperator)
            ?? FilterOperators.FirstOrDefault();
        _resultSource = resultSource;
        ApplyPagerState(page, requestedQuery);
        if (resultSource == DatabaseResultSource.StructuredTable)
        {
            _rawQuerySql = null;
            _rawQueryColumns = [];
            _rawQueryCanBrowse = false;
        }
        _deletedRows.Clear();
        SelectRow(null);

        var widths = ComputeColumnWidths(result);
        var nextColumns = result.Columns
            .Select((column, index) => new DatabaseResultColumnViewModel(
                column,
                widths[index],
                CanEditRows,
                SortDirectionFor(column.Name, requestedQuery)))
            .ToArray();
        if (!HasCompatibleResultColumnShape(nextColumns))
        {
            ResultRows = [];
        }

        ResultColumns = nextColumns;
        var rows = valueRows
            .Select((values, index) => new DatabaseResultRowViewModel(
                page.Offset + index + 1,
                values,
                result.Columns,
                widths,
                CanEditRows))
            .ToArray();
        foreach (var row in rows)
        {
            ObserveRow(row);
        }

        ResultRows = rows;
        var elapsed = result.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
        ResultSummary = result.Truncated && !page.HasMore
            ? DatabaseText.PageTruncatedSummary(valueRows.Count, elapsed)
            : valueRows.Count == 0
                ? DatabaseText.PageEmptySummary(elapsed)
                : DatabaseText.PageSummary(page.Offset + 1, page.Offset + valueRows.Count, elapsed);
        OnPropertyChanged(nameof(HasPreviousPage));
        OnPropertyChanged(nameof(HasNextPage));
        PublishTableCapabilities();
        PublishPendingChanges();
    }

    private bool HasCompatibleResultColumnShape(
        IReadOnlyList<DatabaseResultColumnViewModel> replacements)
    {
        if (ResultColumns.Count != replacements.Count)
        {
            return false;
        }

        for (var ordinal = 0; ordinal < replacements.Count; ordinal++)
        {
            var current = ResultColumns[ordinal];
            var replacement = replacements[ordinal];
            if (!string.Equals(current.Name, replacement.Name, StringComparison.Ordinal)
                || current.ValueKind != replacement.ValueKind
                || current.IsEditable != replacement.IsEditable)
            {
                return false;
            }
        }

        return true;
    }

    private void ApplyPagerState(DatabaseTablePage page, DatabaseTableQuery requestedQuery)
    {
        _unknownQueryTotal = _resultSource == DatabaseResultSource.RawQuery
            && (page.HasMore || page.Result.Truncated || (page.Offset > 0 && page.Result.ValueRows.Count == 0));
        _shownQueryRows = page.Result.ValueRows.Count;
        _hasNextPage = page.HasMore;
        _totalRows = page.TotalRows;
        _tableQuery = requestedQuery with { Offset = page.Offset, Limit = page.Limit };
        PageLimitText = page.Limit.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(TotalRows));
        OnPropertyChanged(nameof(TotalRowsText));
        OnPropertyChanged(nameof(PagePositionText));
    }

    private static int FindColumnOrdinal(
        IReadOnlyList<DatabaseColumnDescriptor> columns,
        string name)
    {
        for (var ordinal = 0; ordinal < columns.Count; ordinal++)
        {
            if (string.Equals(columns[ordinal].Name, name, StringComparison.Ordinal))
            {
                return ordinal;
            }
        }

        return -1;
    }

    private static bool? SortDirectionFor(
        string columnName,
        DatabaseTableQuery query)
    {
        var sort = query.Sorts.Count == 1
            && string.Equals(
                query.Sorts[0].ColumnName,
                columnName,
                StringComparison.Ordinal)
                ? query.Sorts[0]
                : null;
        return sort?.Descending;
    }

    private static bool HasDisplayOnlyValue(
        IReadOnlyList<IReadOnlyList<DatabaseValue>> rows,
        int ordinal) =>
        rows.Any(row =>
            ordinal < row.Count
            && !row[ordinal].IsNull
            && row[ordinal].Kind == DatabaseValueKind.Other);

    private void ClearSelectedObject()
    {
        RetainResultContent(null);
        Interlocked.Increment(ref _tableLoadGeneration);
        var activeLoad = _tableLoadCancellation;
        _tableLoadCancellation = null;
        activeLoad?.Cancel();
        activeLoad?.Dispose();
        if (activeLoad is not null)
        {
            IsBusy = false;
            OnPropertyChanged(nameof(StatusText));
        }
        SetSelectedObjectItem(null);
        _selectedObjectDetails = null;
        _queryProvenanceCandidate = null;
        _tableQuery = DatabaseTableQuery.FirstPage(PreviewRows);
        _resultSource = DatabaseResultSource.None;
        _rawQuerySql = null;
        _rawQueryColumns = [];
        _rawQueryCanBrowse = false;
        _hasNextPage = false;
        _unknownQueryTotal = false;
        _totalRows = 0;
        PageLimitText = PreviewRows.ToString(CultureInfo.InvariantCulture);
        _deletedRows.Clear();
        StructureColumns = [];
        Indexes = [];
        FilterColumns = [];
        FilterColumn = null;
        ResultRows = [];
        ResultColumns = [];
        SelectRow(null);
        ResultSummary = string.Empty;
        SelectedMode = DatabaseWorkspaceMode.Data;
        OnPropertyChanged(nameof(SelectedObject));
        OnPropertyChanged(nameof(HasSelectedObject));
        OnPropertyChanged(nameof(SelectedObjectName));
        OnPropertyChanged(nameof(ObjectPickerLabel));
        OnPropertyChanged(nameof(HasPreviousPage));
        OnPropertyChanged(nameof(HasNextPage));
        OnPropertyChanged(nameof(TotalRows));
        OnPropertyChanged(nameof(TotalRowsText));
        OnPropertyChanged(nameof(PagePositionText));
        PublishTableCapabilities();
        PublishPendingChanges();
    }

    private void ObserveRow(DatabaseResultRowViewModel row) =>
        row.DirtyStateChanged += OnRowDirtyStateChanged;

    private void RetainResultContent(DatabaseValueContentStore? content)
    {
        // Acquire the replacement before releasing the old lease; record
        // projections may legitimately share the same result store.
        var retained = content?.Retain();
        _resultContentLease?.Dispose();
        _resultContent = content;
        _resultContentLease = retained;
    }

    internal async Task<bool> PrepareCellForEditingAsync(DatabaseResultCellViewModel cell)
    {
        if (!cell.NeedsFullTextForEditing)
        {
            return true;
        }

        var loaded = false;
        await RunGuardedAsync(DatabaseOperation.OpenValue, async cancellationToken =>
        {
            var memory = GC.GetGCMemoryInfo();
            using var process = Process.GetCurrentProcess();
            await cell.LoadFullTextForEditingAsync(EditorMemoryHeadroom(
                memory.TotalAvailableMemoryBytes, memory.MemoryLoadBytes, process.WorkingSet64), cancellationToken);
            loaded = !cell.NeedsFullTextForEditing;
        });
        return loaded;
    }

    // Samples are not reservations. System load already includes this process;
    // use the larger observation rather than count its working set twice.
    internal static long EditorMemoryHeadroom(long available, long systemLoad, long workingSet) =>
        Math.Max(0, available - Math.Max(0, Math.Max(systemLoad, workingSet)));

    private DatabaseResultRowViewModel CreateNewRow(int number)
    {
        var columns = ResultColumns.Select(column => column.Descriptor).ToArray();
        var values = columns.Select(column => new DatabaseValue(
            null,
            column.ValueKind,
            "DEFAULT")).ToArray();
        var widths = ResultColumns.Select(column => column.Width).ToArray();
        return new DatabaseResultRowViewModel(
            number,
            values,
            columns,
            widths,
            canEdit: true,
            isNew: true);
    }

    private DatabaseResultCellViewModel? GetSelectedCell(int ordinal) =>
        SelectedRow is { } row && ordinal >= 0 && ordinal < row.Cells.Count
            ? row.Cells[ordinal]
            : null;

    private void OnRowDirtyStateChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        RefreshSelectedRowFields();
        PublishPendingChanges();
    }

    private void PublishTableCapabilities()
    {
        OnPropertyChanged(nameof(CanEditRows));
        OnPropertyChanged(nameof(CanMutateRows));
        OnPropertyChanged(nameof(CanDeleteSelectedRow));
        OnPropertyChanged(nameof(CanDuplicateSelectedRow));
        OnPropertyChanged(nameof(CanCopySelectedRowAsInsert));
        OnPropertyChanged(nameof(CanSetSelectedCellNull));
        OnPropertyChanged(nameof(CanSetSelectedCellDefault));
        OnPropertyChanged(nameof(ReadOnlyReason));
        OnPropertyChanged(nameof(HasReadOnlyReason));
        OnPropertyChanged(nameof(CanSaveChanges));
        PublishInteractionStates();
    }

    private void PublishPendingChanges()
    {
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(CanSaveChanges));
        RaiseCommandStates();
        PublishInteractionStates();
    }

    private void PublishInteractionStates()
    {
        OnPropertyChanged(nameof(ConnectionSummary));
        OnPropertyChanged(nameof(CurrentDatabaseLabel));
        OnPropertyChanged(nameof(QueryDestination));
        OnPropertyChanged(nameof(CanMutateRows));
        OnPropertyChanged(nameof(CanDeleteSelectedRow));
        OnPropertyChanged(nameof(CanDuplicateSelectedRow));
        OnPropertyChanged(nameof(CanCopySelectedRowAsInsert));
        OnPropertyChanged(nameof(CanSetSelectedCellNull));
        OnPropertyChanged(nameof(CanSetSelectedCellDefault));
        OnPropertyChanged(nameof(CanChangeSelectedObject));
        OnPropertyChanged(nameof(CanChangeConnection));
        OnPropertyChanged(nameof(CanFilterTable));
        OnPropertyChanged(nameof(CanRefreshTable));
        OnPropertyChanged(nameof(ShowQueryCount));
        OnPropertyChanged(nameof(IsStatementRunning));
        OnPropertyChanged(nameof(CanSortTable));
        OnPropertyChanged(nameof(CanChangePageLimit));
        OnPropertyChanged(nameof(CanGoToPreviousPage));
        OnPropertyChanged(nameof(CanGoToNextPage));
        OnPropertyChanged(nameof(PagingHint));
        OnPropertyChanged(nameof(CanRevertChanges));
        OnPropertyChanged(nameof(CanSaveChanges));
    }


    private static IReadOnlyList<DatabaseFilterOperatorViewModel> FilterOperatorsFor(
        DatabaseValueKind? kind,
        bool includeListOperators)
    {
        var supportsValueFilters = kind is not (DatabaseValueKind.Other
            or DatabaseValueKind.Binary
            or DatabaseValueKind.Collection
            or DatabaseValueKind.Json
            or DatabaseValueKind.Network);
        var supportsTextMatching = kind is DatabaseValueKind.Text
            && supportsValueFilters;
        var supportsOrdering = kind is DatabaseValueKind.SignedInteger
            or DatabaseValueKind.Text
            or DatabaseValueKind.UnsignedInteger
            or DatabaseValueKind.Decimal
            or DatabaseValueKind.FloatingPoint
            or DatabaseValueKind.Date
            or DatabaseValueKind.Time
            or DatabaseValueKind.Timestamp
            or DatabaseValueKind.TimestampWithZone
            or DatabaseValueKind.Duration;
        return [.. AllFilterOperators.Where(option => option.Operator switch
        {
            DatabaseFilterOperator.IsNull or DatabaseFilterOperator.IsNotNull => true,
            _ when !supportsValueFilters => false,
            DatabaseFilterOperator.Contains
                or DatabaseFilterOperator.NotContains
                or DatabaseFilterOperator.StartsWith
                or DatabaseFilterOperator.EndsWith => supportsTextMatching,
            DatabaseFilterOperator.In or DatabaseFilterOperator.NotIn => includeListOperators,
            DatabaseFilterOperator.LessThan
                or DatabaseFilterOperator.LessThanOrEqual
                or DatabaseFilterOperator.GreaterThan
                or DatabaseFilterOperator.GreaterThanOrEqual => supportsOrdering,
            _ => true,
        })];
    }

    private static bool TryParseFilterValue(
        string text,
        DatabaseValueKind kind,
        DatabaseFilterOperator filterOperator,
        out object? value,
        out string? error)
    {
        if (filterOperator is DatabaseFilterOperator.IsNull or DatabaseFilterOperator.IsNotNull)
        {
            value = null;
            error = null;
            return true;
        }

        if (filterOperator is not (DatabaseFilterOperator.In or DatabaseFilterOperator.NotIn))
        {
            return DatabaseResultCellViewModel.TryParse(text, kind, out value, out error);
        }

        if (text.Length > MaximumFilterListCharacters)
        {
            value = null;
            error = DatabaseText.FilterListTooLong;
            return false;
        }

        var rows = DelimitedText.Parse(text, ',', maximumRows: 2);
        if (rows.Count != 1 || rows[0].Count is 0 or > MaximumFilterListValues)
        {
            value = null;
            error = DatabaseText.FilterListCount(MaximumFilterListValues.ToString(CultureInfo.InvariantCulture));
            return false;
        }

        var parsed = new object?[rows[0].Count];
        for (var index = 0; index < rows[0].Count; index++)
        {
            var token = kind == DatabaseValueKind.Text
                ? rows[0][index]
                : rows[0][index].Trim();
            if (!DatabaseResultCellViewModel.TryParse(token, kind, out parsed[index], out error))
            {
                value = null;
                return false;
            }
        }

        value = parsed;
        error = null;
        return true;
    }

    private void AcceptCommittedChanges()
    {
        _deletedRows.Clear();
        foreach (var row in ResultRows)
        {
            row.AcceptChanges();
        }

        PublishPendingChanges();
    }

    private bool CanDiscardCurrentPage()
    {
        if (!HasPendingChanges)
        {
            return true;
        }

        ErrorMessage = DatabaseText.PendingChangesFirst;
        return false;
    }

    private static bool IsRecoverableDatabaseException(Exception exception) => exception
        is System.Data.Common.DbException
        or InvalidOperationException
        or NotSupportedException
        or ArgumentException
        or TimeoutException
        or IOException;

    internal ForegroundActivity QueryActivity { get; } = new();

    /// <summary>
    /// Runs one database operation with the panel busy. A failure shows as a
    /// sentence about <paramref name="kind"/> with a next step; the
    /// exception's own text goes to diagnostics, except a reason the database
    /// server gave (see <see cref="DatabaseErrorText"/>).
    /// </summary>
    private async Task RunGuardedAsync(DatabaseOperation kind, Func<CancellationToken, Task> operation)
    {
        if (IsBusy || _lifetime.IsCancellationRequested)
        {
            return;
        }

        var activity = kind == DatabaseOperation.RunStatement ? QueryActivity : null;
        using var statement = activity is null ? null : CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _statementCancellation = statement;
        var token = statement?.Token ?? _lifetime.Token;
        activity?.Start(DateTimeOffset.UtcNow);
        bool? succeeded = null;
        IsBusy = true;
        ErrorMessage = null;
        OnPropertyChanged(nameof(StatusText));
        try
        {
            await operation(token);
            succeeded = true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The worker reports a lost outcome after dispatch as an IOException.
            // Keep that on the normal error path even if Stop was requested.
        }
        catch (Exception exception) when (IsRecoverableDatabaseException(exception))
        {
            succeeded = false;
            ErrorMessage = DatabaseErrorText.Describe(kind, exception);
        }
        finally
        {
            _statementCancellation = null;
            activity?.End(succeeded);
            IsBusy = false;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public string BuildCellValue(DatabaseResultRowViewModel row, int ordinal)
    {
        ValidateRowWidth(row);
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, row.Cells.Count);
        ReportSpreadsheetRisk([row.Cells[ordinal]]);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteCellText(writer, row.Cells[ordinal]));
    }

    internal Task<(string Text, long Revision)> BuildCellValueAsync(DatabaseResultRowViewModel row, int ordinal)
    {
        ValidateRowWidth(row);
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, row.Cells.Count);
        var cell = row.Cells[ordinal];
        return BuildClipboardSnapshotAsync((writer, _) => DatabaseGridExport.WriteCellText(writer, cell), [cell]);
    }

    internal Task<(string Text, long Revision)> BuildRowTsvAsync(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        return BuildClipboardSnapshotAsync((writer, _) => DatabaseGridExport.WriteRowTsv(writer, row), [.. row.Cells]);
    }

    /// <summary>Several selected rows as tab-separated lines, in page order.</summary>
    internal Task<(string Text, long Revision)> BuildRowsTsvAsync(IReadOnlyList<DatabaseResultRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (var row in rows)
        {
            ValidateRowWidth(row);
        }

        var snapshot = rows.ToArray();
        return BuildClipboardSnapshotAsync(
            (writer, token) =>
            {
                for (var index = 0; index < snapshot.Length; index++)
                {
                    token.ThrowIfCancellationRequested();
                    if (index > 0)
                    {
                        writer.Write(Environment.NewLine);
                    }

                    DatabaseGridExport.WriteRowTsv(writer, snapshot[index]);
                }
            },
            [.. snapshot.SelectMany(row => row.Cells)]);
    }

    internal Task<(string Text, long Revision)> BuildColumnValuesAsync(int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, ResultColumns.Count);
        var rows = ResultRows.ToArray();
        return BuildClipboardSnapshotAsync((writer, _) => DatabaseGridExport.WriteColumnValues(writer, rows, ordinal),
            [.. rows.Select(row => row.Cells[ordinal])]);
    }

    internal Task<(string Text, long Revision)> BuildRowCsvAsync(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        var columns = ResultColumns.ToArray();
        return BuildClipboardSnapshotAsync((writer, _) => DatabaseGridExport.WriteCsv(writer, columns, [row]),
            [.. row.Cells], [.. columns.Select(column => column.Name)]);
    }

    internal Task<(string Text, long Revision)> BuildRowJsonAsync(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        var columns = ResultColumns.ToArray();
        return BuildClipboardSnapshotAsync((writer, _) => DatabaseGridExport.WriteJsonRow(writer, columns, row), null);
    }

    internal Task<(string Text, long Revision)> BuildRowSqlInsertAsync(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        var details = _selectedObjectDetails;
        if (details?.Object.Kind != DatabaseTableKind.Table)
        {
            throw new InvalidOperationException("INSERT copy is only available for a physical table result.");
        }
        var driver = SelectedDriver.Id;
        var insert = row.BuildInsert();
        return BuildClipboardSnapshotAsync((writer, token) =>
        {
            var values = new List<DatabaseColumnEdit>(insert.Values.Count);
            var remaining = MaximumClipboardUtf8Bytes;
            foreach (var edit in insert.Values)
            {
                token.ThrowIfCancellationRequested();
                if (edit.Value is not DatabaseValueContent content)
                {
                    var size = edit.Value switch
                    {
                        string text => Encoding.UTF8.GetByteCount(text),
                        byte[] bytes => bytes.Length,
                        ReadOnlyMemory<byte> bytes => bytes.Length,
                        Memory<byte> bytes => bytes.Length,
                        _ => 0,
                    };
                    if (size > remaining)
                    {
                        throw FailureReason.Readable(new InvalidDataException(DatabaseText.ClipboardCopyTooLarge));
                    }
                    remaining -= size;
                    values.Add(edit);
                    continue;
                }
                if (content.Kind is not (DatabaseValueKind.Text or DatabaseValueKind.Json or DatabaseValueKind.Binary))
                {
                    throw FailureReason.Readable(new InvalidOperationException(DatabaseText.InsertValueUnsafe(edit.ColumnName)));
                }
                using var source = content.OpenRead();
                using var complete = new MemoryStream();
                var buffer = new byte[8192];
                int count;
                while ((count = source.Read(buffer)) != 0)
                {
                    token.ThrowIfCancellationRequested();
                    if (count > remaining)
                    {
                        throw FailureReason.Readable(new InvalidDataException(DatabaseText.ClipboardCopyTooLarge));
                    }
                    remaining -= count;
                    complete.Write(buffer, 0, count);
                }
                var completeBytes = complete.ToArray();
                object value = content.Kind == DatabaseValueKind.Binary ? completeBytes : new UTF8Encoding(false, true).GetString(completeBytes);
                values.Add(edit with { Value = value });
            }
            // Preserve driver-specific escaping. The shared writer checks the
            // final expanded SQL against the same existing clipboard budget.
            writer.Write(_client.BuildInsertStatement(driver, details, new DatabaseInsertedRow(values), MaximumClipboardUtf8Bytes));
        }, null);
    }

    internal bool IsClipboardRequestCurrent(long revision) => !_disposed && revision == _clipboardRevision;

    internal async Task<(string Text, long Revision)> BuildDiagramClipboardAsync(
        IDatabaseDiagramSession session, DatabaseDiagramExport format)
    {
        if (!ReferenceEquals(session, _diagramSession))
        {
            throw new OperationCanceledException("The database diagram changed.");
        }

        var snapshot = await BuildClipboardSnapshotAsync(async token =>
        {
            using var destination = new DiagramClipboardBuffer();
            await session.ExportAsync(destination, format, token);
            token.ThrowIfCancellationRequested();
            return (Encoding.UTF8.GetString(destination.GetBuffer(), 0, checked((int)destination.Length)), false);
        });
        if (!ReferenceEquals(session, _diagramSession))
        {
            throw new OperationCanceledException("The database diagram changed.");
        }
        return snapshot;
    }

    private Task<(string Text, long Revision)> BuildClipboardSnapshotAsync(
        Action<TextWriter, CancellationToken> write, IReadOnlyList<DatabaseResultCellViewModel>? cells,
        IReadOnlyList<string>? headings = null) => BuildClipboardSnapshotAsync(token => Task.Run(() =>
        {
            // Enforce the clipboard budget before scanning formula risk.
            var text = DatabaseGridExport.BuildClipboardText(writer => write(writer, token), token);
            var risk = cells is not null && DatabaseSpreadsheetRisk.ContainsFormula(cells, headings, token);
            token.ThrowIfCancellationRequested();
            return (text, risk);
        }, token));

    private async Task<(string Text, long Revision)> BuildClipboardSnapshotAsync(
        Func<CancellationToken, Task<(string Text, bool Risk)>> build)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsBusy && _clipboardBuildCancellation is null)
        {
            throw new InvalidOperationException("Another database operation is already running.");
        }
        _clipboardBuildCancellation?.Cancel();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _clipboardBuildCancellation = cancellation;
        var revision = ++_clipboardRevision;
        using var retainedContent = _resultContent?.Retain();
        IsBusy = true;
        try
        {
            var result = await build(cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            InterchangeNotice = result.Risk ? DatabaseSpreadsheetRisk.Notice : null;
            return (result.Text, revision);
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        {
            // Obsolete work must not publish a late error over its successor.
            throw new OperationCanceledException(cancellation.Token);
        }
        finally
        {
            if (ReferenceEquals(_clipboardBuildCancellation, cancellation))
            {
                _clipboardBuildCancellation = null;
                IsBusy = false;
            }
        }
    }

    private sealed class DiagramClipboardBuffer : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Length + buffer.Length > MaximumClipboardUtf8Bytes)
            {
                throw FailureReason.Readable(new InvalidOperationException(DatabaseText.DiagramTooLargeForClipboard));
            }
            return base.WriteAsync(buffer, cancellationToken);
        }
    }

    /// <summary>Every value in one column on the current page, one per line.</summary>
    public string BuildColumnValues(int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, ResultColumns.Count);
        ReportSpreadsheetRisk(ResultRows.Select(row => row.Cells[ordinal]));
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteColumnValues(writer, ResultRows, ordinal));
    }

    /// <summary>One selected row as exact tab-separated interchange text.</summary>
    public string BuildRowTsv(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        ReportSpreadsheetRisk(row.Cells);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteRowTsv(writer, row));
    }

    public string BuildCurrentPageTsv()
    {
        ReportSpreadsheetRisk(ResultRows.SelectMany(row => row.Cells), includeHeadings: true);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteCurrentPageTsv(writer, ResultColumns, ResultRows));
    }

    /// <summary>One row as a JSON object, numbers and booleans unquoted.</summary>
    public string BuildRowJson(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteJsonRow(writer, ResultColumns, row));
    }

    public string BuildCurrentPageJson() => DatabaseGridExport.BuildClipboardText(writer =>
        DatabaseGridExport.WriteCurrentPageJson(writer, ResultColumns, ResultRows));

    /// <summary>One row as a two-line CSV: header and RFC-quoted values.</summary>
    public string BuildRowCsv(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        ReportSpreadsheetRisk(row.Cells, includeHeadings: true);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteCsv(writer, ResultColumns, [row]));
    }

    public string BuildCurrentPageCsv()
    {
        ReportSpreadsheetRisk(ResultRows.SelectMany(row => row.Cells), includeHeadings: true);
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteCsv(writer, ResultColumns, ResultRows));
    }

    private void ReportSpreadsheetRisk(IEnumerable<DatabaseResultCellViewModel> cells, bool includeHeadings = false) =>
        InterchangeNotice = DatabaseSpreadsheetRisk.ContainsFormula(
            cells, includeHeadings ? ResultColumns.Select(column => column.Name) : null)
                ? DatabaseSpreadsheetRisk.Notice
                : null;

    /// <summary>One row as an executable INSERT for the active database driver.</summary>
    internal string BuildRowSqlInsert(DatabaseResultRowViewModel row)
    {
        ValidateRowWidth(row);
        var details = _selectedObjectDetails
            ?? throw new InvalidOperationException(
                "INSERT copy is only available for a physical table result.");
        if (details.Object.Kind != DatabaseTableKind.Table)
        {
            throw new InvalidOperationException(
                "INSERT copy is only available for a physical table result.");
        }

        var statement = _client.BuildInsertStatement(
            SelectedDriver.Id,
            details,
            row.BuildInsert());
        return DatabaseGridExport.BuildClipboardText(writer => writer.Write(statement));
    }

    internal string BuildCurrentPageSql()
    {
        var table = RequireSqlExportTable();
        return DatabaseGridExport.BuildClipboardText(writer =>
            DatabaseGridExport.WriteCurrentPageSql(
                writer,
                table,
                ResultColumns,
                ResultRows));
    }

    /// <summary>Streams the current page as RFC 4180-style CSV without a page-sized string.</summary>
    public void WriteCurrentPageCsv(TextWriter destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ReportSpreadsheetRisk(ResultRows.SelectMany(row => row.Cells), includeHeadings: true);
        DatabaseGridExport.WriteCsv(destination, ResultColumns, ResultRows);
    }

    /// <summary>Streams UTF-8 CSV directly to a writable stream and leaves it open.</summary>
    public void WriteCurrentPageCsv(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16 * 1024,
            leaveOpen: true);
        WriteCurrentPageCsv(writer);
        writer.Flush();
    }

    /// <summary>Writes one complete JSON array to an existing UTF-8 JSON writer.</summary>
    public void WriteCurrentPageJson(Utf8JsonWriter destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        DatabaseGridExport.WriteCurrentPageJson(destination, ResultColumns, ResultRows);
    }

    /// <summary>Streams the current page as indented JSON to an existing text writer.</summary>
    public void WriteCurrentPageJson(TextWriter destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        DatabaseGridExport.WriteCurrentPageJson(destination, ResultColumns, ResultRows);
    }

    /// <summary>Streams the current page as indented UTF-8 JSON and leaves the stream open.</summary>
    public void WriteCurrentPageJson(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16 * 1024,
            leaveOpen: true);
        WriteCurrentPageJson(writer);
        writer.Flush();
    }

    /// <summary>Streams ANSI INSERT statements without a page-sized string.</summary>
    internal void WriteCurrentPageSql(TextWriter destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        DatabaseGridExport.WriteCurrentPageSql(
            destination,
            RequireSqlExportTable(),
            ResultColumns,
            ResultRows);
    }

    /// <summary>Streams UTF-8 ANSI INSERT statements and leaves the stream open.</summary>
    internal void WriteCurrentPageSql(Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        using var writer = new StreamWriter(
            destination,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16 * 1024,
            leaveOpen: true);
        WriteCurrentPageSql(writer);
        writer.Flush();
    }

    /// <summary>
    /// Streams a snapshot of the current page off the UI thread while the panel
    /// is interaction-locked. Cell values are detached before they reach this
    /// layer, and the busy gate prevents an editor from changing their state
    /// while the snapshot is being serialized.
    /// </summary>
    internal async Task WriteCurrentPageExportAsync(
        Stream destination,
        DatabaseGridExportFormat format,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The export destination isn't writable.", nameof(destination));
        }

        if (IsBusy)
        {
            throw new InvalidOperationException("Another database operation is already running.");
        }

        if (!HasResults)
        {
            throw new InvalidOperationException("There is no database page to export.");
        }

        var columns = ResultColumns.ToArray();
        var rows = ResultRows.ToArray();
        using var retainedContent = _resultContent?.Retain();
        var table = format == DatabaseGridExportFormat.Sql
            ? RequireSqlExportTable()
            : null;
        var spreadsheetRisk = false;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            _lifetime.Token,
            cancellationToken);

        IsBusy = true;
        OnPropertyChanged(nameof(StatusText));
        try
        {
            await Task.Run(
                () =>
                {
                    linked.Token.ThrowIfCancellationRequested();
                    switch (format)
                    {
                        case DatabaseGridExportFormat.Csv:
                            spreadsheetRisk = DatabaseSpreadsheetRisk.ContainsFormula(
                                rows.SelectMany(row => row.Cells), columns.Select(column => column.Name), linked.Token);
                            using (var writer = DatabaseGridExport.CreateFileWriter(destination, linked.Token))
                            {
                                DatabaseGridExport.WriteCsv(writer, columns, rows);
                                writer.Flush();
                            }

                            break;
                        case DatabaseGridExportFormat.Json:
                            using (var writer = DatabaseGridExport.CreateFileWriter(destination, linked.Token))
                            {
                                DatabaseGridExport.WriteCurrentPageJson(writer, columns, rows);
                                writer.Flush();
                            }

                            break;
                        case DatabaseGridExportFormat.Sql:
                            using (var writer = DatabaseGridExport.CreateFileWriter(destination, linked.Token))
                            {
                                DatabaseGridExport.WriteCurrentPageSql(
                                    writer,
                                    table!,
                                    columns,
                                    rows);
                                writer.Flush();
                            }

                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(format));
                    }

                    linked.Token.ThrowIfCancellationRequested();
                },
                linked.Token);
            if (format == DatabaseGridExportFormat.Csv)
            {
                InterchangeNotice = spreadsheetRisk ? DatabaseSpreadsheetRisk.Notice : null;
            }
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    private DatabaseObjectId RequireSqlExportTable() =>
        _selectedObject?.Descriptor.Id
        ?? throw new InvalidOperationException(
            "SQL INSERT export is only available for a table preview.");

    private void ValidateRowWidth(DatabaseResultRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Cells.Count != ResultColumns.Count)
        {
            throw new ArgumentException(
                "The row doesn't match the current result columns.",
                nameof(row));
        }
    }

    private static string QuoteCsvField(string value) =>
        $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static bool IsBrowsableResultQuery(string sql)
    {
        var statement = sql.AsSpan().TrimStart();
        const string keyword = "SELECT";
        if (!statement.StartsWith(keyword, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return (statement.Length == keyword.Length
                || !(char.IsLetterOrDigit(statement[keyword.Length])
                    || statement[keyword.Length] == '_'))
            && HasNoAdditionalStatement(statement[keyword.Length..]);
    }

    private static bool HasNoAdditionalStatement(ReadOnlySpan<char> sql)
    {
        var parenthesisDepth = 0;
        for (var index = 0; index < sql.Length; index++)
        {
            var current = sql[index];
            if (current is '\'' or '"' or '`' or '[')
            {
                if (!SkipQuotedSql(sql, ref index, current))
                {
                    return false;
                }

                continue;
            }

            if (IsDashCommentStart(sql, index))
            {
                index += 2;
                while (index < sql.Length && sql[index] is not ('\r' or '\n'))
                {
                    index++;
                }

                continue;
            }

            if (current == '/' && index + 1 < sql.Length && sql[index + 1] == '*')
            {
                var end = sql[(index + 2)..].IndexOf("*/", StringComparison.Ordinal);
                if (end < 0)
                {
                    return false;
                }

                index += end + 3;
                continue;
            }

            if (current == '(')
            {
                parenthesisDepth++;
                continue;
            }

            if (current == ')')
            {
                parenthesisDepth = Math.Max(0, parenthesisDepth - 1);
                continue;
            }

            if (parenthesisDepth != 0)
            {
                continue;
            }

            if (current == ';')
            {
                // Keep the source suitable for a generated outer SELECT. A
                // comment after the terminator would either leave the
                // semicolon inside the derived table or swallow its closing
                // syntax, so this deliberately fails closed.
                return sql[(index + 1)..].Trim().IsEmpty;
            }

            if (char.IsLetter(current) || current == '_')
            {
                var start = index;
                while (index + 1 < sql.Length
                       && (char.IsLetterOrDigit(sql[index + 1]) || sql[index + 1] == '_'))
                {
                    index++;
                }

                if (IsDataChangingKeyword(sql[start..(index + 1)]))
                {
                    return false;
                }
            }
        }

        return parenthesisDepth == 0;
    }

    private static bool SkipQuotedSql(
        ReadOnlySpan<char> sql,
        ref int index,
        char opener)
    {
        var closer = opener == '[' ? ']' : opener;
        for (index++; index < sql.Length; index++)
        {
            if (sql[index] != closer)
            {
                continue;
            }

            if (index + 1 < sql.Length && sql[index + 1] == closer)
            {
                index++;
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsDataChangingKeyword(ReadOnlySpan<char> token) =>
        token.Equals("INSERT", StringComparison.OrdinalIgnoreCase)
        || token.Equals("INTO", StringComparison.OrdinalIgnoreCase)
        || token.Equals("UPDATE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("DELETE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("MERGE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("ALTER", StringComparison.OrdinalIgnoreCase)
        || token.Equals("DROP", StringComparison.OrdinalIgnoreCase)
        || token.Equals("TRUNCATE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("GRANT", StringComparison.OrdinalIgnoreCase)
        || token.Equals("REVOKE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("CALL", StringComparison.OrdinalIgnoreCase)
        || token.Equals("EXEC", StringComparison.OrdinalIgnoreCase)
        || token.Equals("EXECUTE", StringComparison.OrdinalIgnoreCase)
        || token.Equals("COPY", StringComparison.OrdinalIgnoreCase)
        || token.Equals("ATTACH", StringComparison.OrdinalIgnoreCase)
        || token.Equals("DETACH", StringComparison.OrdinalIgnoreCase)
        || token.Equals("PRAGMA", StringComparison.OrdinalIgnoreCase)
        || token.Equals("VACUUM", StringComparison.OrdinalIgnoreCase);

    private static bool MayChangeDatabaseSchema(string sql)
    {
        var statement = sql.AsSpan();
        var index = 0;
        while (index < statement.Length)
        {
            if (char.IsWhiteSpace(statement[index]))
            {
                index++;
                continue;
            }

            if (statement[index] is '\'' or '"' or '`' or '[')
            {
                if (!SkipQuotedSql(statement, ref index, statement[index]))
                {
                    return false;
                }

                index++;
                continue;
            }

            if (IsDashCommentStart(statement, index))
            {
                index += 2;
                while (index < statement.Length && statement[index] is not ('\r' or '\n'))
                {
                    index++;
                }

                continue;
            }

            if (statement[index] == '/'
                && index + 1 < statement.Length
                && statement[index + 1] == '*')
            {
                var end = statement[(index + 2)..].IndexOf("*/", StringComparison.Ordinal);
                if (end < 0)
                {
                    return false;
                }

                index += end + 4;
                continue;
            }

            if (!char.IsLetter(statement[index]) && statement[index] != '_')
            {
                index++;
                continue;
            }

            var start = index++;
            while (index < statement.Length
                   && (char.IsLetterOrDigit(statement[index]) || statement[index] == '_'))
            {
                index++;
            }

            var keyword = statement[start..index];
            if (keyword.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("ALTER", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("DROP", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("TRUNCATE", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("RENAME", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("ATTACH", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("DETACH", StringComparison.OrdinalIgnoreCase)
                || keyword.Equals("PRAGMA", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDashCommentStart(ReadOnlySpan<char> sql, int index) =>
        index + 1 < sql.Length
        && sql[index] == '-'
        && sql[index + 1] == '-'
        && (index + 2 == sql.Length
            || char.IsWhiteSpace(sql[index + 2])
            || char.IsControl(sql[index + 2]));

    private void RefreshTables()
    {
        Tables.Clear();
        foreach (var table in _allTables)
        {
            if (string.IsNullOrWhiteSpace(_tableFilter)
                || table.Name.Contains(_tableFilter.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                Tables.Add(table);
            }
        }

        OnPropertyChanged(nameof(StatusText));
    }

    /// <summary>
    /// Content-fitted column widths, TablePlus-style: wide enough for the
    /// header and the widest visible value, clamped so one long cell cannot
    /// push every other column off screen.
    /// </summary>
    private static double[] ComputeColumnWidths(DatabaseQueryPage page)
    {
        const double CharacterWidth = 6.6;
        const double CellPadding = 22;
        var widths = new double[page.Columns.Count];
        for (var index = 0; index < page.Columns.Count; index++)
        {
            var longest = page.Columns[index].Name.Length;
            foreach (var row in page.ValueRows)
            {
                longest = Math.Max(longest, row[index].DisplayText.Length);
            }

            widths[index] = Math.Clamp(
                CellPadding + (CharacterWidth * longest),
                76,
                340);
        }

        return widths;
    }

    private void SetConnected(bool value)
    {
        if (_isConnected == value)
        {
            return;
        }

        _isConnected = value;
        if (!value)
        {
            ResetSqlLanguageSession();
            ResetDatabaseDiagram();
        }
        if (value)
        {
            _connectionFailed = false;
        }

        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ConnectionActionLabel));
        OnPropertyChanged(nameof(ConnectionSummary));
        PublishConnectionStatus();
        RaiseCommandStates();
    }

    private void PublishConnectionStatus()
    {
        OnPropertyChanged(nameof(QueryDestination));
        OnPropertyChanged(nameof(ConnectionStatusTone));
        OnPropertyChanged(nameof(ConnectionStatusLabel));
    }

    private void ResetDatabaseDiagram()
    {
        _diagramCancellation?.Cancel();
        _diagramCancellation?.Dispose();
        _diagramCancellation = null;
        var previous = _diagramSession;
        _diagramSession = null;
        if (previous is not null)
        {
            _clipboardBuildCancellation?.Cancel();
            ++_clipboardRevision;
            _ = previous.DisposeAsync().AsTask();
        }

        OnPropertyChanged(nameof(DiagramSession));
        MermaidDiagramSource = string.Empty;
        MermaidDiagramText = string.Empty;
        SelectedDatabaseOverviewMode = DatabaseOverviewMode.Objects;
        OnPropertyChanged(nameof(HasMermaidDiagram));
    }

    private void RaiseCommandStates()
    {
        (ConnectCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (DisconnectCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (ToggleConnectionCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (ReconnectCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (RunQueryCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (CountQueryCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
        (StopQueryCommand as AsyncActionCommand)?.RaiseCanExecuteChanged();
    }
}
