using Asura.Application;
using Asura.Core;

namespace Asura.SessionHost;

/// <summary>
/// An ended session has an identity and a final snapshot, but no runtime,
/// renderer, connection or typed operation ports. Lifecycle replay belongs
/// to HostedSession and remains available for a bounded number of closes.
/// </summary>
internal sealed class ClosedPanelSession(SessionDescriptor descriptor) : IPanelSession
{
    public SessionId Id => descriptor.Id;

    public PanelKind Kind => descriptor.Kind;

    public CapabilitySet Capabilities => descriptor.Capabilities;

    public ValueTask<PanelSessionSnapshot> SnapshotAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult(new PanelSessionSnapshot(
            descriptor.Lifecycle,
            descriptor.Health,
            false,
            descriptor.StatusDetail,
            descriptor.Failure));

    public IAsyncEnumerable<PanelSessionEvent> WatchAsync(long afterSequence, CancellationToken cancellationToken) =>
        AsyncEnumerable.Empty<PanelSessionEvent>();

    public ValueTask<PanelCloseOutcome> CloseAsync(PanelCloseMode mode, CancellationToken cancellationToken) =>
        ValueTask.FromResult(PanelCloseOutcome.AlreadyClosed);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
