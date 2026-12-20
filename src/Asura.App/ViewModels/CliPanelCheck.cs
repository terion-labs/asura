using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Asura.Application;

namespace Asura.App.ViewModels;

/// <summary>
/// A repeatable, local set of read-only checks. Each exact target still goes
/// through the workspace tool broker. The report is a positive projection,
/// never a copy of panel contents, arbitrary tool text or error details.
/// </summary>
internal static class CliPanelCheck
{
    private sealed record Target(string Tool, string Panel);

    internal static async Task<CliResponse> RunAsync(
        ICliWorkspaceTools tools,
        string phase,
        string[] selectors,
        Func<bool> current,
        TimeProvider clock,
        CancellationToken token)
    {
        if (phase is not ("preview" or "before" or "after") || selectors.Length is < 1 or > 6)
        {
            return CliResponse.Error("invalid_arguments");
        }

        // Reject the entire request before the first observation.
        var targets = new List<Target>();
        foreach (var selector in selectors)
        {
            var separator = selector.IndexOf(':', StringComparison.Ordinal);
            if (separator < 1)
            {
                return CliResponse.Error("invalid_arguments");
            }

            var tool = selector[..separator] switch
            {
                "browser" => BuiltInAgentTools.BrowserReadState,
                "database" => BuiltInAgentTools.DatabaseReadState,
                "docker" => BuiltInAgentTools.DockerReadState,
                "git" => BuiltInAgentTools.GitReadState,
                "statistics" => BuiltInAgentTools.StatisticsRead,
                "panel" => BuiltInAgentTools.PanelInspect,
                _ => null,
            };
            var id = selector[(separator + 1)..];
            if (tool is null || Encoding.UTF8.GetByteCount(id) is < 1 or > 256 || id.Any(char.IsControl)
                || string.IsNullOrWhiteSpace(id) || targets.Contains(new Target(tool, id)))
            {
                return CliResponse.Error("invalid_arguments");
            }

            targets.Add(new Target(tool, id));
        }

        var checks = new JsonArray();
        var markdown = new StringBuilder();
        foreach (var target in targets)
        {
            token.ThrowIfCancellationRequested();
            if (!current())
            {
                return CliResponse.Error("workspace_unavailable");
            }

            if (string.Equals(phase, "preview", StringComparison.Ordinal))
            {
                checks.Add((JsonNode)new JsonObject { ["tool"] = target.Tool, ["panel_id"] = target.Panel });
                continue;
            }

            using var input = JsonDocument.Parse(new JsonObject { ["panel_id"] = target.Panel }.ToJsonString());
            var result = await tools.InvokeAsync(target.Tool, input.RootElement, token);
            token.ThrowIfCancellationRequested();
            if (!current())
            {
                return CliResponse.Error("workspace_unavailable");
            }

            if (!result.Success)
            {
                // A refusal must stop the sequence. Do not include tool payloads
                // in a report or continue after authority has changed.
                return CliResponse.Error("observation_unavailable");
            }

            var facts = Project(target, result.Json);
            if (facts is null)
            {
                return CliResponse.Error("invalid_observation");
            }

            var time = clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
            checks.Add((JsonNode)new JsonObject { ["tool"] = target.Tool, ["observed_at"] = time, ["facts"] = facts });
            markdown.Append(CultureInfo.InvariantCulture,
                $"- `{phase}` `{checks.Count}` `{target.Tool}` `{time}` `{facts.ToJsonString()}`\n");
        }

        var report = new JsonObject { ["phase"] = phase, ["checks"] = checks };
        if (!string.Equals(phase, "preview", StringComparison.Ordinal))
        {
            report["markdown"] = markdown.ToString();
            report["omitted"] = new JsonArray("identifiers", "addresses", "titles", "content", "credentials");
        }

        return new CliResponse(true, report.ToJsonString());
    }

    private static JsonObject? Project(Target target, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.GetProperty("ok").GetBoolean()
                || !string.Equals(root.GetProperty("panel_id").GetString(), target.Panel, StringComparison.Ordinal))
            {
                return null;
            }

            return target.Tool switch
            {
                BuiltInAgentTools.BrowserReadState when root.GetProperty("load_state").GetString()
                    is "ready" or "loading" or "failed" =>
                    new JsonObject { ["load_state"] = root.GetProperty("load_state").GetString() },
                BuiltInAgentTools.DatabaseReadState =>
                    new JsonObject { ["ready"] = root.GetProperty("ready").GetBoolean() },
                BuiltInAgentTools.DockerReadState => new JsonObject
                {
                    ["containers_shown"] = root.GetProperty("containers").GetArrayLength(),
                    ["truncated"] = root.GetProperty("truncated").GetBoolean(),
                },
                BuiltInAgentTools.GitReadState => new JsonObject
                {
                    ["dirty"] = root.GetProperty("dirty").GetBoolean(),
                    ["has_conflicts"] = root.GetProperty("has_conflicts").GetBoolean(),
                    ["truncated"] = root.GetProperty("truncated").GetBoolean(),
                },
                BuiltInAgentTools.StatisticsRead => new JsonObject
                {
                    ["observed_process_count"] = root.GetProperty("observed_process_count").GetInt32(),
                    ["observed_working_set_bytes"] = root.GetProperty("observed_working_set_bytes").GetInt64(),
                },
                BuiltInAgentTools.PanelInspect when root.GetProperty("health").GetString()
                    is "starting" or "healthy" or "degraded" or "unavailable" or "failed" or "ended" =>
                    new JsonObject
                    {
                        ["health"] = root.GetProperty("health").GetString(),
                        ["active_work"] = root.GetProperty("active_work").GetBoolean(),
                    },
                _ => null,
            };
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }
}
