namespace Asura.Terminal;

/// <summary>
/// One dormant timer for all sessions. It wakes for expiring evidence or a
/// pending progress update, with no periodic work for idle or silent PTYs.
/// </summary>
internal sealed class TerminalActivityClock : IDisposable
{
    internal static TerminalActivityClock Shared { get; } = new(TimeProvider.System);

    private readonly Lock _gate = new();
    private readonly Dictionary<TerminalActivityTracker, DateTimeOffset> _deadlines = [];
    private readonly ITimer _timer;

    internal TerminalActivityClock(TimeProvider time)
    {
        Time = time;
        _timer = time.CreateTimer(
            static state => ((TerminalActivityClock)state!).Wake(),
            this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    internal TimeProvider Time { get; }

    internal void Schedule(TerminalActivityTracker tracker, DateTimeOffset deadline)
    {
        lock (_gate)
        {
            _deadlines[tracker] = deadline;
            Arm();
        }
    }

    internal void Cancel(TerminalActivityTracker tracker)
    {
        lock (_gate)
        {
            if (_deadlines.Remove(tracker))
            {
                Arm();
            }
        }
    }

    private void Arm()
    {
        var delay = _deadlines.Count == 0
            ? Timeout.InfiniteTimeSpan
            : TimeSpan.FromMilliseconds(
                Math.Clamp(Math.Ceiling((_deadlines.Values.Min() - Time.GetUtcNow()).TotalMilliseconds), 1, 60_000));
        _timer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void Wake()
    {
        List<TerminalActivityTracker> due = [];
        lock (_gate)
        {
            var now = Time.GetUtcNow();
            foreach (var (tracker, deadline) in _deadlines)
            {
                if (deadline <= now)
                {
                    _deadlines.Remove(tracker);
                    due.Add(tracker);
                }
            }

            Arm();
        }

        foreach (var tracker in due)
        {
            tracker.Tick();
        }
    }

    public void Dispose() => _timer.Dispose();
}
