using System.Collections.Immutable;

namespace Asura.Core;

/// <summary>
/// How a decision model is asked a question. The protocol is the user's
/// choice: model names say nothing reliable about what an endpoint speaks.
/// </summary>
public enum AgentDecisionProtocol
{
    /// <summary>TypeSafe's System One protocol, which OpenRouter also serves.</summary>
    SystemOne,

    /// <summary>OpenAI's Decisions API, which GitHub Copilot also serves.</summary>
    OpenAiDecisions,

    /// <summary>An ordinary chat model that is told to answer with one label.</summary>
    ChatModel,
}

/// <summary>
/// One model the Auto route may pick, with the reasoning effort it runs at
/// and the user's own words for the work it suits. The same model can be
/// listed twice with different efforts.
/// </summary>
public sealed record AgentRouteCandidate
{
    public const int MaximumUseForLength = 400;

    public AgentRouteCandidate(
        AgentModelSelection model,
        AgentReasoningEffort effort,
        string useFor)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(useFor);
        if (!model.IsStructurallyValid())
        {
            throw new ArgumentException("A candidate needs a valid provider and model.", nameof(model));
        }

        if (!Enum.IsDefined(effort))
        {
            throw new ArgumentOutOfRangeException(nameof(effort));
        }

        var trimmed = useFor.Trim();
        if (trimmed.Length is 0 or > MaximumUseForLength || trimmed.Any(char.IsControl))
        {
            throw new ArgumentException(
                "A candidate needs a short, single-line description of the work it suits.",
                nameof(useFor));
        }

        Model = model;
        Effort = effort;
        UseFor = trimmed;
    }

    public AgentModelSelection Model { get; }

    public AgentReasoningEffort Effort { get; }

    public string UseFor { get; }
}

/// <summary>
/// The user's Auto route: the decision model that reads each message and the
/// models it chooses between. The first candidate is the default, used when
/// the decision model can't be reached or isn't sure.
/// </summary>
public sealed record AgentAutoRoute
{
    public const int MinimumCandidates = 2;
    public const int MaximumCandidates = 8;

    public AgentAutoRoute(
        AgentModelSelection decisionModel,
        AgentDecisionProtocol protocol,
        ImmutableArray<AgentRouteCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(decisionModel);
        if (!decisionModel.IsStructurallyValid())
        {
            throw new ArgumentException(
                "The decision model needs a valid provider and model.",
                nameof(decisionModel));
        }

        if (!Enum.IsDefined(protocol))
        {
            throw new ArgumentOutOfRangeException(nameof(protocol));
        }

        if (candidates.IsDefault
            || candidates.Length is < MinimumCandidates or > MaximumCandidates
            || candidates.Any(candidate => candidate is null))
        {
            throw new ArgumentException(
                $"An Auto route needs {MinimumCandidates} to {MaximumCandidates} candidates.",
                nameof(candidates));
        }

        if (candidates.Select(candidate => (candidate.Model, candidate.Effort)).Distinct().Count()
            != candidates.Length)
        {
            throw new ArgumentException(
                "Each candidate must differ from the others in model or effort.",
                nameof(candidates));
        }

        DecisionModel = decisionModel;
        Protocol = protocol;
        Candidates = candidates;
    }

    public AgentModelSelection DecisionModel { get; }

    public AgentDecisionProtocol Protocol { get; }

    public ImmutableArray<AgentRouteCandidate> Candidates { get; }

    public AgentRouteCandidate Default => Candidates[0];

    /// <summary>
    /// False when the person has switched Auto off but kept what they set up.
    /// </summary>
    public bool IsEnabled { get; init; } = true;

    public bool Equals(AgentAutoRoute? other) =>
        other is not null
        && DecisionModel == other.DecisionModel
        && Protocol == other.Protocol
        && IsEnabled == other.IsEnabled
        && Candidates.SequenceEqual(other.Candidates);

    public override int GetHashCode() =>
        HashCode.Combine(DecisionModel, Protocol, IsEnabled, Candidates.Length);
}
