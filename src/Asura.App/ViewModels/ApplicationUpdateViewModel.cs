using Asura.Application.ApplicationUpdates;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed class ApplicationUpdateViewModel : ObservableObject, IDisposable
{
    private readonly IApplicationUpdateService _updates;
    private readonly IUiThreadDispatcher _dispatcher;
    private readonly CancellationTokenSource _lifetime = new();
    private ApplicationUpdateSnapshot _snapshot;
    private bool _disposed;

    public ApplicationUpdateViewModel(
        IApplicationUpdateService updates,
        IUiThreadDispatcher dispatcher)
    {
        _updates = updates ?? throw new ArgumentNullException(nameof(updates));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _snapshot = updates.Snapshot;
        _updates.Changed += OnUpdateChanged;
    }

    public string Channel => _snapshot.Distribution.Source switch
    {
        DistributionSource.GitHubRelease =>
            SettingsText.AboutChannelGitHub(_snapshot.Distribution.Channel),
        DistributionSource.AppleAppStore => SettingsText.AboutChannelMacAppStore,
        DistributionSource.MicrosoftStore => SettingsText.AboutChannelMicrosoftStore,
        DistributionSource.LinuxPackageManager => SettingsText.AboutChannelLinuxPackageManager,
        _ => SettingsText.AboutChannelDevelopment,
    };

    public string Status => _snapshot.Stage switch
    {
        ApplicationUpdateStage.Unavailable when
            _snapshot.Error == ApplicationUpdateError.NotInstalledByVelopack =>
            SettingsText.AboutUpdateNotInstalledByInstaller,
        ApplicationUpdateStage.Unavailable =>
            SettingsText.AboutUpdateUnavailable,
        ApplicationUpdateStage.ManagedExternally =>
            SettingsText.AboutUpdateManagedExternally,
        ApplicationUpdateStage.Idle =>
            SettingsText.AboutUpdateIdle,
        ApplicationUpdateStage.Checking => SettingsText.AboutUpdateChecking,
        ApplicationUpdateStage.UpToDate => SettingsText.AboutUpToDate,
        ApplicationUpdateStage.Available =>
            SettingsText.AboutUpdateAvailable(_snapshot.AvailableVersion ?? string.Empty),
        ApplicationUpdateStage.Downloading =>
            SettingsText.AboutUpdateDownloading(
                _snapshot.AvailableVersion ?? string.Empty,
                PercentText.Format(_snapshot.DownloadProgress ?? 0)),
        ApplicationUpdateStage.ReadyToRestart =>
            SettingsText.AboutUpdateReady(_snapshot.AvailableVersion ?? string.Empty),
        ApplicationUpdateStage.PreparingToRestart =>
            SettingsText.AboutUpdatePreparingRestart,
        ApplicationUpdateStage.Failed => FailureStatus(_snapshot.Error),
        _ => SettingsText.AboutUpdateUnavailable,
    };

    public bool CanCheck => _snapshot.CanCheck;

    public bool CanDownload => _snapshot.CanDownload;

    public bool CanRestartToApply => _snapshot.CanRestartToApply;

    public bool IsPreparingToRestart =>
        _snapshot.Stage == ApplicationUpdateStage.PreparingToRestart;

    public bool IsDownloading =>
        _snapshot.Stage == ApplicationUpdateStage.Downloading;

    public int DownloadProgress => _snapshot.DownloadProgress ?? 0;

    /// <summary>
    /// Whether the workspaces rail offers the update: from the moment one is
    /// found until Asura restarts into it.
    /// </summary>
    public bool IsUpdateOffered => _snapshot.Stage is ApplicationUpdateStage.Available
        or ApplicationUpdateStage.Downloading
        or ApplicationUpdateStage.ReadyToRestart
        or ApplicationUpdateStage.PreparingToRestart;

    /// <summary>
    /// Whether the update button's one click is under way: the update is
    /// downloading, or Asura is getting ready to restart into it. The button
    /// turns a spinner meanwhile, so a click that starts a long download is
    /// seen to have done something.
    /// </summary>
    public bool IsUpdating => _snapshot.Stage is ApplicationUpdateStage.Downloading
        or ApplicationUpdateStage.PreparingToRestart;

    /// <summary>Whether the rail's update button can start the update now.</summary>
    public bool CanUpdateNow => _snapshot.CanDownload || _snapshot.CanRestartToApply;

    public string UpdateNowTip => _snapshot.Stage switch
    {
        ApplicationUpdateStage.Available or ApplicationUpdateStage.ReadyToRestart =>
            SettingsText.AboutUpdateNowTooltip(_snapshot.AvailableVersion ?? string.Empty),
        _ => Status,
    };

    /// <summary>
    /// The rail's one-click update: downloads the update if it isn't yet, then
    /// restarts into it. A failed or cancelled download stops before the restart.
    /// </summary>
    public async Task UpdateNowAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_updates.Snapshot.CanDownload)
        {
            await _updates.DownloadAsync(cancellationToken);
        }

        if (_updates.Snapshot.CanRestartToApply)
        {
            await _updates.RestartToApplyAsync();
        }
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _updates.CheckAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DownloadAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _updates.DownloadAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task RestartToApplyAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _updates.RestartToApplyAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _updates.Changed -= OnUpdateChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private async void OnUpdateChanged(
        object? sender,
        ApplicationUpdateSnapshot snapshot)
    {
        _ = sender;
        try
        {
            await _dispatcher.InvokeAsync(
                () => Apply(snapshot),
                _lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
    }

    private void Apply(ApplicationUpdateSnapshot snapshot)
    {
        _snapshot = snapshot;
        OnPropertyChanged(nameof(Channel));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CanDownload));
        OnPropertyChanged(nameof(CanRestartToApply));
        OnPropertyChanged(nameof(IsDownloading));
        OnPropertyChanged(nameof(IsPreparingToRestart));
        OnPropertyChanged(nameof(DownloadProgress));
        OnPropertyChanged(nameof(IsUpdateOffered));
        OnPropertyChanged(nameof(IsUpdating));
        OnPropertyChanged(nameof(CanUpdateNow));
        OnPropertyChanged(nameof(UpdateNowTip));
    }

    private static string FailureStatus(ApplicationUpdateError error) => error switch
    {
        ApplicationUpdateError.CheckFailed =>
            SettingsText.AboutUpdateCheckFailed,
        ApplicationUpdateError.DownloadFailed =>
            SettingsText.AboutUpdateDownloadFailed,
        ApplicationUpdateError.ApplyFailed =>
            SettingsText.AboutUpdateApplyFailed,
        _ => SettingsText.AboutUpdateFailed,
    };
}
