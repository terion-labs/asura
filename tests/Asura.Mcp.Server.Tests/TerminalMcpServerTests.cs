using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace Asura.Mcp.Server.Tests;

public sealed class TerminalMcpServerTests
{
    [Fact]
    public void Delegation_preserves_literal_task_and_routes_to_the_worker_command()
    {
        const string task = "Write a story. $(echo test)\nUse \"quotes\".";
        var call = new CallToolRequestParams
        {
            Name = "delegate_to_agent",
            Arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["profile"] = JsonSerializer.SerializeToElement("claude"),
                ["task"] = JsonSerializer.SerializeToElement(task),
            },
        };
        Assert.Equal(["agent", "run", "claude", "--task", task], Assert.IsType<string[]>(TerminalMcpServer.Arguments(call)));
        call.Arguments.Add("split", JsonSerializer.SerializeToElement("right"));
        Assert.Equal(["agent", "run", "claude", "--task", task, "--split", "right"], Assert.IsType<string[]>(TerminalMcpServer.Arguments(call)));
        call.Arguments["split"] = JsonSerializer.SerializeToElement("--exec");
        Assert.Null(TerminalMcpServer.Arguments(call));
    }

    [Theory]
    [InlineData("wait_for_agent", "id", "wait")]
    [InlineData("reply_to_parent", "message", "reply")]
    public void Worker_communication_uses_the_existing_channel(string tool, string parameter, string action)
    {
        var call = new CallToolRequestParams
        {
            Name = tool,
            Arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [parameter] = JsonSerializer.SerializeToElement("value") },
        };
        Assert.Equal(["agent", action, "value"], Assert.IsType<string[]>(TerminalMcpServer.Arguments(call)));
        call.Arguments.Add("workspace_id", JsonSerializer.SerializeToElement("other"));
        Assert.Null(TerminalMcpServer.Arguments(call));
    }

    [Fact]
    public void Workspace_commands_accept_an_argument_list_only()
    {
        var call = new CallToolRequestParams
        {
            Name = "asura_cli",
            Arguments = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["args"] = JsonSerializer.SerializeToElement(new[] { "tools", "call", "workspace.inspect", "{}" }),
            },
        };
        Assert.Equal(["tools", "call", "workspace.inspect", "{}"], Assert.IsType<string[]>(TerminalMcpServer.Arguments(call)));
        call.Arguments["args"] = JsonSerializer.SerializeToElement("tools list");
        Assert.Null(TerminalMcpServer.Arguments(call));
    }
}
