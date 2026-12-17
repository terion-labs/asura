using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Asura.Application;

namespace Asura.Desktop;

/// <summary>User-initiated setup for agents started from a shell, independent of a running desktop.</summary>
internal sealed class AgentSkillSetup(string home, Func<string, string?> environment, Func<string, string?> find)
{
    private sealed record Provider(string Name, string Directory, string Skill, string? Hooks = null);

    private string Location(string variable, string fallback) =>
        environment(variable) is { Length: > 0 } path && Path.IsPathFullyQualified(path) ? path : fallback;

    private Provider[] Providers(string shared)
    {
        var codex = Location("CODEX_HOME", Path.Combine(home, ".codex"));
        var claude = Location("CLAUDE_CONFIG_DIR", Path.Combine(home, ".claude"));
        var config = Location("XDG_CONFIG_HOME", Path.Combine(home, ".config"));
        var pi = Location("PI_CODING_AGENT_DIR", Path.Combine(home, ".pi", "agent"));
        var agy = Path.Combine(home, ".gemini", "config");
        return [
            new("codex", codex, shared, Path.Combine(codex, "hooks.json")),
            new("claude", claude, SkillPath(claude), Path.Combine(claude, "settings.json")),
            new("opencode", Path.Combine(config, "opencode"), shared),
            new("pi", pi, shared),
            new("agy", agy, shared, Path.Combine(agy, "hooks.json")),
        ];
    }

    private static string SkillPath(string root) => Path.Combine(root, "skills", "asura", "SKILL.md");

    internal CliResponse Run(string[] args)
    {
        if (args is not ["setup" or "install" or "status" or "remove", ..] || !Path.IsPathFullyQualified(home))
        {
            return CliResponse.Error("invalid_skill_command");
        }

        var shared = SkillPath(Path.Combine(home, ".agents"));
        var providers = Providers(shared);
        var action = args[0];
        var dryRun = false;
        var selected = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--json": break;
                case "--dry-run": dryRun = true; break;
                case "--agent" when i + 1 < args.Length && providers.Any(p => string.Equals(p.Name, args[i + 1], StringComparison.Ordinal)):
                    selected.Add(args[++i]);
                    break;
                default: return CliResponse.Error("invalid_skill_option");
            }
        }

        var agents = new JsonArray();
        var files = new JsonArray();
        var skills = new HashSet<string>(StringComparer.Ordinal);
        var success = true;
        void Report(string path, Provider? provider)
        {
            var state = Update(path, provider, action, dryRun);
            success &= state is not ("conflict" or "unavailable");
            files.Add((JsonNode)new JsonObject { ["path"] = path, ["state"] = state });
        }

        foreach (var provider in providers)
        {
            var detected = Directory.Exists(provider.Directory) || find(provider.Name) is not null
                || (provider.Name is "agy" && File.Exists(Path.Combine(home, ".gemini", "bin", "agy")));
            if (selected.Count > 0 ? !selected.Contains(provider.Name) : action is "setup" && !detected)
            {
                continue;
            }

            agents.Add((JsonNode)new JsonObject
            {
                ["agent"] = provider.Name,
                ["detected"] = detected,
                ["skill"] = provider.Skill,
                ["hook"] = action is "install" ? null : provider.Hooks,
            });
            if (action is not "remove" || selected.Count == 0 || !string.Equals(provider.Skill, shared, StringComparison.Ordinal))
            {
                skills.Add(provider.Skill);
            }
            if (action is not "install" && provider.Hooks is { } hooks)
            {
                Report(hooks, provider);
            }
        }

        if (agents.Count == 0)
        {
            skills.Add(shared);
        }
        foreach (var skill in skills)
        {
            Report(skill, null);
        }
        return new CliResponse(success, new JsonObject
        {
            ["action"] = action,
            ["dry_run"] = dryRun,
            ["agents"] = agents,
            ["files"] = files,
        }.ToJsonString());
    }

    private static string Update(string path, Provider? provider, string action, bool dryRun)
    {
        try
        {
            if (new FileInfo(path).LinkTarget is not null || Directory.Exists(path))
            {
                return "conflict";
            }
            var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var remove = action is "remove";
            byte[]? after;
            if (provider is null)
            {
                var skill = Encoding.UTF8.GetBytes(AgentCommandChannel.InstalledSkill);
                if (before is not null && !before.AsSpan().SequenceEqual(skill))
                {
                    return "conflict";
                }
                after = remove ? null : skill;
            }
            else
            {
                var root = before is null ? [] : JsonNode.Parse(before,
                    documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) as JsonObject;
                if (root is null)
                {
                    return "conflict";
                }
                var result = AgentSessionHook.Edit(root, provider.Name, remove);
                if (result is not null)
                {
                    return result;
                }
                after = root.Count == 0 ? null : Encoding.UTF8.GetBytes(root.ToJsonString(Indented) + "\n");
            }

            if (before.AsSpan().SequenceEqual(after))
            {
                return before is null ? "missing" : "current";
            }
            if (action is "status")
            {
                return "missing";
            }
            if (dryRun)
            {
                return remove ? "would_remove" : "would_install";
            }
            Replace(path, before, after);
            return remove ? "removed" : "installed";
        }
        catch (JsonException)
        {
            return "conflict";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return "unavailable";
        }
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private static void Replace(string path, byte[]? before, byte[]? after)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (after is not null)
            {
                var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows())
                {
                    options.UnixCreateMode = before is null
                        ? UnixFileMode.UserRead | UnixFileMode.UserWrite : File.GetUnixFileMode(path);
                }
                using var stream = new FileStream(temp, options);
                stream.Write(after);
            }
            if (before is not null && !before.AsSpan().SequenceEqual(File.ReadAllBytes(path)))
            {
                throw new IOException("Settings changed during setup.");
            }
            if (after is null)
            {
                File.Delete(path);
            }
            else
            {
                File.Move(temp, path, overwrite: before is not null);
            }
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
