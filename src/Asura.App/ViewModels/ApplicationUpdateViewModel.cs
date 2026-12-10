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
            $"Direct · GitHub · {_snapshot.Distribution.Channel}",
        DistributionSource.AppleAppStore => "Mac App Store",
        DistributionSource.MicrosoftStore => "Microsoft Store",
        DistributionSource.LinuxPackageManager => "Linux package manager",
        _ => "Development build",
    };

    public string Status => _snapshot.Stage switch
    {
        ApplicationUpdateStage.Unavailable when
            _snapshot.Error == ApplicationUpdateError.NotInstalledByVelopack =>
            "This copy of Asura wasn't installed with the Asura installer, so it can't update itself. Download the latest version instead.",
        ApplicationUpdateStage.Unavailable =>
            "Updates are unavailable for this build.",
        ApplicationUpdateStage.ManagedExternally =>
            "Your install source checks, downloads, and applies updates.",
        ApplicationUpdateStage.Idle =>
            "No check has run yet. Asura checks shortly after it starts, then every few hours.",
        ApplicationUpdateStage.Checking => "Checking for updates…",
        ApplicationUpdateStage.UpToDate => "Asura is up to date.",
        ApplicationUpdateStage.Available =>
            $"Version {_snapshot.AvailableVersion} is available.",
        ApplicationUpdateStage.Downloading =>
            $"Downloading version {_snapshot.AvailableVersion} · {PercentText.Format(_snapshot.DownloadProgress ?? 0)}",
        ApplicationUpdateStage.ReadyToRestart =>
            $"Version {_snapshot.AvailableVersion} is ready. Restart to apply it.",
        ApplicationUpdateStage.PreparingToRestart =>
            "Closing sessions and saving workspace state before restarting…",
        ApplicationUpdateStage.Failed => FailureStatus(_snapshot.Error),
        _ => "Updates are unavailable for this build.",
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
            $"Update to version {_snapshot.AvailableVersion} and restart",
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
            "The update check failed. Check your connection and try again.",
        ApplicationUpdateError.DownloadFailed =>
            "The update download failed. Try the download again.",
        ApplicationUpdateError.ApplyFailed =>
            "Asura couldn't restart to finish the update, so the update wasn't applied. Try again.",
        _ => "Asura couldn't update. Try again.",
    };
}
