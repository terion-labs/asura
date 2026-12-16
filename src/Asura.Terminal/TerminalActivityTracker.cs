using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using Asura.Application;

namespace Asura.Terminal;

/// <summary>
/// Live observations for one PTY, independent of renderer attachment, the
/// close policy and screen snapshots. The producer never waits for a reader.
/// </summary>
internal sealed class TerminalActivityTracker : IDisposable
{
    private const int MaximumRecords = 256;
    private static readonly TimeSpan OutputSilence = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan SustainedOutput = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, ProgramEntry> _programs = new(StringComparer.Ordinal);
    private readonly List<Channel<TerminalActivitySnapshot>> _readers = [];
    private readonly TerminalActivityClock _clock;
    private readonly TimeProvider _time;
    private readonly DateTimeOffset _startupUntil;
    private TerminalActivitySnapshot _current = new(0, []);
    private TerminalActivityRecord? _interactive;
    private TerminalActivityRecord? _command;
    private TerminalActivityRecord? _outcome;
    private TerminalActivityRecord? _progress;
    private TerminalActivityRecord? _output;
    private DateTimeOffset _interactiveExpiry;
    private DateTimeOffset _firstOutput;
    private DateTimeOffset _lastOutput;
    private DateTimeOffset _nextProgress;
    private DateTimeOffset _scheduled = DateTimeOffset.MaxValue;
    private long _observation;
    private long _promptRevision;
    private bool _dirty;
    private bool _exited;
    private volatile bool _disposed;
    private bool _sawPrompt;
    private bool _receivedProgramStatus;
    private bool _commandReported;

    internal TerminalActivityTracker(TerminalActivityClock? clock = null)
    {
        _clock = clock ?? TerminalActivityClock.Shared;
        _time = _clock.Time;
        _startupUntil = _time.GetUtcNow().AddSeconds(1);
    }

