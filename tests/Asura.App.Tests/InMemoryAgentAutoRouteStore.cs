using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

internal sealed class InMemoryAgentAutoRouteStore(AgentAutoRoute? route = null) : IAgentAutoRouteStore
{
    public event EventHandler? Changed;

    public AgentAutoRoute? Route { get; private set; } = route;

    public List<AgentAutoRoute?> Writes { get; } = [];

    public bool FailWrites { get; set; }

    public ValueTask<ApplicationRunResult<AgentAutoRoute?>> ReadAsync(
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(ApplicationRunResult<AgentAutoRoute?>.Success(Route));

    public ValueTask<ApplicationRunResult<Unit>> WriteAsync(
        AgentAutoRoute? route,
        CancellationToken cancellationToken)
    {
        if (FailWrites)
        {
            return ValueTask.FromResult(ApplicationRunResult<Unit>.Failure(
                new ApplicationRunError(ApplicationRunErrorCode.StorageFailure, "refused")));
        }

        Writes.Add(route);
        Route = route;
        Changed?.Invoke(this, EventArgs.Empty);
        return ValueTask.FromResult(ApplicationRunResult<Unit>.Success(Unit.Value));
    }
}
