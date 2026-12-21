using System.Collections.Immutable;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime;

public sealed partial class GovernedAgentRuntime
{
    private IReadOnlyList<ChatHiddenReference> _draftHiddenReferences = [];
    private bool _draftIsEmpty = true;

    public ProtectedChatText ProtectDraft(string text)
    {
        var draft = _chatSecrets?.Protect(text) ?? new(text, []);
        lock (_gate)
        {
            _draftIsEmpty = string.IsNullOrWhiteSpace(text);
            if (!_draftIsEmpty)
            {
                _draftHiddenReferences = draft.References;
            }
            if (!_draftIsEmpty && !_disposed && _turnCancellation is null && _snapshot.CanSend)
            {
                HashSet<string> live = [.. Snapshot.Messages.SelectMany(message => message.HiddenReferences ?? [])
                    .Concat(draft.References).Select(reference => reference.Id)];
                _chatSecrets?.PruneStaged(live);
            }
        }
        return draft;
    }

    private async ValueTask ReclaimChatSecretsAsync(CancellationToken cancellationToken)
    {
        if (_chatSecrets is null || _checkpointStore is null)
        {
            return;
        }
        try
        {
            HashSet<string> live;
            lock (_gate)
            {
                live = _snapshot.Messages.SelectMany(message => message.HiddenReferences ?? [])
                    .Concat(_draftHiddenReferences).Select(reference => reference.Id).ToHashSet(StringComparer.Ordinal);
            }
            _chatSecrets.PruneStaged(live);
            await _chatSecrets.ReclaimAsync(_checkpointStore, live, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            SecretSafeDiagnosticProjection.WriteTrace("agent.hidden_cleanup.unavailable", SecretSafeDiagnosticKind.Unexpected);
        }
    }

    public ValueTask<SecretVaultResult<string>> RevealChatSecretAsync(
        ChatHiddenReference reference, CancellationToken cancellationToken)
    {
        // Checking typed occurrences prevents a pasted or model-invented marker
        // from becoming a lookup capability, even within this workspace.
        if (_disposed || _chatSecrets is null || !Snapshot.Messages.Any(message =>
            message.HiddenReferences?.Contains(reference) == true))
        {
            return ValueTask.FromResult(SecretVaultResult<string>.Fail(SecretVaultError.Create(SecretVaultErrorCode.AccessDenied)));
        }
        return _chatSecrets.ResolveTextAsync(reference, SecretUseKind.ChatLocalReveal, cancellationToken);
    }

    private sealed record ProtectedHistory(
        IReadOnlyList<AgentChatMessage> Source,
        long Revision,
        IReadOnlyList<AgentChatMessage> Messages);

    private ProtectedHistory? _protectedHistory;

    // Called under _gate. Only CopyMessages creates nonempty runtime histories.
    // Keep the original identity for cancellation and question withdrawal.
    private GovernedAgentSnapshot ProtectSnapshotUnsafe(
        GovernedAgentSnapshot snapshot,
        WorkspaceChatSecrets secrets)
    {
        while (true)
        {
            var revision = secrets.ProtectionRevision;
            var history = _protectedHistory;
            if (history is null || history.Revision != revision || !ReferenceEquals(history.Source, snapshot.Messages))
            {
                history = new(snapshot.Messages, revision, CopyMessages(snapshot.Messages));
            }

            // Provisional text is never cached. A later fragment can complete
            // a secret whose prefix was not recognizable on the previous read.
            var text = ProtectStreamingText(snapshot.ProvisionalAssistantText);
            var reasoning = ProtectStreamingText(snapshot.ProvisionalReasoningSummary);
            if (secrets.ProtectionRevision != revision)
            {
                continue;
            }

            _protectedHistory = snapshot.Messages is ImmutableArray<AgentChatMessage> ? history : null;
            return snapshot with
            {
                Messages = history.Messages,
                ProvisionalAssistantText = text,
                ProvisionalReasoningSummary = reasoning,
            };
        }
    }

    private AgentChatMessage ProtectPresentationMessage(AgentChatMessage message)
    {
        if (_chatSecrets is null)
        {
            return message;
        }
        var content = _chatSecrets.Protect(message.Content);
        var images = message.Images?.Select(image =>
        {
            var name = _chatSecrets.Protect(image.FileName).Text;
            var attachment = image.Attachment;
            if (attachment is not null && !string.Equals(attachment.FileName, name, StringComparison.Ordinal))
            {
                // A new disclosure can make an earlier filename sensitive.
                // The preview carries its own copy of that name.
                attachment = name.Length <= AgentImageAttachment.MaximumFileNameLength
                    ? new AgentImageAttachment(name, attachment.MediaType, attachment.Content)
                    : null;
            }
            return image with { FileName = name, Attachment = attachment };
        }).ToImmutableArray();
        var files = message.Files?.Select(file => _chatSecrets.Protect(file).Text).ToImmutableArray();
        var reasoning = message.ReasoningSummary is { } summary ? _chatSecrets.Protect(summary) : null;
        return message with
        {
            Content = content.Text,
            ReasoningSummary = reasoning?.Text,
            Images = images,
            Files = files,
            HiddenReferences = (ImmutableArray<ChatHiddenReference>)[.. (message.HiddenReferences ?? [])
                .Concat(content.References).Concat(reasoning?.References ?? []).Distinct()],
        };
    }

    private string ProtectStreamingText(string text)
    {
        if (_chatSecrets is null || text.Length == 0)
        {
            return text;
        }
        // A token prefix may not be recognizable until a later SSE fragment.
        // Keep the unfinished word out of presentation, then project the prefix.
        var boundary = text.LastIndexOfAny([' ', '\t', '\r', '\n']);
        return boundary < 0 ? string.Empty : _chatSecrets.MaskStreaming(text[..(boundary + 1)]);
    }
}
