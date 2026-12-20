using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Asura.Git;

namespace Asura.App.ViewModels;

public enum ConnectionAuthenticationChoice
{
    SystemConfiguration,
    SshAgent,
    Password,
    PrivateKey,
}

public sealed record ConnectionEditorSaveRequest(
    ConnectionProfile Profile,
    long? ExpectedRevision);

/// <summary>
/// One entry in the Git · SSH "From saved connection" selector. The first
/// entry is always "Enter manually" with no profile; the rest carry a saved
/// SSH profile the Git connection can reference for its endpoint and
/// credentials.
/// </summary>
public sealed record SavedSshSourceOption(string DisplayName, ConnectionProfile? Profile)
{
    public static SavedSshSourceOption Manual { get; } = new(ConnectionsText.SavedSshSourceManual, null);
}

public sealed record ConnectionCredentialOption(SecretRef? Reference, string DisplayName);

public sealed class ConnectionEditorViewModel : ObservableObject
{
    private readonly IConnectionRuntime _runtime;
    private readonly IConnectionSecurityRuntime? _securityRuntime;
    private readonly IGitRepositoryClient? _gitClient;
    private readonly ConnectionId _id;
    private readonly IReadOnlyList<ConnectionProfile> _savedConnections;
    private readonly List<(SecretRef Reference, string Label, string Kind)> _credentials;
    private readonly int _schemaVersion;
    private readonly IReadOnlyList<ConnectionEnvironmentVariable> _environment;
    private readonly IReadOnlyList<string> _tags;
    private string _name = string.Empty;
    private ConnectionKind _kind = ConnectionKind.Local;
    private string _localShell = string.Empty;
    private string _host = string.Empty;
    private int _port = 22;
    private string? _unparsedPort;
    private string _username = string.Empty;
    private string _container = string.Empty;
    private string _dockerContext = string.Empty;
    private string _distribution = string.Empty;
    private string _startupDirectory = string.Empty;
    private string _startupCommand = string.Empty;
    private ConnectionAuthenticationChoice _authentication;
    private bool _refreshingCredentials;
    private ConnectionCredentialOption? _selectedCredential;
    private ConnectionCredentialOption? _selectedPassphrase;
    private string _secretReference = string.Empty;
    private string _passphraseSecretReference = string.Empty;
    private SshHostKeyPolicy _hostKeyPolicy = SshHostKeyPolicy.Strict;
    private bool _keepAliveEnabled;
    private int _keepAliveSeconds = 30;
    private int _keepAliveFailures = 3;
    private bool _opensGitRepository;
    private SavedSshSourceOption _selectedSavedSshSource = SavedSshSourceOption.Manual;
    private bool _isTesting;
    private string _testStatus = CommonText.NotTested;
    private string _testDetail = ConnectionsText.ConnectionTestNotTestedDetail;
    private SshHostKeyReview? _hostKeyReview;

    public ConnectionEditorViewModel(
        IConnectionRuntime runtime,
        ConnectionProfile? existing = null,
        long? expectedRevision = null,
        IConnectionSecurityRuntime? securityRuntime = null,
        IGitRepositoryClient? gitClient = null,
        IReadOnlyList<ConnectionProfile>? savedConnections = null,
        IReadOnlyList<SecretMetadataViewModel>? secrets = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _securityRuntime = securityRuntime;
        _gitClient = gitClient;
        ExpectedRevision = expectedRevision;
        ConnectionKinds = Enum.GetValues<ConnectionKind>();
        AuthenticationChoices = Enum.GetValues<ConnectionAuthenticationChoice>();
        HostKeyPolicies =
        [
            SshHostKeyPolicy.Strict,
            SshHostKeyPolicy.AcceptNew,
            SshHostKeyPolicy.InsecureIgnore,
        ];

        _savedConnections = savedConnections ?? [];
        _id = existing?.Id ?? ConnectionId.New();
        _credentials = [.. (secrets ?? [])
            .Where(secret => secret.SecretScope == new SecretScope(SecretScopeKind.Connection, _id.Value))
            .Select(secret => (secret.Reference, secret.Label, secret.Kind))];
        RefreshCredentialOptions();
        if (existing is null)
        {
            _schemaVersion = ConnectionProfile.CurrentSchemaVersion;
            _environment = [];
            _tags = [];
            SavedSshSources = BuildSavedSshSources(savedConnections);
            return;
        }

        SavedSshSources = BuildSavedSshSources(savedConnections);
        _schemaVersion = existing.SchemaVersion;
        _environment = existing.Startup.Environment;
        _tags = existing.Tags;
        _name = existing.Name;
        _kind = existing.ConnectionKind;
        _opensGitRepository = existing.PreferredPanel == PanelKind.Git;
        _startupDirectory = existing.Startup.Directory ?? string.Empty;
        _startupCommand = existing.Startup.Command ?? string.Empty;
        _keepAliveEnabled = existing.KeepAlive.Enabled;
        if (_keepAliveEnabled)
        {
            _keepAliveSeconds = checked((int)existing.KeepAlive.Interval.TotalSeconds);
            _keepAliveFailures = existing.KeepAlive.MaximumFailures;
        }

        _hostKeyPolicy = existing.HostKeyPolicy == SshHostKeyPolicy.NotApplicable
            ? SshHostKeyPolicy.Strict
            : existing.HostKeyPolicy;
        if (existing.HostConnectionId is { } hostId)
        {
            // The profile delegates its endpoint: the stored endpoint and
            // authentication are stand-ins, so the fields stay empty and the
            // selector points at the referenced connection instead.
            var referenced = SavedSshSources
                .FirstOrDefault(option => option.Profile?.Id == hostId);
            if (referenced is not null)
            {
                _selectedSavedSshSource = referenced;
                return;
            }

            _testStatus = ConnectionsText.ReferencedConnectionMissingStatus;
            _testDetail = ConnectionsText.ReferencedConnectionMissingDetail;
            return;
        }

        LoadEndpoint(existing.Endpoint);
        LoadAuthentication(existing.Authentication);
        RefreshCredentialOptions();
    }

