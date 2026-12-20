using Asura.Application;
using Asura.Core;

namespace Asura.Monitoring.Tests;

public sealed class TargetStatisticsTests
{
    [Theory]
    [InlineData("2", 2, 100d)]
    [InlineData("4", 4, 50d)]
    [InlineData("invalid", null, null)]
    [InlineData("0", null, null)]
    public async Task IsolatedLocalUsesOnlyGuestFacts(string capacity, int? expectedCount, double? expectedCpu)
    {
        var executor = new GuestExecutor(capacity);
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch.AddDays(1));
        using var factory = new SystemMonitorPanelSessionFactory(executor, clock, localRunsOnDesktop: false);
        await using var statistics = await factory.CreateStatisticsAsync(SessionId.New(), CancellationToken.None);
        await using var processes = await factory.CreateProcessMonitorAsync(SessionId.New(), CancellationToken.None);

        var first = await statistics.ReadStatisticsAsync(CancellationToken.None);
        Assert.True(first.IsSuccess);
        Assert.Null(first.Value!.ObservedCpuPercent);
        clock.Advance(TimeSpan.FromSeconds(1));

        var second = await statistics.ReadStatisticsAsync(CancellationToken.None);
        Assert.True(second.IsSuccess);
        Assert.Equal(expectedCount, second.Value!.LogicalProcessorCount);
        Assert.Equal(expectedCpu, second.Value.ObservedCpuPercent);
        Assert.Equal(77, second.Value.NetworkReceivedBytesPerSecond);
        Assert.Equal(99, second.Value.NetworkSentBytesPerSecond);
        var listing = await processes.ListProcessesAsync(new ProcessMonitorQuery(), CancellationToken.None);
        var process = Assert.Single(listing.Value!.Processes);
        Assert.Equal(Environment.ProcessId, process.ProcessId);
        Assert.False(process.IsAsura);
        Assert.Equal(expectedCpu, process.CpuPercent);
        Assert.Equal(["ps", "getconf", "cat", "ps", "cat"], executor.Commands);
    }

    private sealed class GuestExecutor(string capacity) : IConnectionCommandExecutor
    {
        public List<string> Commands { get; } = [];
        private int _sample;

        public ValueTask<ConnectionCommandResult> ExecuteAsync(
            ConnectionCommand request,
            CancellationToken cancellationToken)
        {
            Commands.Add(request.Executable);
            var output = request.Executable switch
            {
                "ps" => FormattableString.Invariant(
                    $"{Environment.ProcessId} 12 00:0{2 * ++_sample} 00:1{_sample} guest"),
                "getconf" => capacity,
                "cat" => FormattableString.Invariant($"eth0: {77 * _sample} 0 0 0 0 0 0 0 {99 * _sample} 0 0 0 0 0 0 0"),
                _ => throw new InvalidOperationException(),
            };
            return ValueTask.FromResult(new ConnectionCommandResult(ConnectionCommandOutcome.Exited, 0, output));
        }

        public ValueTask<ConnectionBinaryCommandResult> ExecuteBinaryAsync(
            ConnectionBinaryCommand request,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<ConnectionStreamingCommandResult<T>> ExecuteStreamingAsync<T>(
            ConnectionBinaryCommand request,
            Func<Stream, CancellationToken, ValueTask<T>> consumeOutput,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
