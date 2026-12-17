using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Display state follows a live session through moves. Only producer transitions
/// can change a blocker. Viewing an outcome advances the local read cursor.
/// </summary>
internal sealed class TerminalActivityView
{
    private static readonly TimeSpan RevealDelay = TimeSpan.FromMilliseconds(400);
    private readonly Dictionary<string, TerminalActivityRecord> _pending = new(StringComparer.Ordinal);
    private long _seenThrough;
    private DateTimeOffset _lastSystemAlert;
    private long _lastExplicitTicks;
    private (WorkspaceInstanceId Workspace, SessionId Session)? _automaticAccess;

    internal TerminalActivitySnapshot Snapshot { get; private set; } = new(0, []);
    internal CliParticipant? Participant { get; private set; }
    internal event Action? Changed;

    internal void RegisterLocalCli(WorkspaceInstanceId workspace, SessionId session)
    {
        _automaticAccess = (workspace, session);
        if (IncludedApp is { } app)
        {
            EnableIncludedAgent(app);
        }
    }

    internal void EnableIncludedAgent(string app)
    {
        IncludedApp = app;
        if (_automaticAccess is { } local && Participant is null && !Snapshot.IsExited)
        {
            SetParticipant(new CliParticipant(local.Workspace, local.Session, CliAgentRow.KnownProvider(app) ?? app));
        }
    }

    // A worker must never turn into an independent root on a status update,
    // even if its parent is revoked during launch. Opt-outs last for this PTY.
    internal void StopAutomaticAccess() => _automaticAccess = null;

    internal void SetParticipant(CliParticipant? participant)
    {
        Participant?.Revoke();
        Participant = participant;
        Participant?.Notify(CliParticipant.Status(Snapshot));
        Changed?.Invoke();
    }

    internal bool IsPinned { get; set; }
    internal bool IsMuted { get; set; }
    internal string? Name { get; set; }
    internal string? IncludedApp { get; set; }
    internal bool HasUnseen(TerminalActivityRecord record) =>
        record.Revision > _seenThrough && record.State is TerminalActivityState.Error or TerminalActivityState.Done;

    internal void MarkSeen(long revision)
    {
        _seenThrough = Math.Max(_seenThrough, Math.Min(revision, Snapshot.Revision));
    }

    internal void ExplicitNotification(DateTimeOffset at) =>
        Interlocked.Exchange(ref _lastExplicitTicks, at.UtcTicks);

    internal void Apply(TerminalActivitySnapshot next)
    {
        var previous = Snapshot;
        if (next.Revision < previous.Revision || (previous.IsExited && !next.IsExited))
        {
            return;
        }

        Snapshot = next;
        if (next.PromptRevision != previous.PromptRevision || next.IsExited)
        {
            IncludedApp = null;
            SetParticipant(null);
        }
        else if (_automaticAccess is { } local && Participant is null
            && CliAgentRegistry.FindBuiltIn(next.ForegroundProgram) is { } agent
            && next.Records.Any(item => item is { IsLive: true, Source: TerminalActivitySource.Program, App: { } app }
                && agent.Matches(app)))
        {
            // A shell-launched agent needs independent foreground evidence.
            SetParticipant(new CliParticipant(local.Workspace, local.Session, agent.Name));
        }
        else
        {
            Participant?.Notify(CliParticipant.Status(Snapshot));
            Changed?.Invoke();
        }

        if (next.IsInitial || IsMuted)
        {
            _pending.Clear();
            return;
        }

        foreach (var record in next.Records)
        {
            if (record.Source == TerminalActivitySource.Program
                && record.Revision > previous.Revision
                && record.State is TerminalActivityState.Blocked or TerminalActivityState.Error or TerminalActivityState.Done)
            {
                _pending[record.Id] = record;
            }
        }

        // Never queue a reminder for a cleared or replaced request.
        if (_pending.Count > 0)
        {
            foreach (var (id, pending) in _pending)
            {
                if (!next.Records.Any(item => item.Source == TerminalActivitySource.Program
                    && string.Equals(item.Id, id, StringComparison.Ordinal) && item.Revision == pending.Revision))
                {
                    _pending.Remove(id);
                }
            }
        }
    }