    public ConnectionId Id => _id;

    public long? ExpectedRevision { get; }

    public bool IsEditing => ExpectedRevision is not null;

    public string EditorTitle => IsEditing ? ConnectionsText.EditConnectionTitle : ConnectionsText.NewConnectionTitle;

    public IReadOnlyList<ConnectionKind> ConnectionKinds { get; }

    public IReadOnlyList<ConnectionAuthenticationChoice> AuthenticationChoices { get; }

    public IReadOnlyList<SshHostKeyPolicy> HostKeyPolicies { get; }

    /// <summary>
    /// "Enter manually" plus every saved SSH connection this Git · SSH profile
    /// can reference for its endpoint. The profile being edited never offers
    /// itself, and delegating profiles are excluded so references never chain.
    /// </summary>
    public IReadOnlyList<SavedSshSourceOption> SavedSshSources { get; }

    /// <summary>
    /// Selecting a saved connection makes the profile a reference: the saved
    /// profile stays the live source of the endpoint and credentials, so later
    /// edits to it apply to this connection. Nothing is copied into the fields;
    /// "Enter manually" returns to a standalone profile built from them.
    /// </summary>
    public SavedSshSourceOption SelectedSavedSshSource
    {
        get => _selectedSavedSshSource;
        set
        {
            if (SetProperty(ref _selectedSavedSshSource, value))
            {
                OnPropertyChanged(nameof(ShowsSshEndpointFields));
                OnPropertyChanged(nameof(SavedSshSourceSummary));
                OnPropertyChanged(nameof(SavedSshSourceHint));
            }
        }
    }

    public SshConfigPickerViewModel SshConfig { get; } = new();

    internal void ApplySshEndpoint(ConnectionEndpoint.Ssh endpoint)
    {
        // A credential chosen for another destination must be selected again.
        // Removing the references from the draft leaves the vault untouched.
        if (!string.Equals(Host.Trim(), endpoint.Host, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Username.Trim(), endpoint.Username, StringComparison.Ordinal)
            || !PortNumber.TryParse(PortText, out var port) || port != endpoint.Port)
        {
            SecretReference = string.Empty;
            PassphraseSecretReference = string.Empty;
        }

        Host = endpoint.Host;
        PortText = PortNumber.Format(endpoint.Port);
        Username = endpoint.Username ?? string.Empty;
        HostKeyReview = null;
        Diagnostics.Clear();
        TestStatus = CommonText.NotTested;
        TestDetail = ConnectionsText.ConnectionTestNotTestedDetail;
    }

    /// <summary>
    /// The selector belongs to the Git · SSH type only, and only when there is
    /// at least one saved SSH connection to reference.
    /// </summary>
    public bool ShowsSavedSshSources => OpensGitRepository && IsSsh && SavedSshSources.Count > 1;

    /// <summary>
    /// With a saved connection chosen the referenced endpoint speaks for
    /// itself; the fields fold away and return on "Enter manually", untouched.
    /// </summary>
    public bool ShowsSshEndpointFields =>
        !ShowsSavedSshSources || SelectedSavedSshSource.Profile is null;

    /// <summary>
    /// What the choice above means, said for the choice that is made: a saved
    /// connection speaks for the endpoint, and "Enter manually" asks for it in
    /// the fields below.
    /// </summary>
    public string SavedSshSourceHint => SelectedSavedSshSource.Profile is null
        ? ConnectionsText.SavedSshSourceManualHint
        : ConnectionsText.SavedSshSourceReferenceHint;

    /// <summary>
    /// The referenced connection's current endpoint — the options carry the
    /// saved profiles from the catalog at editor-open time, so the summary
    /// always shows what the reference resolves to, not a stored copy.
    /// </summary>
    public string SavedSshSourceSummary =>
        SelectedSavedSshSource.Profile is { Endpoint: ConnectionEndpoint.Ssh ssh }
            ? EndpointSummary(ssh.Username ?? string.Empty, ssh.Host, ssh.Port)
            : EndpointSummary(Username.Trim(), Host.Trim(), Port);

    private static string EndpointSummary(string username, string host, int port) =>
        ConnectionsText.EditorEndpointSummary(
            username.Length > 0 ? $"{username}@{host}" : host,
            port.ToString(CultureInfo.InvariantCulture));