    internal async IAsyncEnumerable<TerminalActivitySnapshot> WatchAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var channel = Channel.CreateBounded<TerminalActivitySnapshot>(
            new BoundedChannelOptions(32)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                AllowSynchronousContinuations = false,
            });
        TerminalActivitySnapshot initial;
        lock (_gate)
        {
            if (_disposed)
            {
                yield break;
            }

            Refresh(_time.GetUtcNow(), flush: true);
            initial = _current with { IsInitial = true };
            _readers.Add(channel);
        }

        try
        {
            yield return initial;
            var previous = initial.Revision;
            await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_disposed)
                {
                    yield break;
                }

                if (update.Revision <= previous)
                {
                    continue;
                }

                if (update.Revision == previous + 1)
                {
                    previous = update.Revision;
                    yield return update;
                    continue;
                }

                // A stalled consumer exhausted its private buffer. Discard stale
                // transitions and resume from a full, silent baseline.
                lock (_gate)
                {
                    initial = _current with { IsInitial = true };
                }

                previous = initial.Revision;
                yield return initial;
            }
        }
        finally
        {
            lock (_gate)
            {
                _readers.Remove(channel);
            }
        }
    }

    internal void Program(TerminalProgramReport report)
    {
        lock (_gate)
        {
            // The process observer can run just before the reader drains the
            // final PTY bytes. Keep explicit outcomes, never resurrect work.
            if (_disposed || (_exited && report.State is not ("done" or "error")))
            {
                return;
            }

            var now = _time.GetUtcNow();
            _receivedProgramStatus = true;
            _commandReported = true;
            _output = null;
            _progress = null;
            if (report.State is "clear")
            {
                RemoveSubtree(report.Id);
                Publish(now);
                return;
            }

            var state = report.State switch
            {
                "working" => TerminalActivityState.Working,
                "idle" => TerminalActivityState.Idle,
                "blocked" => TerminalActivityState.Blocked,
                "error" => TerminalActivityState.Error,
                "done" => TerminalActivityState.Done,
                _ => throw new ArgumentOutOfRangeException(nameof(report)),
            };
            _programs.TryGetValue(report.Id, out var existing);
            if (existing is null && _programs.Count == MaximumRecords)
            {
                var oldest = _programs.Values.MinBy(static entry => entry.Observed)!;
                _programs.Remove(oldest.Record.Id);
            }

            var previous = existing?.Record;
            var sameState = previous is { IsLive: true } && previous.State == state
                && string.Equals(previous.Kind, report.Kind, StringComparison.Ordinal)
                && string.Equals(previous.App, report.App, StringComparison.Ordinal);
            var record = new TerminalActivityRecord(
                report.Id,
                state,
                TerminalActivitySource.Program,
                sameState ? previous!.Revision : _current.Revision + 1,
                sameState ? previous!.ChangedAtUtc : now,
                report.Progress,
                report.App,
                report.Title,
                report.Message,
                report.Kind,
                IsLive: !_exited);
            _programs[report.Id] = new ProgramEntry(++_observation, record);
            if (previous != record)
            {
                Publish(now, coalesce: sameState);
            }
        }
    }

    private void RemoveSubtree(string id)
    {
        if (id.Length == 0)
        {
            _programs.Clear();
            return;
        }

        var prefix = id + "/";
        foreach (var key in _programs.Keys)
        {
            if (string.Equals(key, id, StringComparison.Ordinal) || key.StartsWith(prefix, StringComparison.Ordinal))
            {
                _programs.Remove(key);
            }
        }
    }

    private TerminalActivityRecord WithInheritedApp(TerminalActivityRecord record)
    {
        if (record.App is not null || !record.IsLive)
        {
            return record;
        }

        var path = record.Id.AsSpan();
        var ancestors = _programs.GetAlternateLookup<ReadOnlySpan<char>>();
        while (path.Length > 0)
        {
            var separator = path.LastIndexOf('/');
            path = separator < 0 ? default : path[..separator];
            if (ancestors.TryGetValue(path, out var ancestor)
                && ancestor.Record is { IsLive: true, App: { } app })
            {
                return record with { App = app };
            }
        }

        return record;
    }

    internal void Interactive(TerminalInteractiveStateSnapshot? snapshot)
    {
        lock (_gate)
        {
            if (_disposed || _exited)
            {
                return;
            }

            var now = _time.GetUtcNow();
            var state = snapshot?.Kind switch
            {
                TerminalInteractiveStateKind.Working or TerminalInteractiveStateKind.Streaming
                    => TerminalActivityState.Working,
                TerminalInteractiveStateKind.InputRequired or TerminalInteractiveStateKind.ApprovalRequired
                    => TerminalActivityState.Blocked,
                TerminalInteractiveStateKind.IdleInput or TerminalInteractiveStateKind.Modal
                    => TerminalActivityState.Idle,
                _ => (TerminalActivityState?)null,
            };
            var kind = snapshot?.Kind switch
            {
                TerminalInteractiveStateKind.ApprovalRequired => "permission",
                TerminalInteractiveStateKind.InputRequired => "question",
                _ => null,
            };
            _output = null;
            _interactiveExpiry = snapshot?.ExpiresAtUtc ?? default;
            if (_interactiveExpiry > now && state.HasValue)
            {
                _commandReported = true;
                Schedule(_interactiveExpiry);
                if (_interactive?.State == state && string.Equals(_interactive.Kind, kind, StringComparison.Ordinal))
                {
                    return;
                }

                _interactive = new TerminalActivityRecord(
                    string.Empty, state.Value, TerminalActivitySource.Interactive,
                    _current.Revision + 1, snapshot!.ObservedAtUtc, Kind: kind);
            }
            else
            {
                _interactive = null;
            }

            Publish(now);
        }
    }

    internal void Progress(int state, int? value)
    {
        lock (_gate)
        {
            if (_disposed || _exited || _receivedProgramStatus)
            {
                return;
            }

            var now = _time.GetUtcNow();
            _output = null;
            if (state == 0)
            {
                _progress = null;
                Publish(now);
                return;
            }

            var observation = state switch
            {
                1 or 3 => TerminalActivityState.Working,
                2 => TerminalActivityState.Error,
                4 => TerminalActivityState.Paused,
                _ => throw new ArgumentOutOfRangeException(nameof(state)),
            };
            var sameState = _progress?.State == observation;
            var progress = state == 3 ? null : value ?? (state is 2 or 4 ? _progress?.Progress : null);
            if (sameState && _progress!.Progress == progress)
            {
                return;
            }

            _progress = new TerminalActivityRecord(
                string.Empty,
                observation,
                TerminalActivitySource.Progress,
                sameState ? _progress!.Revision : _current.Revision + 1,
                sameState ? _progress!.ChangedAtUtc : now,
                progress);
            Publish(now, coalesce: sameState);
        }
    }

    internal void Shell(TerminalCommandBoundaryKind kind, int? exitCode)
    {
        lock (_gate)
        {
            if (_disposed || _exited)
            {
                return;
            }

            var now = _time.GetUtcNow();
            _output = null;
            if (kind == TerminalCommandBoundaryKind.CommandInputStarted)
            {
                _sawPrompt = true;
            }
            else if (kind == TerminalCommandBoundaryKind.CommandExecuted)
            {
                _command ??= new TerminalActivityRecord(
                    string.Empty, TerminalActivityState.Working, TerminalActivitySource.Shell,
                    _current.Revision + 1, now);
            }
            else if (kind is TerminalCommandBoundaryKind.PromptStarted or TerminalCommandBoundaryKind.CommandFinished)
            {
                var finished = kind == TerminalCommandBoundaryKind.CommandFinished;
                // Bash can emit both 133;A and 133;P before its first input.
                // Prompt decoration or redraw alone cannot end a CLI launch.
                if (_command is not null || _commandReported || (finished && exitCode.HasValue && _sawPrompt))
                {
                    _promptRevision++;
                }

                if (finished && exitCode.HasValue && !_commandReported
                    && _progress?.State != TerminalActivityState.Error && _command is { } command
                    && (exitCode != 0 || now - command.ChangedAtUtc >= SustainedOutput))
                {
                    _outcome = new TerminalActivityRecord(
                        string.Empty,
                        exitCode == 0 ? TerminalActivityState.Done : TerminalActivityState.Error,
                        TerminalActivitySource.Shell, _current.Revision + 1, now, IsLive: false);
                }

                _sawPrompt = true;
                EndCommand();
            }

            Publish(now);
        }
    }

    private void EndCommand()
    {
        if (!_commandReported && _progress is { State: TerminalActivityState.Error })
        {
            _outcome = _progress with { IsLive = false };
        }

        _command = null;
        _interactive = null;
        _progress = null;
        _output = null;
        _commandReported = false;
        if (_programs.Count == 0)
        {
            return;
        }

        // Resolve inheritance while every ancestor is still present.
        var retained = _programs.Values
            .Where(static entry => entry.Record.State is TerminalActivityState.Done or TerminalActivityState.Error)
            .Select(entry => entry with { Record = WithInheritedApp(entry.Record) with { IsLive = false } })
            .ToArray();
        _programs.Clear();
        foreach (var entry in retained)
        {
            _programs.Add(entry.Record.Id, entry);
        }
    }

    internal void Reset()
    {
        lock (_gate)
        {
            if (_disposed || _exited)
            {
                return;
            }

            _programs.Clear();
            _receivedProgramStatus = false;
            _progress = null;
            _outcome = null;
            EndCommand();
            Publish(_time.GetUtcNow());
        }
    }

    internal void Exit()
    {
        lock (_gate)
        {
            if (_disposed || _exited)
            {
                return;
            }

            _exited = true;
            EndCommand();
            Publish(_time.GetUtcNow());
        }
    }

    // Require sustained, plain, newline-delimited text after startup. Ignore
    // mixed/control frames, prompt edits and every renderer-only change.
    internal void Output(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 8 || !bytes.Contains((byte)'\n') || bytes.Contains((byte)0x1b))
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed || _exited || _sawPrompt || _command is not null || _interactive is not null
                || _receivedProgramStatus || _progress is not null)
            {
                return;
            }

            var now = _time.GetUtcNow();
            if (now < _startupUntil || !HasPlainText(bytes))
            {
                return;
            }

            if (now - _lastOutput >= OutputSilence)
            {
                _firstOutput = now;
            }

            _lastOutput = now;
            if (_output is null && now - _firstOutput >= SustainedOutput)
            {
                _output = new TerminalActivityRecord(
                    string.Empty, TerminalActivityState.RecentOutput, TerminalActivitySource.Output,
                    _current.Revision + 1, now);
                Schedule(now + OutputSilence);
                Publish(now);
            }
        }
    }

    private static bool HasPlainText(ReadOnlySpan<byte> bytes)
    {
        var printable = 0;
        for (var index = 0; index < bytes.Length; index++)
        {
            var value = bytes[index];
            if (value is >= 33 and <= 126)
            {
                printable++;
            }
            else if (value >= 128)
            {
                if (Rune.DecodeFromUtf8(bytes[index..], out var rune, out var length) != OperationStatus.Done
                    || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format)
                {
                    return false;
                }

                if (!Rune.IsWhiteSpace(rune))
                {
                    printable += length;
                }

                index += length - 1;
            }
            else if (value is not (9 or 10 or 13 or 32))
            {
                return false;
            }
        }

        return printable >= 6;
    }

    private void Publish(DateTimeOffset now, bool coalesce = false)
    {
        if (coalesce && now < _nextProgress)
        {
            _dirty = true;
            Schedule(_nextProgress);
            return;
        }

        _dirty = false;
        if (_scheduled != DateTimeOffset.MaxValue && _interactive is null && _output is null)
        {
            _clock.Cancel(this);
            _scheduled = DateTimeOffset.MaxValue;
        }

        var records = new List<TerminalActivityRecord>(_programs.Count + 2);
        foreach (var entry in _programs.Values)
        {
            if (entry.Record.IsLive)
            {
                records.Add(WithInheritedApp(entry.Record));
            }
        }

        if (records.Count == 0 && (_interactive ?? _progress ?? _command ?? _output) is { } fallback)
        {
            records.Add(fallback);
        }

        foreach (var entry in _programs.Values)
        {
            if (!entry.Record.IsLive)
            {
                records.Add(entry.Record);
            }
        }

        if (_outcome is not null)
        {
            records.Add(_outcome);
        }

        if (_current.PromptRevision == _promptRevision && _current.IsExited == _exited
            && _current.Records.SequenceEqual(records))
        {
            return;
        }

        _nextProgress = now + ProgressInterval;
        _current = new TerminalActivitySnapshot(
            _current.Revision + 1, records.AsReadOnly(), IsExited: _exited, PromptRevision: _promptRevision);
        foreach (var reader in _readers)
        {
            reader.Writer.TryWrite(_current);
        }
    }

    private void Schedule(DateTimeOffset deadline)
    {
        if (deadline < _scheduled)
        {
            _scheduled = deadline;
            _clock.Schedule(this, deadline);
        }
    }

    internal void Tick()
    {
        lock (_gate)
        {
            _scheduled = DateTimeOffset.MaxValue;
            if (!_disposed)
            {
                Refresh(_time.GetUtcNow(), flush: false);
            }
        }
    }

    private void Refresh(DateTimeOffset now, bool flush)
    {
        var expired = false;
        if (_interactive is not null)
        {
            if (_interactiveExpiry <= now)
            {
                _interactive = null;
                expired = true;
            }
            else
            {
                Schedule(_interactiveExpiry);
            }
        }

        if (_output is not null)
        {
            if (now - _lastOutput >= OutputSilence)
            {
                _output = null;
                expired = true;
            }
            else
            {
                Schedule(_lastOutput + OutputSilence);
            }
        }

        if (expired || (_dirty && (flush || _nextProgress <= now)))
        {
            Publish(now);
        }
        else if (_dirty)
        {
            Schedule(_nextProgress);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _clock.Cancel(this);
            _programs.Clear();
            _current = new TerminalActivitySnapshot(_current.Revision, [], IsExited: true);
            foreach (var channel in _readers)
            {
                channel.Writer.TryComplete();
            }

            _readers.Clear();
        }
    }

    private sealed record ProgramEntry(long Observed, TerminalActivityRecord Record);
}