    internal void End()
    {
        StopAutomaticAccess();
        SetParticipant(null);
        IncludedApp = null;
        _pending.Clear();
        Snapshot = Snapshot with
        {
            IsExited = true,
            Records = [.. Snapshot.Records
                .Where(HasUnseen)
                .Select(item => item with { IsLive = false })],
        };
    }

    internal ActivitySummary Project(DateTimeOffset now, bool visible)
    {
        if (visible)
        {
            MarkSeen(Snapshot.Revision);
            _pending.Clear();
        }

        var result = default(ActivitySummary);
        var jobs = 0;
        for (var i = 0; i < Snapshot.Records.Count; i++)
        {
            var item = Snapshot.Records[i];
            switch (item.State)
            {
                case TerminalActivityState.Working when now - item.ChangedAtUtc >= RevealDelay:
                    result = result with
                    {
                        Running = 1,
                        Progress = ++jobs == 1 ? item.Progress : null,
                        Animate = result.Animate || item.Source != TerminalActivitySource.Shell,
                    };
                    break;
                case TerminalActivityState.Blocked:
                    result = result with { Blocked = 1 };
                    break;
                case TerminalActivityState.Paused:
                    result = result with { Paused = 1, Progress = ++jobs == 1 ? item.Progress : null };
                    break;
                case TerminalActivityState.Error when HasUnseen(item):
                    result = result with { Failed = 1 };
                    break;
                case TerminalActivityState.Done when HasUnseen(item):
                    result = result with { Completed = 1 };
                    break;
                case TerminalActivityState.RecentOutput:
                    result = result with { Recent = 1 };
                    break;
            }
        }

        return result;
    }

    internal PanelNotificationEvent? TakeAlert(DateTimeOffset now)
    {
        if (_pending.Count == 0)
        {
            return null;
        }

        foreach (var (id, item) in _pending)
        {
            if (now - item.ChangedAtUtc < RevealDelay)
            {
                continue;
            }

            _pending.Remove(id);
            if (IsMuted
                || (item.State != TerminalActivityState.Blocked && !HasUnseen(item))
                || Math.Abs(Interlocked.Read(ref _lastExplicitTicks) - item.ChangedAtUtc.UtcTicks)
                    <= TimeSpan.TicksPerSecond)
            {
                continue;
            }

            var effects = PanelNotificationEffects.Visual;
            if (now - _lastSystemAlert >= TimeSpan.FromSeconds(2))
            {
                effects |= PanelNotificationEffects.System;
                _lastSystemAlert = now;
            }

            return new PanelNotificationEvent(
                item.Revision,
                PanelNotificationKind.Notification,
                ShellText.MainTerminalTitle,
                StateLabel(item),
                now)
            {
                Effects = effects,
            };
        }

        return null;
    }

    internal static string StateLabel(TerminalActivityRecord item) => item.State switch
    {
        TerminalActivityState.Working => WorkspacesText.RailStatusRunning,
        TerminalActivityState.Blocked => item.Kind switch
        {
            "permission" => AgentText.ApprovalPermissionLabel,
            "auth" => ConnectionsText.AuthenticationLabel,
            "question" => AgentText.QuestionLabel,
            _ => ShellText.ActivityNeedsInput,
        },
        TerminalActivityState.Done => FilesText.TransferStageCompleted,
        TerminalActivityState.Error => ShellText.StateFailed,
        TerminalActivityState.Paused => ShellText.ActivityPaused,
        TerminalActivityState.RecentOutput => ShellText.ActivityRecentOutput,
        _ => ShellText.ActivityIdle,
    };

    internal async Task WatchAsync(
        ISessionHostClient client,
        ClientId clientId,
        EnsureTerminalSessionRequest request,
        IUiThreadDispatcher dispatcher,
        CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await foreach (var update in client.WatchTerminalActivityAsync(
                    new WatchTerminalActivityRequest(request.SessionId, request.Owner),
                    OperationContext.ForHuman(clientId, idempotencyKey: IdempotencyKey.New()),
                    token).ConfigureAwait(false))
                {
                    await dispatcher.InvokeAsync(() =>
                    {
                        if (!token.IsCancellationRequested)
                        {
                            Apply(update);
                        }
                    }, token).ConfigureAwait(false);
                }

                return;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                SecretSafeDiagnostics.WriteTrace("activity.session-watch.failed", exception);
                await Task.Delay(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
            }
        }
    }
}
