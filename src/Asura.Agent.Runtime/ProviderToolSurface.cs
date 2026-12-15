using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Asura.Agent;
using Asura.Application;

namespace Asura.Agent.Runtime;

/// <summary>
/// Shows a provider the compact tool manifest instead of the internal one. On
/// the way out it advertises <see cref="ProviderToolManifest.Tools"/> and
/// spells every call in the transcript the way a model would write it; on the
/// way back it turns each call a model makes into the internal tool and
/// arguments it stands for. Nothing behind this class sees a provider-facing
/// name, so authorization, approvals, audit and saved conversations keep
/// using internal tool names.
/// </summary>
internal sealed class ProviderToolSurface(IAgentProvider provider) : IAgentProvider
{
    // Far above the kernel's own argument limit: past this a call is handed on
    // untranslated, for the kernel to refuse as it always has.
    private const int MaximumHeldArgumentCharacters = 2 * 1024 * 1024;

    // The most calls the kernel can be configured to take in one turn.
    private const int MaximumHeldCalls = 128;

    // What the kernel rejects, this must not accept: a repeated field would
    // otherwise be resolved here, last one wins, before the kernel saw it.
    private static readonly JsonDocumentOptions ArgumentOptions = new()
    {
        AllowDuplicateProperties = false,
    };
    private const int FragmentCharacters = 1024;

    AgentProviderReplayBinding? IAgentProvider.ReplayBinding => provider.ReplayBinding;

    public async IAsyncEnumerable<AgentProviderEvent> StreamAsync(
        AgentProviderRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var manifest = ProviderToolManifest.For(request.Tools);
        var sequences = request.Messages
            .SelectMany(message => message.ToolCalls.IsDefaultOrEmpty ? [] : message.ToolCalls)
            .Where(call => string.Equals(
                call.ToolName,
                IntrinsicAgentTools.RunSequence,
                StringComparison.Ordinal))
            .Select(call => call.Id)
            .ToHashSet(StringComparer.Ordinal);
        var outgoing = new AgentProviderRequest(
            request.RunId,
            request.Generation,
            [.. request.Messages.Select(message => ToProvider(message, manifest, sequences))],
            manifest.Tools,
            request.ReasoningEffort);

        // A call is translated whole, once its arguments are complete, and the
        // kernel takes calls in index order. So every call is held until it
        // and all earlier calls are complete. This state is local to one
        // enumeration: a steering replacement may run a second one at once.
        var held = new SortedDictionary<int, HeldCall>();
        await foreach (var item in provider.StreamAsync(outgoing, cancellationToken)
            .ConfigureAwait(false))
        {
            switch (item)
            {
                case AgentProviderEvent.ToolCallStarted started:
                    if (held.Count >= MaximumHeldCalls
                        || !held.TryAdd(started.Index, new HeldCall(started)))
                    {
                        // A repeated index, or more calls than a turn can
                        // have, is the provider's fault: let the kernel see
                        // it and fail the turn as it always has.
                        yield return started;
                    }

                    break;

                // A call that is complete takes nothing more. An event for it
                // falls through to the kernel, which has not been shown the
                // call yet and refuses the event as out of order.
                case AgentProviderEvent.ToolCallArgumentsDelta delta
                    when held.TryGetValue(delta.Index, out var call) && !call.IsComplete:
                    call.Append(delta.Value);
                    break;
                case AgentProviderEvent.ToolCallCompleted completed
                    when held.TryGetValue(completed.Index, out var call) && !call.IsComplete:
                    call.IsComplete = true;
                    while (held.Count > 0
                        && held.First() is { Value.IsComplete: true } next)
                    {
                        held.Remove(next.Key);
                        foreach (var released in next.Value.Release(manifest))
                        {
                            yield return released;
                        }
                    }

                    break;
                case AgentProviderEvent.ReplayStateFinalized finalized:
                    foreach (var released in ReleaseAll(held, manifest))
                    {
                        yield return released;
                    }

                    // A record that no longer fits once respelled is dropped:
                    // the turn then replays from its plain calls and text.
                    if (finalized.Value.WithToolCalls(
                        [
                            .. finalized.Value.ReadToolCalls().Select(call => call is var (name, arguments)
                                ? ToInternal(manifest, name, arguments)
                                : call),
                        ]) is { } respelled)
                    {
                        yield return new AgentProviderEvent.ReplayStateFinalized(respelled);
                    }

                    break;
                case AgentProviderEvent.ResponseCompleted:
                    foreach (var released in ReleaseAll(held, manifest))
                    {
                        yield return released;
                    }

                    yield return item;
                    break;
                default:
                    yield return item;
                    break;
            }
        }

        foreach (var released in ReleaseAll(held, manifest))
        {
            yield return released;
        }
    }

