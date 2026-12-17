using System.Text.Json;
using Asura.Core;

namespace Asura.Application;

/// <summary>An external operator bound to one live workspace by the desktop.</summary>
public interface ICliWorkspaceTools
{
    ValueTask<CliResponse> DescribeAsync(string? name, CancellationToken cancellationToken);
    ValueTask<CliResponse> InvokeAsync(string name, JsonElement arguments, CancellationToken cancellationToken,
        CliTerminalDelivery? delivery = null);
}

/// <summary>Pin a guarded submission to its PTY through approval and signal the handoff to the host.</summary>
public sealed record CliTerminalDelivery(SessionId Session, Action OnDispatch);

public sealed record CliResponse(bool Success, string Json)
{
    public static CliResponse Error(string code) =>
        new(false, new System.Text.Json.Nodes.JsonObject { ["error"] = code }.ToJsonString());
}
