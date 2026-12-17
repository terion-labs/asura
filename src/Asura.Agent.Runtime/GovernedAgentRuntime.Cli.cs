using System.Text.Json;
using System.Text.Json.Nodes;
using Asura.Agent;
using Asura.Application;

namespace Asura.Agent.Runtime;

public sealed partial class GovernedAgentRuntime : ICliWorkspaceTools
{
    async ValueTask<CliResponse> ICliWorkspaceTools.DescribeAsync(string? name, CancellationToken cancellationToken)
    {
        var tools = new JsonArray();
        foreach (var tool in await ListExternalToolsAsync(cancellationToken).ConfigureAwait(false))
        {
            if (name is null)
            {
                tools.Add((JsonNode?)tool.Name);
            }
            else if (string.Equals(name, tool.Name, StringComparison.Ordinal))
            {
                return new(true, new JsonObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["inputSchema"] = JsonNode.Parse(tool.InputSchema.GetRawText()),
                }.ToJsonString());
            }
        }

        return name is null ? new(true, tools.ToJsonString()) : CliResponse.Error("unknown_tool");
    }

    async ValueTask<CliResponse> ICliWorkspaceTools.InvokeAsync(
        string name, JsonElement arguments, CancellationToken cancellationToken, CliTerminalDelivery? delivery)
    {
        if (arguments.ValueKind != JsonValueKind.Object || arguments.TryGetProperty("workspace_id", out _))
        {
            return CliResponse.Error("invalid_arguments");
        }

        var result = await CallExternalToolCoreAsync(name, arguments, cancellationToken, true, delivery).ConfigureAwait(false);
        return result.Status == AgentToolResultStatus.Succeeded
            ? new(true, result.Value.Content)
            : CliResponse.Error(result.StableCode);
    }
}
