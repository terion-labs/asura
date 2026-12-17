using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Each source contributes at most once to each count. For example, an
/// agent waiting for input can still have a running child and an unseen result.
/// </summary>
public readonly record struct ActivitySummary(
    int Running = 0,
    int Blocked = 0,
    int Failed = 0,
    int Completed = 0,
    int Recent = 0,
    int? Progress = null,
    bool Animate = false,
    int Paused = 0)
{
    internal ActivityMark Mark => this switch
    {
        { Blocked: > 0 } => ActivityMark.NeedsInput,
        { Failed: > 0 } => ActivityMark.Failed,
        { Running: > 0 } => ActivityMark.Running,
        { Paused: > 0 } => ActivityMark.Paused,
        { Completed: > 0 } => ActivityMark.Completed,
        { Recent: > 0 } => ActivityMark.RecentOutput,
        _ => ActivityMark.None,
    };

    public bool HasMark => Mark != ActivityMark.None;

    public string Description
    {
        get
        {
            if (Mark == ActivityMark.None)
            {
                return string.Empty;
            }

            var labels = new List<string>(6);
            Add(Blocked, ShellText.ActivityNeedsInput);
            Add(Failed, ShellText.StateFailed);
            Add(Running, WorkspacesText.RailStatusRunning);
            Add(Paused, ShellText.ActivityPaused);
            Add(Completed, FilesText.TransferStageCompleted);
            Add(Recent, ShellText.ActivityRecentOutput);
            if (Progress is { } percent)
            {
                labels.Add(PercentText.Format(percent));
            }

            return string.Join(" · ", labels);

            void Add(int count, string label)
            {
                if (count > 0)
                {
                    labels.Add($"{label} ({count.ToString(CultureInfo.CurrentCulture)})");
                }
            }
        }
    }

    internal string Describe(string name) =>
        Mark == ActivityMark.None ? name : $"{name} · {Description}";

    internal ActivitySummary Combine(ActivitySummary other)
    {
        if (other.Mark == ActivityMark.None)
        {
            return this;
        }

        if (Mark == ActivityMark.None)
        {
            return other;
        }

        // Percentages have no common denominator. Never let one panel's
        // percentage describe several jobs.
        var progress = Running + other.Running + Paused + other.Paused == 1
            ? Progress ?? other.Progress
            : null;
        return new(
            Running + other.Running,
            Blocked + other.Blocked,
            Failed + other.Failed,
            Completed + other.Completed,
            Recent + other.Recent,
            progress,
            Animate || other.Animate,
            Paused + other.Paused);
    }
}

internal enum ActivityMark
{
    None,
    NeedsInput,
    Failed,
    Running,
    Paused,
    Completed,
    RecentOutput,
}

/// <summary>
/// Explicit operations owned by a panel. Only the shell's presentation
/// clock asks for a snapshot. Cancellation ends work without a result.
/// </summary>
internal sealed class ForegroundActivity
{
    private static readonly TimeSpan RevealDelay = TimeSpan.FromMilliseconds(400);
    private int _count;
    private DateTimeOffset _started;
    private bool _completed;
    private bool _failed;

    public void Start(DateTimeOffset now)
    {
        if (_count++ == 0)
        {
            _started = now;
        }
    }

    public void End(bool? succeeded)
    {
        if (_count > 0)
        {
            _count--;
        }

        _completed |= succeeded is true;
        _failed |= succeeded is false;
    }

    public ActivitySummary Snapshot(
        DateTimeOffset now,
        bool isVisible,
        bool blocked = false,
        int? progress = null)
    {
        if (isVisible)
        {
            _completed = false;
            _failed = false;
        }

        var running = _count > 0 && !blocked && now - _started >= RevealDelay;
        return new(
            Running: running ? 1 : 0,
            Blocked: blocked ? 1 : 0,
            Failed: _failed ? 1 : 0,
            Completed: _completed ? 1 : 0,
            Progress: running && _count == 1 ? progress : null,
            Animate: running);
    }
}
