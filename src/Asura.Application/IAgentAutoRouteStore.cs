using Asura.Core;

namespace Asura.Application;

/// <summary>
/// Stores this local profile's Auto route. Like model favorites it names
/// local provider profiles, so it is never exported with a workspace.
/// </summary>
public interface IAgentAutoRouteStore
{
    event EventHandler? Changed;

    /// <returns>The stored route, or null when Auto has not been set up.</returns>
    ValueTask<ApplicationRunResult<AgentAutoRoute?>> ReadAsync(
        CancellationToken cancellationToken);

    /// <param name="route">The route to keep, or null to remove Auto.</param>
    ValueTask<ApplicationRunResult<Unit>> WriteAsync(
        AgentAutoRoute? route,
        CancellationToken cancellationToken);
}
