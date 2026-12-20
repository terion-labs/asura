using System.Text.Json;
using Asura.App.ViewModels;
using Asura.Application;

namespace Asura.App.Tests;

public sealed class CliPanelCheckTests
{
    [Fact]
    public async Task Preview_and_invalid_plans_never_dispatch()
    {
        var tools = new Observer();
        var preview = await Observe(tools, "preview", "browser:prod", "git:deploy");
        Assert.True(preview.Success);
        Assert.Contains("prod", preview.Json, StringComparison.Ordinal);
        Assert.Contains(BuiltInAgentTools.BrowserReadState, preview.Json, StringComparison.Ordinal);
        Assert.False((await Observe(tools, "before", "browser:prod", "terminal.submit_text:one")).Success);
        Assert.False((await Observe(tools, "after", "panel:one", "panel:one")).Success);
        Assert.False((await Observe(tools, "before", "git:" + new string('界', 86))).Success);
        Assert.False((await Observe(tools, "execute", "git:one")).Success);
        Assert.False((await Observe(tools, "after")).Success);
        Assert.Empty(tools.Calls);
    }

    [Fact]
    public async Task Report_uses_only_typed_facts_from_governed_reads()
    {
        var tools = new Observer();
        var result = await Observe(tools, "after", "database:private-db", "browser:private-page",
            "docker:private-engine", "panel:private-term", "git:private-repo", "statistics:private-stats");
        Assert.True(result.Success);
        Assert.DoesNotContain("private-", result.Json, StringComparison.Ordinal);
        Assert.DoesNotContain("canary", result.Json, StringComparison.Ordinal);
        Assert.Equal([BuiltInAgentTools.DatabaseReadState, BuiltInAgentTools.BrowserReadState,
            BuiltInAgentTools.DockerReadState, BuiltInAgentTools.PanelInspect, BuiltInAgentTools.GitReadState,
            BuiltInAgentTools.StatisticsRead], tools.Calls.Select(call => call.Tool), StringComparer.Ordinal);
        using var report = JsonDocument.Parse(result.Json);
        var checks = report.RootElement.GetProperty("checks");
        Assert.True(checks[0].GetProperty("facts").GetProperty("ready").GetBoolean());
        Assert.Equal("failed", checks[1].GetProperty("facts").GetProperty("load_state").GetString());
        Assert.Equal(1, checks[2].GetProperty("facts").GetProperty("containers_shown").GetInt32());
        Assert.Contains("degraded", report.RootElement.GetProperty("markdown").GetString(), StringComparison.Ordinal);
        Assert.Equal("private-engine", tools.Calls[2].Id);
    }

    [Theory]
    [InlineData(false, "canary")]
    [InlineData(true, "not-json")]
    [InlineData(true, """{"ok":true,"panel_id":"other","health":"healthy","active_work":false}""")]
    [InlineData(true, """{"ok":true,"panel_id":"a","health":"canary","active_work":false}""")]
    public async Task Refused_malformed_or_mismatched_reads_stop_the_sequence(bool success, string json)
    {
        var tools = new Observer { Response = new CliResponse(success, json) };
        var result = await Observe(tools, "before", "panel:a", "panel:b");
        Assert.False(result.Success);
        Assert.DoesNotContain("canary", result.Json, StringComparison.Ordinal);
        Assert.Single(tools.Calls);
    }

    [Fact]
    public async Task Losing_the_workspace_while_reading_discards_the_report()
    {
        var tools = new Observer();
        var result = await CliPanelCheck.RunAsync(tools, "after", ["panel:a", "panel:b"],
            () => tools.Calls.Count == 0, TimeProvider.System, CancellationToken.None);
        Assert.Equal(CliResponse.Error("workspace_unavailable"), result);
        Assert.Single(tools.Calls);
    }

    private static Task<CliResponse> Observe(Observer tools, string phase, params string[] selectors) =>
        CliPanelCheck.RunAsync(tools, phase, selectors, () => true, TimeProvider.System, CancellationToken.None);

    private sealed class Observer : ICliWorkspaceTools
    {
        public List<(string Tool, string Id)> Calls { get; } = [];
        public CliResponse? Response { get; init; }

        public ValueTask<CliResponse> DescribeAsync(string? name, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<CliResponse> InvokeAsync(string name, JsonElement arguments, CancellationToken cancellationToken,
            CliTerminalDelivery? delivery = null)
        {
            Assert.Null(delivery);
            Assert.Single(arguments.EnumerateObject());
            var id = arguments.GetProperty("panel_id").GetString()!;
            Calls.Add((name, id));
            return ValueTask.FromResult(Response ?? new CliResponse(true, $$"""
                {"ok":true,"panel_id":"{{id}}","display_name":"canary","address":"canary","ready":true,
                 "load_state":"failed","containers":["canary"],"truncated":false,"active_work":false,
                 "health":"degraded","dirty":true,"has_conflicts":false,"observed_process_count":12,
                 "observed_working_set_bytes":5678}
                """));
        }
    }
}
