using System.Collections.Immutable;
using Asura.Core;

namespace Asura.Application;

/// <summary>What the router reads to choose a model for one user message.</summary>
/// <param name="Prompt">The message being sent.</param>
/// <param name="EarlierUserMessages">What the user asked before in this conversation, oldest first.</param>
/// <param name="Previous">The candidate that answered the previous message, if Auto chose it.</param>
public sealed record AgentRouteContext(
    string Prompt,
    ImmutableArray<string> EarlierUserMessages,
    AgentRouteCandidate? Previous);

public enum AgentRouteReason
{
    /// <summary>The decision model chose this candidate.</summary>
    Decided,

    /// <summary>
    /// The decision model preferred another candidate without being sure
    /// enough to give up the conversation's prompt cache.
    /// </summary>
    KeptPrevious,

    /// <summary>Only one candidate's provider is available, so nothing was asked.</summary>
    OnlyCandidate,

    /// <summary>The decision model failed or timed out; the previous or default candidate stands in.</summary>
    DecisionUnavailable,
}

public sealed record AgentRouteDecision(AgentRouteCandidate Candidate, AgentRouteReason Reason);

/// <summary>
/// Chooses the model for a user message from an Auto route's candidates by
/// asking the route's decision model. It never blocks a message on that
/// model: any failure falls back to a candidate.
/// </summary>
public interface IAgentModelRouter
{
    /// <returns>The chosen candidate, or null when no candidate's provider is available.</returns>
    ValueTask<AgentRouteDecision?> RouteAsync(
        AgentAutoRoute route,
        AgentRouteContext context,
        CancellationToken cancellationToken);
}

/// <summary>
/// A conversation runtime that can route its own messages. Presentation code
/// asks for it the way it asks for <see cref="IAgentChatSecretRuntime"/>: it
/// is a local capability of the runtime, never part of the agent's tools.
/// </summary>
public interface IAgentAutoRouteRuntime : IAgentModelRouter
{
    /// <summary>Where the Auto route is kept, or null when this runtime has none.</summary>
    IAgentAutoRouteStore? AutoRoutes { get; }
}