    public ObservableCollection<ConnectionDiagnosticItemViewModel> Diagnostics { get; } = [];

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public ConnectionKind Kind
    {
        get => _kind;
        set
        {
            if (SetProperty(ref _kind, value))
            {
                OnPropertyChanged(nameof(IsLocal));
                OnPropertyChanged(nameof(IsSsh));
                OnPropertyChanged(nameof(IsDocker));
                OnPropertyChanged(nameof(IsWsl));
                OnPropertyChanged(nameof(ShowsLocalShell));
                OnPropertyChanged(nameof(CanBrowseRepository));
                OnPropertyChanged(nameof(UsesSystemFolderPicker));
                OnPropertyChanged(nameof(ShowsSavedSshSources));
                OnPropertyChanged(nameof(ShowsSshEndpointFields));
            }
        }
    }

    /// <summary>
    /// Git connection types reuse the Local and SSH endpoints but save a
    /// profile whose preferred panel is Git and whose startup directory is
    /// the repository path.
    /// </summary>
    public bool OpensGitRepository
    {
        get => _opensGitRepository;
        set
        {
            if (SetProperty(ref _opensGitRepository, value))
            {
                OnPropertyChanged(nameof(ShowsLocalShell));
                OnPropertyChanged(nameof(ShowsStartupOptions));
                OnPropertyChanged(nameof(CanBrowseRepository));
                OnPropertyChanged(nameof(ShowsSavedSshSources));
                OnPropertyChanged(nameof(ShowsSshEndpointFields));
            }
        }
    }

    public string LocalShell
    {
        get => _localShell;
        set => SetProperty(ref _localShell, value);
    }

    public string Host
    {
        get => _host;
        set => SetProperty(ref _host, value);
    }

    public int Port
    {
        get => _port;
        set
        {
            if (SetProperty(ref _port, value))
            {
                _unparsedPort = null;
                OnPropertyChanged(nameof(PortText));
            }
        }
    }

