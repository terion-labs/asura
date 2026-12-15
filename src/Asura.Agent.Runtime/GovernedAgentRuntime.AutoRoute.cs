using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime;

public sealed partial class GovernedAgentRuntime
{
    public IAgentAutoRouteStore? AutoRoutes { get; }

    /// <summary>
    /// Chooses a candidate for a message about to be sent. The text passes
    /// through this conversation's hidden-content protection first, so the
    /// decision model sees what the conversation's own model would.
    /// </summary>
    public ValueTask<AgentRouteDecision?> RouteAsync(
        AgentAutoRoute route,
        AgentRouteContext context,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        return new AgentModelRouter(_providerResolver, _chatSecrets)
            .RouteAsync(route, context, cancellationToken);
    }
}
