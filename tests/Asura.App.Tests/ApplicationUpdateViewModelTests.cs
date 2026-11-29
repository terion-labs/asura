using Asura.App;
using Asura.App.ViewModels;
using Asura.Application.ApplicationUpdates;

namespace Asura.App.Tests;

public sealed class ApplicationUpdateViewModelTests
{
    [Fact]
    public void Direct_update_moves_from_available_to_ready()
    {
        var service = new FakeApplicationUpdates();
        using var viewModel = new ApplicationUpdateViewModel(
            service,
            new ImmediateDispatcher());

        service.Set(ApplicationUpdateStage.Available, "1.4.0");

        Assert.True(viewModel.CanDownload);
        Assert.Contains("1.4.0", viewModel.Status, StringComparison.Ordinal);

        service.Set(
            ApplicationUpdateStage.ReadyToRestart,
            "1.4.0",
            downloadProgress: 100);

        Assert.True(viewModel.CanRestartToApply);
        Assert.False(viewModel.CanDownload);
        Assert.Contains("Restart", viewModel.Status, StringComparison.Ordinal);

        service.Set(ApplicationUpdateStage.PreparingToRestart, "1.4.0");

        Assert.True(viewModel.IsPreparingToRestart);
        Assert.False(viewModel.CanRestartToApply);
        Assert.False(viewModel.CanCheck);
        Assert.Contains("Closing sessions", viewModel.Status, StringComparison.Ordinal);

        service.Set(ApplicationUpdateStage.Failed, "1.4.0");
        Assert.False(viewModel.IsPreparingToRestart);
    }

    [Fact]
    public async Task The_rail_offers_a_found_update_and_installs_it_in_one_click()
    {
        var service = new FakeApplicationUpdates();
        using var viewModel = new ApplicationUpdateViewModel(
            service,
            new ImmediateDispatcher());
        Assert.False(viewModel.IsUpdateOffered);

        service.Set(ApplicationUpdateStage.Available, "1.4.0");

        Assert.True(viewModel.IsUpdateOffered);
        Assert.True(viewModel.CanUpdateNow);
        Assert.Equal("Update to version 1.4.0 and restart", viewModel.UpdateNowTip);
        Assert.False(viewModel.IsUpdating);

        await viewModel.UpdateNowAsync(CancellationToken.None);

        Assert.Equal(["download", "restart"], service.Calls);
        Assert.True(viewModel.IsUpdateOffered);
    }

    [Fact]
    public async Task A_download_that_fails_does_not_restart()
    {
        var service = new FakeApplicationUpdates { DownloadFails = true };
        using var viewModel = new ApplicationUpdateViewModel(
            service,
            new ImmediateDispatcher());
        service.Set(ApplicationUpdateStage.Available, "1.4.0");

        await viewModel.UpdateNowAsync(CancellationToken.None);

        Assert.Equal(["download"], service.Calls);
        Assert.False(viewModel.IsUpdateOffered);
    }

    [Fact]
    public void While_the_update_downloads_the_button_waits_and_says_how_far_it_is()
    {
        var service = new FakeApplicationUpdates();
        using var viewModel = new ApplicationUpdateViewModel(
            service,
            new ImmediateDispatcher());

        service.Set(ApplicationUpdateStage.Downloading, "1.4.0", downloadProgress: 42);

        Assert.True(viewModel.IsUpdateOffered);
        Assert.False(viewModel.CanUpdateNow);
        Assert.Equal("Downloading version 1.4.0 · 42%", viewModel.UpdateNowTip);
        Assert.True(viewModel.IsUpdating);

        service.Set(ApplicationUpdateStage.PreparingToRestart, "1.4.0");
        Assert.True(viewModel.IsUpdating);
    }

    [Theory]
    [InlineData(DistributionSource.AppleAppStore, "Mac App Store")]
    [InlineData(DistributionSource.MicrosoftStore, "Microsoft Store")]
    [InlineData(DistributionSource.LinuxPackageManager, "Linux package manager")]
    public void Managed_distribution_uses_its_own_update_source(DistributionSource source, string channel)
    {
        var distribution = new DistributionIdentity(
            source,
            ApplicationUpdateStrategy.PlatformManaged,
            "osx-arm64-stable");
        using var viewModel = new ApplicationUpdateViewModel(
            new PassiveApplicationUpdateService(distribution),
            new ImmediateDispatcher());

        Assert.Equal(channel, viewModel.Channel);
        Assert.False(viewModel.CanCheck);
        Assert.False(viewModel.CanDownload);
        Assert.False(viewModel.CanRestartToApply);
        Assert.Contains("install source", viewModel.Status, StringComparison.Ordinal);
    }

    private sealed class ImmediateDispatcher : IUiThreadDispatcher
    {
        public Task InvokeAsync(Action action, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            action();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeApplicationUpdates : IApplicationUpdateService
    {
        private static readonly DistributionIdentity DirectDistribution = new(
            DistributionSource.GitHubRelease,
            ApplicationUpdateStrategy.Velopack,
            "osx-arm64-stable");

        public event EventHandler<ApplicationUpdateSnapshot>? Changed;

        public ApplicationUpdateSnapshot Snapshot { get; private set; } = new(
            DirectDistribution,
            ApplicationUpdateStage.Idle);

        public List<string> Calls { get; } = [];

        public bool DownloadFails { get; init; }

        public Task CheckAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task DownloadAsync(CancellationToken cancellationToken)
        {
            Calls.Add("download");
            Set(
                DownloadFails
                    ? ApplicationUpdateStage.Failed
                    : ApplicationUpdateStage.ReadyToRestart,
                Snapshot.AvailableVersion ?? string.Empty);
            return Task.CompletedTask;
        }

        public Task RestartToApplyAsync()
        {
            Calls.Add("restart");
            return Task.CompletedTask;
        }

        public void Set(
            ApplicationUpdateStage stage,
            string version,
            int? downloadProgress = null)
        {
            Snapshot = new(
                DirectDistribution,
                stage,
                version,
                downloadProgress);
            Changed?.Invoke(this, Snapshot);
        }
    }
}