    private static List<AgentProviderEvent> ReleaseAll(
        SortedDictionary<int, HeldCall> held,
        ProviderToolManifest manifest)
    {
        var released = held.Values.SelectMany(call => call.Release(manifest)).ToList();
        held.Clear();
        return released;
    }

    private static AgentMessage ToProvider(
        AgentMessage message,
        ProviderToolManifest manifest,
        HashSet<string> sequences)
    {
        if (message.ToolResult is { Value.Kind: AgentToolResultValueKind.Json } result
            && sequences.Contains(result.ProposalId))
        {
            var receipt = manifest.SequenceReceiptToProvider(result.Value.Content);
            return string.Equals(receipt, result.Value.Content, StringComparison.Ordinal)
                ? message
                : message with
                {
                    Content = receipt,
                    ToolResult = new AgentToolResult(
                        result.ProposalId,
                        result.Generation,
                        result.ProviderCallId,
                        result.Status,
                        result.StableCode,
                        AgentToolResultValue.FromJson(Encoding.UTF8.GetBytes(receipt)),
                        result.Images),
                };
        }

        if (message.ToolCalls.IsDefaultOrEmpty)
        {
            return message;
        }

        var calls = message.ToolCalls
            .Select(call =>
            {
                var (name, arguments) = manifest.ToProvider(call.ToolName, call.Arguments);
                return new AgentToolProposal(
                    call.Id,
                    call.Generation,
                    call.ProviderCallId,
                    name,
                    arguments);
            })
            .ToImmutableArray();
        return message with
        {
            ToolCalls = calls,
            // Dropped when it no longer fits once respelled; the provider is
            // then sent this turn's plain calls and text instead.
            ProviderReplayState = message.ProviderReplayState?.WithToolCalls(
            [
                .. calls.Select(call =>
                    ((string ProviderName, JsonElement Arguments)?)(call.ProviderName, call.Arguments)),
            ]),
        };
    }

    private static (string ProviderName, JsonElement Arguments)? ToInternal(
        ProviderToolManifest manifest,
        string providerName,
        JsonElement arguments)
    {
        // A call under a name this manifest does not translate reached the
        // kernel as it came, so its record stays as it came too.
        if (!manifest.Translates(providerName))
        {
            return null;
        }

        var (toolName, internalArguments) = manifest.ToInternal(providerName, arguments);
        return (AgentToolDefinition.GetProviderName(toolName), internalArguments);
    }

    private sealed class HeldCall(AgentProviderEvent.ToolCallStarted started)
    {
        private readonly List<string> _fragments = [];
        private int _characters;

        public bool IsComplete { get; set; }

        public void Append(string fragment)
        {
            if (_characters <= MaximumHeldArgumentCharacters)
            {
                _fragments.Add(fragment);
                _characters += fragment?.Length ?? 0;
            }
        }

        public IEnumerable<AgentProviderEvent> Release(ProviderToolManifest manifest)
        {
            var translated = IsComplete && _characters <= MaximumHeldArgumentCharacters
                ? Translate(manifest)
                : null;
            if (translated is var (toolName, arguments))
            {
                yield return started with { Name = AgentToolDefinition.GetProviderName(toolName) };
                for (var offset = 0; offset < arguments.Length;)
                {
                    var length = Math.Min(FragmentCharacters, arguments.Length - offset);
                    if (offset + length < arguments.Length
                        && char.IsHighSurrogate(arguments[offset + length - 1]))
                    {
                        length--;
                    }

                    yield return new AgentProviderEvent.ToolCallArgumentsDelta(
                        started.Index,
                        arguments.Substring(offset, length));
                    offset += length;
                }
            }
            else
            {
                // A tool this manifest does not advertise, arguments that are
                // not one JSON object, or a call that never finished: hand it
                // on as it came, so the kernel resolves or refuses it exactly
                // as it always did.
                yield return manifest.Translates(started.Name)
                    ? started with
                    {
                        Name = AgentToolDefinition.GetProviderName(
                            manifest.ToInternal(started.Name, default).ToolName),
                    }
                    : started;
                foreach (var fragment in _fragments)
                {
                    yield return new AgentProviderEvent.ToolCallArgumentsDelta(
                        started.Index,
                        fragment);
                }
            }

            if (IsComplete)
            {
                yield return new AgentProviderEvent.ToolCallCompleted(started.Index);
            }
        }

        private (string ToolName, string Arguments)? Translate(ProviderToolManifest manifest)
        {
            if (!manifest.Translates(started.Name) || _fragments.Contains(null!))
            {
                return null;
            }

            var text = new StringBuilder(_characters);
            foreach (var fragment in _fragments)
            {
                text.Append(fragment);
            }

            try
            {
                using var document = JsonDocument.Parse(text.ToString(), ArgumentOptions);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                var (toolName, arguments) = manifest.ToInternal(
                    started.Name,
                    document.RootElement);
                return (toolName, arguments.GetRawText());
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