    /// <summary>The port field's text: the port, or what was typed when it isn't one.</summary>
    public string PortText
    {
        get => _unparsedPort ?? PortNumber.Format(Port);
        set
        {
            if (PortNumber.TryParse(value, out var port))
            {
                _unparsedPort = null;
                Port = port;
            }
            else
            {
                _unparsedPort = value ?? string.Empty;
            }

            OnPropertyChanged();
        }
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Container
    {
        get => _container;
        set => SetProperty(ref _container, value);
    }

    public string DockerContext
    {
        get => _dockerContext;
        set => SetProperty(ref _dockerContext, value);
    }

    public string Distribution
    {
        get => _distribution;
        set => SetProperty(ref _distribution, value);
    }

    public string StartupDirectory
    {
        get => _startupDirectory;
        set
        {
            if (SetProperty(ref _startupDirectory, value))
            {
                OnPropertyChanged(nameof(RepositoryPath));
            }
        }
    }

    /// <summary>
    /// The Git types label the startup directory as the repository path: one
    /// stored field, so switching between a Git and a plain terminal type
    /// keeps the directory the user typed.
    /// </summary>
    public string RepositoryPath
    {
        get => StartupDirectory;
        set => StartupDirectory = value;
    }

    public string StartupCommand
    {
        get => _startupCommand;
        set => SetProperty(ref _startupCommand, value);
    }

    public ConnectionAuthenticationChoice Authentication
    {
        get => _authentication;
        set
        {
            if (SetProperty(ref _authentication, value))
            {
                SecretReference = string.Empty;
                RefreshCredentialOptions();
                OnPropertyChanged(nameof(UsesSecretReference));
                OnPropertyChanged(nameof(UsesPassphraseReference));
            }
        }
    }

    public string SecretReference
    {
        get => _secretReference;
        set
        {
            if (SetProperty(ref _secretReference, value))
            {
                RefreshCredentialOptions();
            }
        }
    }

    public string PassphraseSecretReference
    {
        get => _passphraseSecretReference;
        set
        {
            if (SetProperty(ref _passphraseSecretReference, value))
            {
                RefreshCredentialOptions();
            }
        }
    }

    public IReadOnlyList<ConnectionCredentialOption> CredentialOptions { get; private set; } = [];

    public IReadOnlyList<ConnectionCredentialOption> PassphraseOptions { get; private set; } = [];

    public ConnectionCredentialOption? SelectedCredential
    {
        get => _selectedCredential;
        set
        {
            if (value is not null && !_refreshingCredentials)
            {
                SecretReference = value.Reference?.Value ?? string.Empty;
            }
        }
    }

    public ConnectionCredentialOption? SelectedPassphrase
    {
        get => _selectedPassphrase;
        set
        {
            if (value is not null && !_refreshingCredentials)
            {
                PassphraseSecretReference = value.Reference?.Value ?? string.Empty;
            }
        }
    }

    public void SelectCreatedCredential(SecretMetadata credential)
    {
        ArgumentNullException.ThrowIfNull(credential);
        if (credential.Scope != new SecretScope(SecretScopeKind.Connection, Id.Value)
            || credential.Kind is not (SecretKind.Password or SecretKind.PrivateKey or SecretKind.Passphrase))
        {
            throw new ArgumentException("The credential must belong to this connection and match SSH authentication.", nameof(credential));
        }

        _credentials.RemoveAll(item => item.Reference == credential.Reference);
        _credentials.Add((credential.Reference, credential.Label, credential.Kind.ToString()));
        if (credential.Kind == SecretKind.Passphrase)
        {
            PassphraseSecretReference = credential.Reference.Value;
        }
        else
        {
            SecretReference = credential.Reference.Value;
        }
    }

    private void RefreshCredentialOptions()
    {
        CredentialOptions = BuildCredentialOptions(
            Authentication == ConnectionAuthenticationChoice.PrivateKey ? SecretKind.PrivateKey : SecretKind.Password,
            SecretReference, ConnectionsText.ChooseCredentialOption);
        PassphraseOptions = BuildCredentialOptions(SecretKind.Passphrase, PassphraseSecretReference, ConnectionsText.NoPassphraseOption);
        // Replacing a ComboBox source can temporarily clear its selection.
        _refreshingCredentials = true;
        try
        {
            OnPropertyChanged(nameof(CredentialOptions));
            OnPropertyChanged(nameof(PassphraseOptions));
            _selectedCredential = CredentialOptions.First(option => string.Equals(option.Reference?.Value, Optional(SecretReference), StringComparison.Ordinal));
            _selectedPassphrase = PassphraseOptions.First(option => string.Equals(option.Reference?.Value, Optional(PassphraseSecretReference), StringComparison.Ordinal));
            OnPropertyChanged(nameof(SelectedCredential));
            OnPropertyChanged(nameof(SelectedPassphrase));
        }
        finally
        {
            _refreshingCredentials = false;
        }
    }

    private IReadOnlyList<ConnectionCredentialOption> BuildCredentialOptions(
        SecretKind kind, string reference, string placeholder)
    {
        List<ConnectionCredentialOption> options = [new(null, placeholder)];
        options.AddRange(_credentials
            .Where(credential => string.Equals(credential.Kind, kind.ToString(), StringComparison.Ordinal))
            .OrderBy(credential => credential.Label, DisplayOrder.Instance)
            .Select(credential => new ConnectionCredentialOption(credential.Reference, credential.Label)));
        if (Optional(reference) is { } savedReference
            && options.All(option => !string.Equals(option.Reference?.Value, savedReference, StringComparison.Ordinal)))
        {
            options.Add(new ConnectionCredentialOption(new SecretRef(savedReference), ConnectionsText.SavedCredentialUnavailableOption));
        }

        return options;
    }

    public SshHostKeyPolicy HostKeyPolicy
    {
        get => _hostKeyPolicy;
        set => SetProperty(ref _hostKeyPolicy, value);
    }

    public bool KeepAliveEnabled
    {
        get => _keepAliveEnabled;
        set => SetProperty(ref _keepAliveEnabled, value);
    }

    public int KeepAliveSeconds
    {
        get => _keepAliveSeconds;
        set => SetProperty(ref _keepAliveSeconds, value);
    }

    public int KeepAliveFailures
    {
        get => _keepAliveFailures;
        set => SetProperty(ref _keepAliveFailures, value);
    }

    public bool IsTesting
    {
        get => _isTesting;
        private set => SetProperty(ref _isTesting, value);
    }

    public string TestStatus
    {
        get => _testStatus;
        private set => SetProperty(ref _testStatus, value);
    }

    public string TestDetail
    {
        get => _testDetail;
        private set => SetProperty(ref _testDetail, value);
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

    public bool IsLocal => Kind == ConnectionKind.Local;

    public bool IsSsh => Kind == ConnectionKind.Ssh;

    public bool IsDocker => Kind == ConnectionKind.Docker;

    public bool IsWsl => Kind == ConnectionKind.Wsl;

    /// <summary>A Git · Local repository needs only the repository path.</summary>
    public bool ShowsLocalShell => IsLocal && !OpensGitRepository;

    /// <summary>
    /// Git types replace the startup card with the repository-path card. The
    /// hidden startup command and keep-alive values still round-trip.
    /// </summary>
    public bool ShowsStartupOptions => !OpensGitRepository;

    /// <summary>
    /// Browsing lists directories over the connection target itself, so it
    /// needs the Git client and an endpoint the Git panel supports.
    /// </summary>
    public bool CanBrowseRepository => _gitClient is not null && (IsLocal || IsSsh);

    /// <summary>
    /// Whether the repository folder is chosen with the system's Open panel.
    /// A local repository is a folder on this computer, so the panel people
    /// already know chooses it, with its sidebar, recents and search. An SSH
    /// repository lives where that panel cannot see, so it is browsed on the
    /// host with Asura's own folder browser.
    /// </summary>
    public bool UsesSystemFolderPicker => IsLocal;

    public bool UsesSecretReference => Authentication is
        ConnectionAuthenticationChoice.Password or ConnectionAuthenticationChoice.PrivateKey;

    public bool UsesPassphraseReference => Authentication == ConnectionAuthenticationChoice.PrivateKey;

    public bool HasHostKeyReview => HostKeyReview is not null;

    public string HostKeyReviewTitle => HostKeyReview?.Disposition switch
    {
        SshHostKeyDisposition.Unknown => ConnectionsText.HostKeyReviewUnknownTitle,
        SshHostKeyDisposition.Changed => ConnectionsText.HostKeyReviewChangedTitle,
        SshHostKeyDisposition.Trusted => ConnectionsText.HostKeyReviewTrustedTitle,
        SshHostKeyDisposition.VerificationDisabled => ConnectionsText.HostKeyReviewVerificationDisabledTitle,
        _ => string.Empty,
    };

    public string TrustedHostKeyFingerprint => HostKeyReview?.Trusted?.Sha256Fingerprint
        ?? ConnectionsText.NoPreviouslyTrustedKey;

    public string TrustHostKeyLabel => HostKeyReview?.Disposition == SshHostKeyDisposition.Changed
        ? ConnectionsText.ReplaceTrustedKeyButton
        : ConnectionsText.TrustHostKeyButton;

    public bool CanTrustHostKey => !IsTesting
        && HostKeyReview?.Disposition is SshHostKeyDisposition.Unknown or SshHostKeyDisposition.Changed;

    public ConnectionEditorSaveRequest CreateSaveRequest() =>
        new(BuildProfile(), ExpectedRevision);

    public async Task TestAsync(CancellationToken cancellationToken)
    {
        if (IsTesting)
        {
            return;
        }

        ConnectionProfile profile;
        try
        {
            profile = BuildProfile();
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            TestStatus = CommonText.ValidationFailed;
            TestDetail = DescribeRefusal(
                exception,
                ConnectionsText.ConnectionTestRefusedFallback);
            ReportError(TestDetail, TestStatus);
            return;
        }

        // Diagnostics run against what opening will use: a reference profile
        // resolves to the referenced connection's endpoint and credentials.
        if (profile.HostConnectionId is not null)
        {
            var resolved = profile.ResolveHostConnection(
                id => _savedConnections.FirstOrDefault(saved => saved.Id == id));
            if (resolved is null)
            {
                TestStatus = CommonText.ValidationFailed;
                TestDetail = ConnectionsText.ReferencedConnectionNoLongerExists;
                return;
            }

            profile = resolved;
        }

        IsTesting = true;
        OnPropertyChanged(nameof(CanTrustHostKey));
        TestStatus = ConnectionsText.TestingConnectionStatus;
        TestDetail = ConnectionsText.ValidatingProfileDetail;
        Diagnostics.Clear();
        HostKeyReview = null;
        var progress = new Progress<ConnectionProgress>(item =>
        {
            if (IsTesting)
            {
                TestStatus = ProgressTitle(item.Stage);
                TestDetail = item.Message;
            }
        });
        try
        {
            if (_securityRuntime is not null)
            {
                await RunDiagnosticsAsync(profile, progress, cancellationToken);
                return;
            }

            var result = await _runtime.TestAsync(profile, progress, cancellationToken);
            switch (result)
            {
                case ConnectionRuntimeResult<ConnectionTestReport>.Success success:
                    TestStatus = success.Value.EndpointReached
                        ? ConnectionsText.ConnectionSucceededStatus
                        : ConnectionsText.ConfigurationValidatedStatus;
                    TestDetail = success.Value.Verification switch
                    {
                        ConnectionTestVerification.RuntimeAvailable =>
                            ConnectionsText.VerificationRuntimeAvailable,
                        ConnectionTestVerification.ConfigurationValidated =>
                            ConnectionsText.VerificationConfigurationValidatedTerminal,
                        ConnectionTestVerification.EndpointAuthenticated =>
                            ConnectionsText.VerificationEndpointAuthenticated,
                        ConnectionTestVerification.ContainerReachable =>
                            ConnectionsText.VerificationContainerReachable,
                        ConnectionTestVerification.DistributionReachable =>
                            ConnectionsText.VerificationDistributionReachable,
                        _ => throw new ArgumentOutOfRangeException(nameof(result)),
                    };
                    await ProbeGitRepositoryAsync(profile, cancellationToken);
                    break;
                case ConnectionRuntimeResult<ConnectionTestReport>.Failure failure:
                    TestStatus = CommonText.TestFailed;
                    TestDetail = $"{failure.Error.Message} {RecoveryText(failure.Error.RecoveryAction)}".Trim();
                    ReportError(TestDetail, TestStatus);
                    break;
                default:
                    throw new InvalidOperationException("The connection test result is invalid.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TestStatus = CommonText.TestCanceled;
            TestDetail = ConnectionsText.ConnectionTestCanceledDetail;
        }
        catch (Exception)
        {
            TestStatus = CommonText.TestFailed;
            TestDetail = ConnectionsText.ConnectionTestCouldNotFinish;
        }
        finally
        {
            IsTesting = false;
            OnPropertyChanged(nameof(CanTrustHostKey));
        }
    }

    public async Task TrustHostKeyAsync(CancellationToken cancellationToken)
    {
        if (_securityRuntime is null || HostKeyReview is not { } review || IsTesting)
        {
            return;
        }

        var action = review.RequiresExplicitReplacement
            ? SshHostKeyTrustAction.ReplaceChanged
            : SshHostKeyTrustAction.TrustNew;
        IsTesting = true;
        OnPropertyChanged(nameof(CanTrustHostKey));
        try
        {
            var result = await _securityRuntime.TrustSshHostKeyAsync(
                new SshHostKeyTrustRequest(review.Id, review.ConnectionId, action),
                cancellationToken);
            if (result is ConnectionRuntimeResult<SshHostKeyReview>.Failure failure)
            {
                TestStatus = ConnectionsText.HostKeyNotTrustedStatus;
                TestDetail = $"{failure.Error.Message} {RecoveryText(failure.Error.RecoveryAction)}".Trim();
                ReportError(TestDetail, TestStatus);
                return;
            }

            HostKeyReview = ((ConnectionRuntimeResult<SshHostKeyReview>.Success)result).Value;
            TestStatus = ConnectionsText.HostKeyTrustedStatus;
            TestDetail = ConnectionsText.HostKeyTrustedDetail;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TestStatus = ConnectionsText.HostKeyReviewCanceledStatus;
            TestDetail = ConnectionsText.HostKeyReviewCanceledDetail;
        }
        catch (Exception)
        {
            TestStatus = ConnectionsText.HostKeyNotTrustedStatus;
            TestDetail = ConnectionsText.HostKeyTrustCouldNotSave;
        }
        finally
        {
            IsTesting = false;
            OnPropertyChanged(nameof(CanTrustHostKey));
        }
    }

    private async Task RunDiagnosticsAsync(
        ConnectionProfile profile,
        IProgress<ConnectionProgress> progress,
        CancellationToken cancellationToken)
    {
        var result = await _securityRuntime!.DiagnoseAsync(profile, progress, cancellationToken);
        if (result is ConnectionRuntimeResult<ConnectionDiagnosticsReport>.Failure failure)
        {
            TestStatus = CommonText.TestFailed;
            TestDetail = $"{failure.Error.Message} {RecoveryText(failure.Error.RecoveryAction)}".Trim();
            ReportError(TestDetail, TestStatus);
            return;
        }

        var report = ((ConnectionRuntimeResult<ConnectionDiagnosticsReport>.Success)result).Value;
        foreach (var item in report.Items)
        {
            Diagnostics.Add(ConnectionDiagnosticItemViewModel.From(item));
        }

        HostKeyReview = report.HostKeyReview;
        if (report.Failure is { } diagnosticFailure)
        {
            TestStatus = diagnosticFailure.Code switch
            {
                ConnectionRuntimeErrorCode.UnknownHostKey => ConnectionsText.FailureUnknownHostKey,
                ConnectionRuntimeErrorCode.HostKeyChanged => ConnectionsText.FailureHostKeyChanged,
                ConnectionRuntimeErrorCode.AuthenticationRequired => ConnectionsText.FailureAuthenticationRequired,
                ConnectionRuntimeErrorCode.AuthenticationFailed => ConnectionsText.FailureAuthenticationFailed,
                ConnectionRuntimeErrorCode.PermissionDenied => ConnectionsText.FailurePermissionDenied,
                ConnectionRuntimeErrorCode.Timeout => ConnectionsText.FailureTimeout,
                ConnectionRuntimeErrorCode.Offline => ConnectionsText.FailureOffline,
                _ => ConnectionsText.FailureOther,
            };
            TestDetail = $"{diagnosticFailure.Message} {RecoveryText(diagnosticFailure.RecoveryAction)}".Trim();
            return;
        }

        TestStatus = report.Verification == ConnectionTestVerification.EndpointAuthenticated
            ? ConnectionsText.ConnectionSucceededStatus
            : ConnectionsText.TestPassedStatus;
        TestDetail = report.Verification switch
        {
            ConnectionTestVerification.EndpointAuthenticated => ConnectionsText.VerificationEndpointAuthenticated,
            ConnectionTestVerification.ContainerReachable => ConnectionsText.VerificationContainerReachable,
            ConnectionTestVerification.DistributionReachable => ConnectionsText.VerificationDistributionReachable,
            ConnectionTestVerification.RuntimeAvailable => ConnectionsText.VerificationRuntimeAvailable,
            ConnectionTestVerification.ConfigurationValidated => ConnectionsText.VerificationConfigurationValid,
            null => ConnectionsText.VerificationAllChecksPassed,
            _ => throw new ArgumentOutOfRangeException(nameof(report.Verification)),
        };
        await ProbeGitRepositoryAsync(profile, cancellationToken);
    }

    /// <summary>
    /// The saved connection a Git · SSH profile references, when one is
    /// chosen. The selection is honored even while the selector is hidden by a
    /// type switch only if the current type is still Git · SSH.
    /// </summary>
    private ConnectionProfile? ReferencedSshSource =>
        OpensGitRepository && IsSsh ? SelectedSavedSshSource.Profile : null;

    /// <summary>
    /// Why the form's values can't make a connection. A field's own message
    /// is shown as written; a profile rule's argument check is developer text,
    /// so it goes to diagnostics and the form says what to check instead.
    /// </summary>
    internal static string DescribeRefusal(Exception exception, string fallback) =>
        FailureReason.Refusal("connection.editor.refused", exception, fallback);

    private ConnectionProfile BuildProfile()
    {
        // A reference profile stores no endpoint or credentials of its own:
        // the stand-in endpoint satisfies the schema, and resolution swaps in
        // the referenced connection's endpoint at every use.
        var reference = ReferencedSshSource;
        var endpoint = reference is null
            ? BuildEndpoint()
            : ConnectionProfile.DelegatedSshEndpoint;
        var authentication = reference is null && Kind == ConnectionKind.Ssh
            ? BuildAuthentication()
            : new ConnectionAuthentication.None();
        var keepAlive = KeepAliveEnabled
            ? ConnectionKeepAlive.EnabledEvery(
                TimeSpan.FromSeconds(KeepAliveSeconds),
                KeepAliveFailures)
            : ConnectionKeepAlive.Disabled;
        var directory = OpensGitRepository
            ? Required(RepositoryPath, ConnectionsText.RepositoryPathRequired)
            : Optional(StartupDirectory);
        return new ConnectionProfile(
            _id,
            _schemaVersion,
            Required(Name, ConnectionsText.ConnectionNameRequired),
            endpoint,
            authentication,
            new ConnectionStartup(directory, _environment, SingleLineCommand()),
            keepAlive,
            reference is not null
                ? SshHostKeyPolicy.Strict
                : Kind == ConnectionKind.Ssh
                    ? HostKeyPolicy
                    : SshHostKeyPolicy.NotApplicable,
            _tags,
            OpensGitRepository ? PanelKind.Git : null,
            reference?.Id);
    }

    private ConnectionEndpoint BuildEndpoint() => Kind switch
    {
        ConnectionKind.Local => new ConnectionEndpoint.Local(Optional(LocalShell)),
        ConnectionKind.Ssh => new ConnectionEndpoint.Ssh(
            Required(Host, ConnectionsText.SshHostRequired),
            ValidPort(),
            Optional(Username)),
        ConnectionKind.Docker => new ConnectionEndpoint.Docker(
            Required(Container, ConnectionsText.DockerContainerRequired),
            Optional(DockerContext)),
        ConnectionKind.Wsl => new ConnectionEndpoint.Wsl(
            Required(Distribution, ConnectionsText.WslDistributionRequired),
            Optional(Username)),
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, null),
    };

    /// <summary>
    /// A picker over the connection described by the current fields, so the
    /// repository is browsed where it lives — the target host, not this
    /// machine. The probe profile needs only the endpoint and credentials;
    /// the connection name may still be blank while browsing.
    /// </summary>
    public GitRepositoryPickerViewModel CreateRepositoryPicker()
    {
        if (_gitClient is null)
        {
            throw FailureReason.Readable(new InvalidOperationException(
                ConnectionsText.GitUnavailableForBrowsing));
        }

        // A chosen saved connection is the endpoint: the browse probe uses it
        // directly, the same resolution every other use of the reference gets.
        var reference = ReferencedSshSource;
        var probe = new ConnectionProfile(
            _id,
            _schemaVersion,
            "Repository browse",
            reference?.Endpoint ?? BuildEndpoint(),
            reference is not null
                ? reference.Authentication
                : Kind == ConnectionKind.Ssh
                    ? BuildAuthentication()
                    : new ConnectionAuthentication.None(),
            ConnectionStartup.Default,
            ConnectionKeepAlive.Disabled,
            reference?.HostKeyPolicy
                ?? (Kind == ConnectionKind.Ssh ? HostKeyPolicy : SshHostKeyPolicy.NotApplicable));
        return new GitRepositoryPickerViewModel(_gitClient, probe, Optional(RepositoryPath));
    }

    /// <summary>
    /// After the endpoint diagnostics pass, a Git type also proves the
    /// repository itself opens on the target.
    /// </summary>
    private async Task ProbeGitRepositoryAsync(
        ConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        if (!OpensGitRepository
            || _gitClient is null
            || profile.Startup.Directory is not { } path)
        {
            return;
        }

        TestStatus = ConnectionsText.OpeningRepositoryStatus;
        TestDetail = ConnectionsText.ResolvingRepositoryDetail(path);
        var result = await _gitClient.OpenRepositoryAsync(profile, path, cancellationToken);
        if (result is GitResult<GitRepositoryHandle>.Failure failure)
        {
            TestStatus = ConnectionsText.RepositoryNotOpenedStatus;
            TestDetail = failure.Error.Message;
            ReportError(TestDetail, TestStatus);
            return;
        }

        var handle = ((GitResult<GitRepositoryHandle>.Success)result).Value;
        TestStatus = ConnectionsText.RepositoryOpenedStatus;
        TestDetail = ConnectionsText.RepositoryOpenedDetail(handle.WorkingTreeRoot);
    }

    private ConnectionAuthentication BuildAuthentication() => Authentication switch
    {
        ConnectionAuthenticationChoice.SystemConfiguration =>
            new ConnectionAuthentication.None(),
        ConnectionAuthenticationChoice.SshAgent => new ConnectionAuthentication.SshAgent(),
        ConnectionAuthenticationChoice.Password => new ConnectionAuthentication.Password(
            new SecretRef(Required(SecretReference, ConnectionsText.PasswordSecretReferenceRequired))),
        ConnectionAuthenticationChoice.PrivateKey => new ConnectionAuthentication.PrivateKey(
            new SecretRef(Required(SecretReference, ConnectionsText.PrivateKeySecretReferenceRequired)),
            Optional(PassphraseSecretReference) is { } passphrase
                ? new SecretRef(passphrase)
                : null),
        _ => throw new ArgumentOutOfRangeException(nameof(Authentication), Authentication, null),
    };

    private void LoadEndpoint(ConnectionEndpoint endpoint)
    {
        switch (endpoint)
        {
            case ConnectionEndpoint.Local local:
                _localShell = local.ShellPath ?? string.Empty;
                break;
            case ConnectionEndpoint.Ssh ssh:
                _host = ssh.Host;
                _port = ssh.Port;
                _username = ssh.Username ?? string.Empty;
                break;
            case ConnectionEndpoint.Docker docker:
                _container = docker.Container;
                _dockerContext = docker.Context ?? string.Empty;
                break;
            case ConnectionEndpoint.Wsl wsl:
                _distribution = wsl.Distribution;
                _username = wsl.Username ?? string.Empty;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private IReadOnlyList<SavedSshSourceOption> BuildSavedSshSources(
        IReadOnlyList<ConnectionProfile>? savedConnections)
    {
        var options = new List<SavedSshSourceOption> { SavedSshSourceOption.Manual };
        if (savedConnections is not null)
        {
            options.AddRange(savedConnections
                .Where(profile => profile.ConnectionKind == ConnectionKind.Ssh
                    && profile.Id != _id
                    && profile.HostConnectionId is null)
                .Select(profile => new SavedSshSourceOption(profile.Name, profile)));
        }

        return options.AsReadOnly();
    }

    private void LoadAuthentication(ConnectionAuthentication authentication)
    {
        switch (authentication)
        {
            case ConnectionAuthentication.None:
                _authentication = ConnectionAuthenticationChoice.SystemConfiguration;
                break;
            case ConnectionAuthentication.SshAgent:
                _authentication = ConnectionAuthenticationChoice.SshAgent;
                break;
            case ConnectionAuthentication.Password password:
                _authentication = ConnectionAuthenticationChoice.Password;
                _secretReference = password.PasswordSecret.Value;
                break;
            case ConnectionAuthentication.PrivateKey privateKey:
                _authentication = ConnectionAuthenticationChoice.PrivateKey;
                _secretReference = privateKey.PrivateKeySecret.Value;
                _passphraseSecretReference = privateKey.PassphraseSecret?.Value ?? string.Empty;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(authentication));
        }
    }

    /// <summary>
    /// The trimmed value, or a failure naming the field it came from — the
    /// property passed in — so the editor can show it under that field.
    /// </summary>
    private static string Required(
        string value,
        string requiredMessage,
        [CallerArgumentExpression(nameof(value))] string field = "")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw InvalidField.Exception(field, requiredMessage);
        }

        return value.Trim();
    }

    private static string? Optional(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private string? SingleLineCommand() => Optional(StartupCommand) is { } command
        && command.Any(char.IsControl)
            ? throw InvalidField.Exception(
                nameof(StartupCommand),
                ConnectionsText.StartupCommandSingleLine)
            : Optional(StartupCommand);

    private int ValidPort() => _unparsedPort is null && Port is >= 1 and <= 65535
        ? Port
        : throw InvalidField.Exception(nameof(Port), PortNumber.Requirement);

    private static string ProgressTitle(ConnectionProgressStage stage) => stage switch
    {
        ConnectionProgressStage.ValidatingProfile => ConnectionsText.ProgressValidatingProfile,
        ConnectionProgressStage.DetectingRuntime => ConnectionsText.ProgressDetectingRuntime,
        ConnectionProgressStage.ResolvingCredentials => ConnectionsText.ProgressCheckingCredentials,
        ConnectionProgressStage.BuildingLaunchPlan => ConnectionsText.ProgressBuildingLaunchPlan,
        ConnectionProgressStage.InspectingHostKey => ConnectionsText.ProgressInspectingHostKey,
        ConnectionProgressStage.Authenticating => ConnectionsText.ProgressAuthenticating,
        ConnectionProgressStage.ProbingEndpoint => ConnectionsText.ProgressProbingEndpoint,
        ConnectionProgressStage.Reconnecting => ConnectionsText.ProgressReconnecting,
        ConnectionProgressStage.Completed => ConnectionsText.ProgressTestComplete,
        _ => ConnectionsText.TestingConnectionStatus,
    };

    private static string RecoveryText(ConnectionRecoveryAction action) => action switch
    {
        ConnectionRecoveryAction.EditProfile => ConnectionsText.RecoveryEditProfile,
        ConnectionRecoveryAction.InstallRuntime => ConnectionsText.RecoveryInstallRuntime,
        ConnectionRecoveryAction.UnlockSecretVault => ConnectionsText.RecoveryUnlockSecretStore(PlatformTerms.SecretStore),
        ConnectionRecoveryAction.ProvideAuthentication => ConnectionsText.RecoveryProvideAuthentication,
        ConnectionRecoveryAction.ReviewHostKey => ConnectionsText.RecoveryReviewHostKey,
        ConnectionRecoveryAction.GrantPermission => ConnectionsText.RecoveryGrantPermission,
        ConnectionRecoveryAction.Retry or ConnectionRecoveryAction.Reconnect => CommonText.TryAgainSentence,
        ConnectionRecoveryAction.SelectContainer => ConnectionsText.RecoverySelectContainer,
        ConnectionRecoveryAction.SelectDistribution => ConnectionsText.RecoverySelectDistribution,
        _ => string.Empty,
    };
}
