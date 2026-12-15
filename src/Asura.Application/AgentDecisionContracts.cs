using System.Collections.Immutable;

namespace Asura.Application;

/// <summary>One answer a decision model may choose, under a short stable key.</summary>
public sealed record AgentDecisionOption
{
    public const int MaximumKeyLength = 32;
    public const int MaximumDescriptionLength = 1_000;

    public AgentDecisionOption(string key, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (key.Length > MaximumKeyLength
            || !key.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            throw new ArgumentException(
                "A decision key is a short run of ASCII letters, digits and underscores.",
                nameof(key));
        }

        if (description.Length > MaximumDescriptionLength)
        {
            throw new ArgumentException("The option description is too long.", nameof(description));
        }

        Key = key;
        Description = description;
    }

    public string Key { get; }

    public string Description { get; }
}

/// <summary>
/// One multiple-choice question about a small named state. Decision models
/// answer it with a probability for each option instead of generated text.
/// </summary>
public sealed record AgentDecisionRequest
{
    public const int MaximumStateCharacters = 32_000;
    public const int MaximumInstructionsLength = 2_000;
    public const int MaximumOptions = 16;

    public AgentDecisionRequest(
        ImmutableArray<KeyValuePair<string, string>> state,
        string instructions,
        ImmutableArray<AgentDecisionOption> options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instructions);
        if (state.IsDefaultOrEmpty
            || state.Any(field => string.IsNullOrWhiteSpace(field.Key) || field.Value is null)
            || state.Select(field => field.Key).Distinct(StringComparer.Ordinal).Count() != state.Length
            || state.Sum(field => (long)field.Key.Length + field.Value.Length) > MaximumStateCharacters)
        {
            throw new ArgumentException(
                "A decision needs a bounded state with uniquely named fields.",
                nameof(state));
        }

        if (instructions.Length > MaximumInstructionsLength)
        {
            throw new ArgumentException("The decision instructions are too long.", nameof(instructions));
        }

        if (options.IsDefault
            || options.Length is < 2 or > MaximumOptions
            || options.Any(option => option is null)
            || options.Select(option => option.Key).Distinct(StringComparer.Ordinal).Count()
                != options.Length)
        {
            throw new ArgumentException(
                $"A decision needs 2 to {MaximumOptions} options with distinct keys.",
                nameof(options));
        }

        State = state;
        Instructions = instructions;
        Options = options;
    }

    public ImmutableArray<KeyValuePair<string, string>> State { get; }

    public string Instructions { get; }

    public ImmutableArray<AgentDecisionOption> Options { get; }
}

/// <summary>
/// A decision model's answer: one probability per option key, summing to 1.
/// </summary>
public sealed record AgentDecision
{
    private AgentDecision(ImmutableDictionary<string, double> probabilities, string choice)
    {
        Probabilities = probabilities;
        Choice = choice;
    }

    public ImmutableDictionary<string, double> Probabilities { get; }

    /// <summary>The most probable option; the earliest listed one wins a tie.</summary>
    public string Choice { get; }

    public double Confidence => Probabilities[Choice];

    /// <summary>
    /// Builds an answer from what a model reported. Options the model left out
    /// count as zero, and the rest are rescaled to sum to 1. Returns null when
    /// the report names an unknown option, holds a value that is not a
    /// probability, or gives every option zero.
    /// </summary>
    public static AgentDecision? FromReported(
        AgentDecisionRequest request,
        IReadOnlyDictionary<string, double> reported)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(reported);
        var keys = request.Options.Select(option => option.Key).ToArray();
        if (reported.Keys.Any(key => !keys.Contains(key, StringComparer.Ordinal))
            || reported.Values.Any(value => !double.IsFinite(value) || value < 0))
        {
            return null;
        }

        var total = reported.Values.Sum();
        if (total <= 0)
        {
            return null;
        }

        var probabilities = keys.ToImmutableDictionary(
            key => key,
            key => reported.TryGetValue(key, out var value) ? value / total : 0d,
            StringComparer.Ordinal);
        return new AgentDecision(probabilities, keys.MaxBy(key => probabilities[key])!);
    }

    /// <summary>An answer that names one option without any stated doubt.</summary>
    public static AgentDecision Certain(AgentDecisionRequest request, string key)
    {
        ArgumentNullException.ThrowIfNull(request);
        return FromReported(request, new Dictionary<string, double>(StringComparer.Ordinal) { [key] = 1 })
            ?? throw new ArgumentException("The key is not one of the options.", nameof(key));
    }
}

/// <summary>
/// A model that answers a multiple-choice question. Implementations throw
/// when the model can't be reached or answers with something else; a caller
/// that can go on without the answer catches that.
/// </summary>
public interface IAgentDecisionModel
{
    ValueTask<AgentDecision> DecideAsync(
        AgentDecisionRequest request,
        CancellationToken cancellationToken);
}
