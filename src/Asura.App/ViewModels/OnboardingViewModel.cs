using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Presents truthful local first-run checks and owns only the explicit completion marker.
/// Definition import and history-retention mutations continue through their existing workflows.
/// </summary>
public sealed class OnboardingViewModel : ObservableObject, IDisposable
{
    public const int CurrentVersion = 1;

    private readonly IOnboardingProgressStore _progressStore;
    private readonly Func<ConnectionProfile?> _localConnection;
    private readonly IConnectionRuntime _connectionRuntime;
    private readonly SecretVaultAvailability _vaultAvailability;
    private readonly IUiThreadDispatcher _uiThreadDispatcher;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly object _startGate = new();
    private OnboardingProgress? _progress;
    private Task _initialization = Task.CompletedTask;
    private bool _started;
    private bool _reviewRequested;
    private bool _isVisible;
    private bool _isBusy;
    private bool _hasFailure;
    private string _statusMessage = SettingsText.OnboardingCheckingSetup;
    private string _localTerminalState = SettingsText.OnboardingCheckingState;
    private string _localTerminalDetail = SettingsText.OnboardingCheckingShell;
    private string _credentialVaultState = SettingsText.OnboardingCheckingState;
    private string _credentialVaultDetail =
        SettingsText.OnboardingCheckingVault;
    private bool _disposed;

    public OnboardingViewModel(
        IOnboardingProgressStore progressStore,
        IDefinitionCatalog catalog,
        IConnectionRuntime connectionRuntime,
        SecretVaultAvailability vaultAvailability,
        IUiThreadDispatcher? uiThreadDispatcher = null)
        : this(
            progressStore,
            () => catalog?.Snapshot.VisibleIn(workspace: null).Connections
                .Select(item => item.Value)
                .FirstOrDefault(item => item.Endpoint is ConnectionEndpoint.Local),
            connectionRuntime,
            vaultAvailability,
            uiThreadDispatcher)
    {
        ArgumentNullException.ThrowIfNull(catalog);
    }

    internal OnboardingViewModel(
        IOnboardingProgressStore progressStore,
        Func<ConnectionProfile?> localConnection,
        IConnectionRuntime connectionRuntime,
        SecretVaultAvailability vaultAvailability,
        IUiThreadDispatcher? uiThreadDispatcher = null)
    {
        _progressStore = progressStore ?? throw new ArgumentNullException(nameof(progressStore));
        _localConnection = localConnection
            ?? throw new ArgumentNullException(nameof(localConnection));
        _connectionRuntime = connectionRuntime
            ?? throw new ArgumentNullException(nameof(connectionRuntime));
        _vaultAvailability = vaultAvailability
            ?? throw new ArgumentNullException(nameof(vaultAvailability));
        _uiThreadDispatcher = uiThreadDispatcher ?? AvaloniaUiThreadDispatcher.Instance;
    }

    public Task Initialization
    {
        get
        {
            lock (_startGate)
            {
                return _initialization;
            }
        }
    }

