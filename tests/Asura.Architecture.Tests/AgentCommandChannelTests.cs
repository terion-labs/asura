using Asura.Application;
using Asura.Desktop;

namespace Asura.Architecture.Tests;

public sealed class AgentCommandChannelTests
{
    [Fact]
    public void TerminalMcpConfigurationPassesNoCredentialsOnTheCommandLine()
    {
        using var channel = new AgentCommandChannel();
        var environment = channel.Register((_, _) => throw new InvalidOperationException(), CancellationToken.None);
        var codex = environment["ASURA_CODEX_MCP"];
        var claude = environment["ASURA_CLAUDE_MCP"];
        foreach (var value in new[] { codex, claude })
        {
            Assert.DoesNotContain(environment["ASURA_SESSION_KEY"], value, StringComparison.Ordinal);
            Assert.DoesNotContain(environment["ASURA_PIPE"], value, StringComparison.Ordinal);
        }

        Assert.StartsWith("mcp_servers.asura_terminal=", codex, StringComparison.Ordinal);
        Assert.Contains("ASURA_SESSION_KEY", codex, StringComparison.Ordinal);
        using var config = System.Text.Json.JsonDocument.Parse(claude);
        var server = config.RootElement.GetProperty("mcpServers").GetProperty("asura_terminal");
        Assert.Equal(environment["ASURA_CLI"], server.GetProperty("command").GetString());
        Assert.Equal("[\"agent\",\"mcp\"]", server.GetProperty("args").GetRawText());
    }

    [Fact]
    public async Task LivePipeBindsEachKeyToOneTerminalAndRejectsExpiredKeys()
    {
        using var channel = new AgentCommandChannel();
        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        var one = channel.Register((args, _) => Task.FromResult(new CliResponse(true, args[1])), first.Token);
        var two = channel.Register((_, _) => Task.FromResult(CliResponse.Error("other")), second.Token);
        var pipe = one["ASURA_PIPE"];
        Assert.Equal(two["ASURA_PIPE"], pipe);
        if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
        {
            var path = AgentCommandChannel.PipePath(pipe);
            Assert.True(Path.IsPathFullyQualified(path));
            Assert.True(System.Text.Encoding.UTF8.GetByteCount(path) < 104);
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Task<CliResponse> Call(string key) =>
            AgentCommandChannel.ExchangeAsync(pipe, key, ["agent", "日本語"], timeout.Token);

        var results = await Task.WhenAll(Call(one["ASURA_SESSION_KEY"]), Call(two["ASURA_SESSION_KEY"]));
        Assert.Equal(new CliResponse(true, "日本語"), results[0]);
        Assert.Equal(CliResponse.Error("other"), results[1]);
        first.Cancel();
        Assert.Equal(CliResponse.Error("invalid_session"), await Call(one["ASURA_SESSION_KEY"]));
        Assert.Equal(CliResponse.Error("invalid_session"), await Call(new string('0', 64)));
    }

    [Fact]
    public async Task DisconnectCancelsAnOutstandingOperation()
    {
        using var channel = new AgentCommandChannel();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var environment = channel.Register(async (_, token) =>
        {
            started.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return CliResponse.Error("unexpected");
            }
            finally
            {
                stopped.SetResult();
            }
        }, lifetime.Token);
        using var client = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pending = AgentCommandChannel.ExchangeAsync(environment["ASURA_PIPE"], environment["ASURA_SESSION_KEY"],
            ["tools", "list"], client.Token);
        await started.Task.WaitAsync(client.Token);
        client.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(3));
    }
}
