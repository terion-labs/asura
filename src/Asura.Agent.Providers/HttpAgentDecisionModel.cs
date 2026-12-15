using System.Buffers;
using System.Text.Json;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Providers;

/// <summary>
/// Asks a hosted decision model one multiple-choice question. It speaks the
/// two protocols such models are served over: TypeSafe's System One, which
/// OpenRouter also serves, and OpenAI's Decisions API, which GitHub Copilot
/// also serves. The request goes through the same bounded transport as every
/// other provider call, beneath the profile's own endpoint.
/// </summary>
internal sealed class HttpAgentDecisionModel : IAgentDecisionModel
{
    /// <summary>The single question every request asks, as both protocols name it.</summary>
    private const string Question = "route";

    /// <summary>
    /// A decision delays the first token of a turn, so it gets seconds, not
    /// the minutes a stream may run for.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    private const int MaximumResponseBytes = 64 * 1024;

    private readonly AiProviderProfile _profile;
    private readonly string _model;
    private readonly AgentDecisionProtocol _protocol;
    private readonly AiProviderHttpTransport _transport;

    public HttpAgentDecisionModel(
        AiProviderProfile profile,
        string model,
        AgentDecisionProtocol protocol,
        AiProviderHttpTransport transport)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        if (protocol is not (AgentDecisionProtocol.SystemOne or AgentDecisionProtocol.OpenAiDecisions))
        {
            throw new ArgumentOutOfRangeException(
                nameof(protocol),
                "Only hosted decision protocols are requested over HTTP.");
        }

        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _model = model.Trim();
        _protocol = protocol;
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public async ValueTask<AgentDecision> DecideAsync(
        AgentDecisionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        operation.CancelAfter(Timeout);
        try
        {
            using var message = await _transport.CreateRequestAsync(
                _profile,
                HttpMethod.Post,
                _protocol == AgentDecisionProtocol.SystemOne ? "systemone" : "decisions",
                "application/json",
                WriteBody(request),
                operation.Token).ConfigureAwait(false);
            using var response = await _transport
                .SendAsync(_profile, message, operation.Token)
                .ConfigureAwait(false);
            AiProviderHttpTransport.ValidateContent(
                response,
                "application/json",
                MaximumResponseBytes);
            await using var stream = await response.Content
                .ReadAsStreamAsync(operation.Token)
                .ConfigureAwait(false);
            await using var limited = new LimitedReadStream(stream, MaximumResponseBytes);
            using var document = await JsonDocument.ParseAsync(
                    limited,
                    AiProviderJson.DocumentOptions,
                    operation.Token)
                .ConfigureAwait(false);
            var reported = _protocol == AgentDecisionProtocol.SystemOne
                ? ReadSystemOne(document.RootElement)
                : ReadOpenAiDecisions(document.RootElement);
            return (reported is null ? null : AgentDecision.FromReported(request, reported))
                ?? throw AiProviderClientException.Create(AiProviderRuntimeErrorCode.ProtocolError);
        }
        catch (JsonException exception)
        {
            throw AiProviderClientException.Create(
                AiProviderRuntimeErrorCode.ProtocolError,
                innerException: exception);
        }
        catch (OperationCanceledException exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw AiProviderClientException.Create(
                AiProviderRuntimeErrorCode.Timeout,
                innerException: exception);
        }
        catch (IOException exception)
        {
            throw AiProviderClientException.Create(
                AiProviderRuntimeErrorCode.ProviderUnavailable,
                innerException: exception);
        }
    }

    private byte[] WriteBody(AgentDecisionRequest request)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("model", _model);
            if (_protocol == AgentDecisionProtocol.SystemOne)
            {
                writer.WritePropertyName("state");
                WriteState(writer, request);
                writer.WriteStartObject("questions");
                writer.WriteStartObject(Question);
                writer.WriteString("type", "choice");
                writer.WriteString("instructions", request.Instructions);
                writer.WriteStartObject("criteria");
                foreach (var option in request.Options)
                {
                    writer.WriteString(option.Key, option.Description);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            else
            {
                // The Decisions API takes its input as text; the state travels
                // as the same JSON object System One receives directly.
                writer.WriteString("input", StateJson(request));
                writer.WriteStartArray("questions");
                writer.WriteStartObject();
                writer.WriteString("type", "choice");
                writer.WriteString("name", Question);
                writer.WriteString("instructions", request.Instructions);
                writer.WriteStartArray("choices");
                foreach (var option in request.Options)
                {
                    writer.WriteStartObject();
                    writer.WriteString("value", option.Key);
                    writer.WriteString("description", option.Description);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    private static string StateJson(AgentDecisionRequest request)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteState(writer, request);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteState(Utf8JsonWriter writer, AgentDecisionRequest request)
    {
        writer.WriteStartObject();
        foreach (var field in request.State)
        {
            writer.WriteString(field.Key, field.Value);
        }

        writer.WriteEndObject();
    }

    /// <summary><c>{ "answers": { "route": { "probabilities": { key: p } } } }</c></summary>
    private static Dictionary<string, double>? ReadSystemOne(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("answers", out var answers)
            || answers.ValueKind != JsonValueKind.Object
            || !answers.TryGetProperty(Question, out var answer)
            || answer.ValueKind != JsonValueKind.Object
            || !answer.TryGetProperty("probabilities", out var probabilities)
            || probabilities.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var reported = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var entry in probabilities.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.Number
                || !reported.TryAdd(entry.Name, entry.Value.GetDouble()))
            {
                return null;
            }
        }

        return reported;
    }

    /// <summary>
    /// <c>{ "answers": [ { "name": "route", "type": "choice",
    /// "probabilities": [ { "value": key, "probability": p } ] } ] }</c>.
    /// A refusal has another type and so reads as no answer.
    /// </summary>
    private static Dictionary<string, double>? ReadOpenAiDecisions(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("answers", out var answers)
            || answers.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var answer in answers.EnumerateArray())
        {
            if (answer.ValueKind != JsonValueKind.Object
                || !answer.TryGetProperty("name", out var name)
                || name.ValueKind != JsonValueKind.String
                || !name.ValueEquals(Question))
            {
                continue;
            }

            if (!answer.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || !type.ValueEquals("choice")
                || !answer.TryGetProperty("probabilities", out var probabilities)
                || probabilities.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var reported = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var entry in probabilities.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty("value", out var value)
                    || value.ValueKind != JsonValueKind.String
                    || !entry.TryGetProperty("probability", out var probability)
                    || probability.ValueKind != JsonValueKind.Number
                    || !reported.TryAdd(value.GetString()!, probability.GetDouble()))
                {
                    return null;
                }
            }

            return reported;
        }

        return null;
    }
}