    public bool IsVisible
    {
        get => _isVisible;
        private set
        {
            if (SetProperty(ref _isVisible, value))
            {
                OnPropertyChanged(nameof(CanInteract));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(CanFinish));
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
                OnPropertyChanged(nameof(CanInteract));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(CanFinish));
            }
        }
    }

    public bool HasFailure
    {
        get => _hasFailure;
        private set
        {
            if (SetProperty(ref _hasFailure, value))
            {
                OnPropertyChanged(nameof(CanRetry));
            }
        }
    }

    public bool CanInteract => IsVisible && !IsBusy;

    public bool CanRetry => IsVisible && HasFailure && !IsBusy;

    public bool CanFinish => IsVisible && _progress is not null && !IsBusy;

    public string Title => _reviewRequested ? SettingsText.OnboardingReviewTitle : SettingsText.OnboardingWelcomeTitle;

    public string Introduction => _reviewRequested
        ? SettingsText.OnboardingReviewIntroduction
        : SettingsText.OnboardingWelcomeIntroduction;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string LocalTerminalState
    {
        get => _localTerminalState;
        private set => SetProperty(ref _localTerminalState, value);
    }

    public string LocalTerminalDetail
    {
        get => _localTerminalDetail;
        private set => SetProperty(ref _localTerminalDetail, value);
    }

    public string CredentialVaultState
    {
        get => _credentialVaultState;
        private set => SetProperty(ref _credentialVaultState, value);
    }

    public string CredentialVaultDetail
    {
        get => _credentialVaultDetail;
        private set => SetProperty(ref _credentialVaultDetail, value);
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_startGate)
        {
            if (_started)
            {
                return;
            }

            _started = true;
            _initialization = RefreshAsync(_lifetime.Token);
        }
    }

    public void ShowReview()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _reviewRequested = true;
        IsVisible = true;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Introduction));
        OnPropertyChanged(nameof(CanInteract));
        OnPropertyChanged(nameof(CanFinish));
        if (!_started)
        {
            Start();
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);
        try
        {
            await _operationGate.WaitAsync(operation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await PublishAsync(() =>
            {
                IsBusy = true;
                HasFailure = false;
                StatusMessage = SettingsText.OnboardingCheckingSetup;
            }, operation.Token).ConfigureAwait(false);

            var progress = await _progressStore.ReadAsync(operation.Token).ConfigureAwait(false);
            var localTerminal = await InspectLocalTerminalAsync(operation.Token)
                .ConfigureAwait(false);
            var vault = InspectCredentialVault();
            await PublishAsync(() =>
            {
                LocalTerminalState = localTerminal.State;
                LocalTerminalDetail = localTerminal.Detail;
                CredentialVaultState = vault.State;
                CredentialVaultDetail = vault.Detail;
                if (!progress.IsSuccess)
                {
                    _progress = null;
                    IsVisible = true;
                    HasFailure = true;
                    StatusMessage = SettingsText.OnboardingLoadFailed;
                    OnPropertyChanged(nameof(CanFinish));
                    return;
                }

                _progress = progress.Value!;
                IsVisible = _reviewRequested
                    || _progress.CompletedVersion < CurrentVersion;
                HasFailure = localTerminal.HasFailure || vault.HasFailure;
                StatusMessage = HasFailure
                    ? SettingsText.OnboardingNeedsAttention
                    : _progress.CompletedVersion >= CurrentVersion
                        ? SettingsText.OnboardingSetupReady
                        : SettingsText.OnboardingNothingAccessed;
                OnPropertyChanged(nameof(CanInteract));
                OnPropertyChanged(nameof(CanFinish));
            }, operation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            try
            {
                await PublishAsync(() =>
                {
                    _progress = null;
                    IsVisible = true;
                    HasFailure = true;
                    StatusMessage = SettingsText.OnboardingCheckFailed;
                    OnPropertyChanged(nameof(CanFinish));
                }, operation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (operation.IsCancellationRequested)
            {
            }
        }
        finally
        {
            try
            {
                await PublishAsync(() => IsBusy = false, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            finally
            {
                _operationGate.Release();
            }
        }
    }

    public async Task CompleteAsync(CancellationToken cancellationToken)
    {
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);
        try
        {
            await _operationGate.WaitAsync(operation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            return;
        }

        try
        {
            var progress = _progress;
            if (progress is null)
            {
                await PublishAsync(() =>
                {
                    HasFailure = true;
                    StatusMessage = SettingsText.OnboardingStillLoading;
                }, operation.Token).ConfigureAwait(false);
                return;
            }

            await PublishAsync(() =>
            {
                IsBusy = true;
                HasFailure = false;
                StatusMessage = SettingsText.OnboardingSaving;
            }, operation.Token).ConfigureAwait(false);
            var result = await _progressStore.CompleteAsync(
                    CurrentVersion,
                    progress.Revision,
                    operation.Token)
                .ConfigureAwait(false);
            await PublishAsync(() =>
            {
                if (!result.IsSuccess)
                {
                    HasFailure = true;
                    StatusMessage = SettingsText.OnboardingSaveStepFailed;
                    return;
                }

                _progress = result.Value!;
                _reviewRequested = false;
                IsVisible = false;
                StatusMessage = SettingsText.OnboardingSetupReady;
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Introduction));
                OnPropertyChanged(nameof(CanInteract));
                OnPropertyChanged(nameof(CanFinish));
            }, operation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            try
            {
                await PublishAsync(() =>
                {
                    HasFailure = true;
                    StatusMessage = SettingsText.OnboardingSaveStepFailedNothingChanged;
                }, operation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (operation.IsCancellationRequested)
            {
            }
        }
        finally
        {
            try
            {
                await PublishAsync(() => IsBusy = false, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            finally
            {
                _operationGate.Release();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private async Task<PrerequisitePresentation> InspectLocalTerminalAsync(
        CancellationToken cancellationToken)
    {
        var local = _localConnection();
        if (local is null)
        {
            return new(
                CommonText.NeedsAttention,
                SettingsText.OnboardingNoLocalTerminal,
                HasFailure: true);
        }

        var result = await _connectionRuntime.TestAsync(
                local,
                progress: null,
                cancellationToken)
            .ConfigureAwait(false);
        return result switch
        {
            ConnectionRuntimeResult<ConnectionTestReport>.Success =>
                new(
                    CommonText.Ready,
                    SettingsText.OnboardingShellAvailable,
                    HasFailure: false),
            ConnectionRuntimeResult<ConnectionTestReport>.Failure failure =>
                new(
                    CommonText.NeedsAttention,
                    SettingsText.OnboardingShellFailed(failure.Error.Message),
                    HasFailure: true),
            _ => throw new InvalidOperationException(
                "The local terminal check returned an invalid result."),
        };
    }

    private PrerequisitePresentation InspectCredentialVault()
    {
        if (_vaultAvailability.CanPersist)
        {
            return new(
                CommonText.Ready,
                _vaultAvailability.Persistence == SecretVaultPersistenceKind.PassphraseProtectedPersistent
                    ? SettingsText.OnboardingVaultPassphrase
                    : SettingsText.OnboardingVaultSystem,
                HasFailure: false);
        }

        return _vaultAvailability.Persistence == SecretVaultPersistenceKind.MemoryOnly
            ? new(
                SettingsText.OnboardingVaultMemoryOnly,
                SettingsText.OnboardingVaultMemoryOnlyDetail,
                HasFailure: true)
            : new(
                CommonText.Unavailable,
                SettingsText.OnboardingVaultUnavailableDetail,
                HasFailure: true);
    }

    private Task PublishAsync(Action action, CancellationToken cancellationToken) =>
        _uiThreadDispatcher.InvokeAsync(
            () =>
            {
                if (!_disposed)
                {
                    action();
                }
            },
            cancellationToken);

    private sealed record PrerequisitePresentation(
        string State,
        string Detail,
        bool HasFailure);
}
