using Asura.Agent;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Agent.Runtime;

public sealed partial class GovernedAgentRuntime
{
    private bool CanCompactConversationUnsafe() =>
        !_disposed && !_clearing && !_policyChangeInFlight
        && _turnCancellation is null && (_snapshot.CanSend || _snapshot.State == GovernedAgentState.Cancelled)
        && (_session ?? _restoredSession)?.CanCompactManually() == true;

    private void UpdateCompactedConversation(NativeAgentSession session)
    {
        lock (_gate)
        {
            // The kernel can commit just before disposal wins the lock.
            // Keep checkpoint persistence separate from UI publication.
            if (_disposed)
            {
                return;
            }

            _snapshot = _snapshot with
            {
                Messages = CopyMessages(ProjectMessages(session)),
                ContextTokensUsed = session.EstimateContextUsage().EstimatedTokens,
            };
        }
    }

    public async ValueTask<GovernedAgentCompactionResult> CompactAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        NativeAgentSession session;
        ProviderConversationCompactor compactor;
        AgentModelSelection compactionModel;
        CancellationTokenSource operation;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!CanCompactConversationUnsafe() || !TryResumeStoppedConversationUnsafe())
            {
                return new(false, "agent_compaction_unavailable",
                    AgentText.RuntimeCompactionNeedsIdle);
            }

            session = (_session ?? _restoredSession)!;
            compactionModel = _effectivePolicy.CompactionModel;
            compactor = new ProviderConversationCompactor(
                _providerResolver, compactionModel, _chatSecrets);
            operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            // Use the same exclusive operation lease as sending so history,
            // policy changes, and a second click cannot race with this summary.
            _turnCancellation = operation;
            _snapshot = _snapshot with
            {
                State = GovernedAgentState.StreamingProvider,
                Status = AgentText.RuntimeCompactingStatus,
            };
        }

        NotifyChanged();
        var outcome = new GovernedAgentCompactionResult(
            false, "agent_compaction_failed", AgentText.RuntimeCompactionFailedTryAgain);
        try
        {
            var result = await session.CompactManuallyAsync(compactor, operation.Token).ConfigureAwait(false);
            if (result.ErrorCode == AgentCompactionErrorCode.InputTooLarge)
            {
                // Everything before the latest turn is too long for the
                // compaction model to read at once: fold it from the oldest
                // end, a part at a time, keeping recent messages as they are.
                result = await CompactInPartsAsync(session, compactor, compactionModel, operation.Token)
                    .ConfigureAwait(false);
            }

            if (!result.Succeeded)
            {
                outcome = new(false,
                    result.ErrorCode is { } code ? StableCompactionCode(code) : "agent_compaction_failed",
                    result.ErrorCode == AgentCompactionErrorCode.Cancelled
                        ? AgentText.RuntimeCompactionCanceledUnchanged
                        : CompactionFailureMessage(
                            compactor,
                            AgentText.RuntimeCompactionFailedReasonUnchanged,
                            AgentText.RuntimeCompactionFailedUnchanged));
                return outcome;
            }

            UpdateCompactedConversation(session);

            // Once compaction commits, persist it even if the caller cancels
            // immediately afterward, just as after a completed provider turn.
            var saved = await SaveCheckpointCaptureAsync(
                session.CaptureCheckpoint(), CancellationToken.None).ConfigureAwait(false);
            outcome = saved
                ? new(true, "agent_compaction_completed", AgentText.RuntimeCompactionCompleted)
                : new(false, "agent_compaction_save_failed", AgentText.RuntimeCompactionSaveFailed);
            return outcome;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            SecretSafeDiagnosticProjection.WriteTrace("agent.compaction.failed", exception);
            return outcome;
        }
        finally
        {
            lock (_gate)
            {
                if (!_disposed && ReferenceEquals(_turnCancellation, operation)
                    && _snapshot.State == GovernedAgentState.StreamingProvider)
                {
                    _snapshot = _snapshot with { State = GovernedAgentState.Ready, Status = outcome.Message };
                }
            }

            await ReleaseTurnAsync(operation).ConfigureAwait(false);
            NotifyChanged();
        }
    }
}
