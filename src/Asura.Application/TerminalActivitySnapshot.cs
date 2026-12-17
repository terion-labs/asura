using Asura.Core;

namespace Asura.Application;

public enum TerminalActivityState
{
    Idle,
    Working,
    Blocked,
    Done,
    Error,
    Paused,
    RecentOutput,
}

public enum TerminalActivitySource
{
    Program,
    Interactive,
    Progress,
    Shell,
    Output,
}

/// <summary>
/// A display-only observation. Program-supplied fields are untrusted and
/// must never be used to address a session, authorize input or log a command.
/// Revision and ChangedAtUtc identify the transition, even as progress changes.
/// A retained outcome from a previous command has IsLive set to false.
/// </summary>
public sealed record TerminalActivityRecord(
    string Id,
    TerminalActivityState State,
    TerminalActivitySource Source,
    long Revision,
    DateTimeOffset ChangedAtUtc,
    int? Progress = null,
    string? App = null,
    string? Title = null,
    string? Message = null,
    string? Kind = null,
    bool IsLive = true);

/// <summary>
/// Complete, session-local projection. The first snapshot and any resync
/// replace the consumer's baseline without replaying attention notifications.
/// PromptRevision advances when a command returns to a shell prompt.
/// ForegroundProgram is the executable name observed by the PTY host, never
/// an app name supplied by a terminal escape sequence.
/// </summary>
public sealed record TerminalActivitySnapshot(
    long Revision,
    IReadOnlyList<TerminalActivityRecord> Records,
    bool IsInitial = false,
    bool IsExited = false,
    long PromptRevision = 0,
    string? ForegroundProgram = null);

public sealed record WatchTerminalActivityRequest(SessionId SessionId, SessionOwner Owner);

/// <summary>
/// One live feed per terminal. Each subscriber receives the current projection
/// followed by updates independently of renderer and lifecycle watches.
/// </summary>
public interface ITerminalActivitySource
{
    IAsyncEnumerable<TerminalActivitySnapshot> WatchActivityAsync(CancellationToken cancellationToken);
}
