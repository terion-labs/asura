using System.Text.Json.Nodes;

namespace Asura.Desktop;

internal static class AgentSessionHook
{
    private const string Context = """
        Inside Asura, use the asura skill for agent delegation, panels and workspace tools.
        First check "$ASURA_CLI" whoami and read "$ASURA_CLI" skill show in the current shell.
        When asked to task Claude, Codex or another agent, prefer delegate_to_agent if available
        or "$ASURA_CLI" agent run claude --task "Write a story" then "$ASURA_CLI" agent wait ID.
        Workers report with "$ASURA_CLI" agent reply "result". If blocked, ask the user to check
        the panel for approval or sign-in. Never approve dialogs or print session credentials.
        """;

    private const string HookName = "asura-session-start";

    // Global hooks must never execute an executable supplied by the project's environment.
    // Only emit static instructions. Live identity and access are resolved through whoami.
    private static JsonObject Handler(string agent)
    {
        var agy = agent is "agy";
        var payload = agy
            ? new JsonObject
            {
                ["injectSteps"] = new JsonArray(new JsonObject
                {
                    ["systemMessage"] = new JsonObject { ["systemMessage"] = Context },
                }),
            }
            : new JsonObject
            {
                ["hookSpecificOutput"] = new JsonObject
                {
                    ["hookEventName"] = "SessionStart",
                    ["additionalContext"] = Context,
                },
            };
        var json = payload.ToJsonString();
        var command = OperatingSystem.IsWindows()
            ? $"if ($env:ASURA_CLI -and $env:ASURA_PIPE -and $env:ASURA_SESSION_KEY) {{ '{json}' }} # {HookName}"
            : $$""": {{HookName}}; if [ -n "${ASURA_CLI:-}" ] && [ -n "${ASURA_PIPE:-}" ] && [ -n "${ASURA_SESSION_KEY:-}" ]; then printf '%s\n' '{{json}}'; fi""";
        var handler = new JsonObject { ["type"] = "command", ["command"] = command };
        if (!agy)
        {
            handler["statusMessage"] = "Load Asura terminal instructions";
            handler["timeout"] = 5;
        }
        if (OperatingSystem.IsWindows() && agent is "claude")
        {
            handler["shell"] = "powershell";
        }
        return agy ? handler : new JsonObject { ["hooks"] = new JsonArray(handler) };
    }

    // Return an existing state for a no-op, or null when the caller should persist the edit.
    internal static string? Edit(JsonObject root, string agent, bool remove)
    {
        var group = agent is "agy" ? HookName : "hooks";
        if (root.TryGetPropertyValue(group, out var value) && value is not JsonObject)
        {
            return "conflict";
        }
        var events = value as JsonObject ?? [];
        if (events.TryGetPropertyValue("SessionStart", out var start) && start is not JsonArray)
        {
            return "conflict";
        }
        var handlers = start as JsonArray ?? [];
        var expected = Handler(agent);
        var installed = handlers.FirstOrDefault(node => JsonNode.DeepEquals(node, expected));
        if (installed is not null)
        {
            if (!remove)
            {
                return "current";
            }
            handlers.Remove(installed);
            if (handlers.Count == 0)
            {
                events.Remove("SessionStart");
            }
            if (events.Count == 0)
            {
                root.Remove(group);
            }
            return null;
        }

        if ((agent is "agy" && value is not null) || handlers.Any(node =>
            node is not JsonObject || node.ToJsonString().Contains(HookName, StringComparison.Ordinal)))
        {
            return "conflict";
        }
        if (remove)
        {
            return "missing";
        }
        handlers.Add((JsonNode)expected);
        events["SessionStart"] = handlers;
        root[group] = events;
        return null;
    }
}
