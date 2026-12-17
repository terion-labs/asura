using System.Text.Json.Nodes;
using Asura.Desktop;

namespace Asura.Architecture.Tests;

public sealed class AgentSkillSetupTests : IDisposable
{
    private readonly DirectoryInfo _home = Directory.CreateTempSubdirectory();

    private string Shared => Path.Combine(_home.FullName, ".agents", "skills", "asura", "SKILL.md");
    private string Codex => Path.Combine(_home.FullName, ".codex", "hooks.json");

    private AgentSkillSetup Setup => new(_home.FullName, _ => null, name => name is "opencode" or "pi" ? name : null);

    public void Dispose() => _home.Delete(recursive: true);

    [Fact]
    public void PreviewAndStatusNeverWriteAndDiscoverySharesOneSkill()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Codex)!);
        var plan = Setup.Run(["setup", "--dry-run", "--json"]);
        Assert.True(plan.Success);
        var json = JsonNode.Parse(plan.Json)!;
        Assert.Equal(["codex", "opencode", "pi"], json["agents"]!.AsArray().Select(x => x!["agent"]!.GetValue<string>()), StringComparer.Ordinal);
        Assert.Equal(2, json["files"]!.AsArray().Count);
        Assert.True(Setup.Run(["status"]).Success);
        Assert.False(Setup.Run(["setup", "--agent", "codex", "--agent", "unknown"]).Success);
        Assert.False(File.Exists(Shared));
        Assert.False(File.Exists(Codex));

        Assert.True(Setup.Run(["setup"]).Success);
        Assert.Equal(AgentCommandChannel.InstalledSkill, File.ReadAllText(Shared));
        var entry = JsonNode.Parse(File.ReadAllText(Codex))!["hooks"]!["SessionStart"]![0]!["hooks"]![0]!;
        Assert.Contains("ASURA_CLI", entry["command"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.True(Setup.Run(["remove", "--agent", "codex"]).Success);
        Assert.False(File.Exists(Codex));
        Assert.True(File.Exists(Shared));
        Assert.True(Setup.Run(["remove"]).Success);
        Assert.False(File.Exists(Shared));
    }

    [Fact]
    public void RespectsCustomLocationsAndPreservesOtherHandlersOnRepeatAndRemoval()
    {
        var claude = Directory.CreateDirectory(Path.Combine(_home.FullName, "alternate claude")).FullName;
        var path = Path.Combine(claude, "settings.json");
        const string original = """
            {"permissions":{"allow":["example"]},"hooks":{"SessionStart":[{"hooks":[{"type":"command","command":"example"}]}],"Stop":[]}}
            """;
        File.WriteAllText(path, original);
        var setup = new AgentSkillSetup(_home.FullName, key => key is "CLAUDE_CONFIG_DIR" ? claude : null, _ => null);
        Assert.True(setup.Run(["setup"]).Success);
        var installed = File.ReadAllText(path);
        Assert.Equal(2, JsonNode.Parse(installed)!["hooks"]!["SessionStart"]!.AsArray().Count);
        Assert.True(File.Exists(Path.Combine(claude, "skills", "asura", "SKILL.md")));
        Assert.Contains("current", setup.Run(["setup"]).Json, StringComparison.Ordinal);
        Assert.Equal(installed, File.ReadAllText(path));
        Assert.True(setup.Run(["remove", "--dry-run"]).Success);
        Assert.Equal(installed, File.ReadAllText(path));
        Assert.True(setup.Run(["remove"]).Success);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(original), JsonNode.Parse(File.ReadAllText(path))));
    }

    [Theory]
    [InlineData("bad json")]
    [InlineData("""{"hooks":false}""")]
    [InlineData("""{"hooks":{},"hooks":{}}""")]
    [InlineData("""{"hooks":{"SessionStart":{}}}""")]
    [InlineData("""{"hooks":{"SessionStart":[{"hooks":[{"command":"asura-session-start edited"}]}]}}""")]
    public void RejectsConflictingSettingsAndPersonalSkills(string original)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Codex)!);
        Directory.CreateDirectory(Path.GetDirectoryName(Shared)!);
        File.WriteAllText(Codex, original);
        File.WriteAllText(Shared, "personal instructions");
        Assert.False(Setup.Run(["setup"]).Success);
        Assert.False(Setup.Run(["remove"]).Success);
        Assert.Equal(original, File.ReadAllText(Codex));
        Assert.Equal("personal instructions", File.ReadAllText(Shared));
    }

    [Fact]
    public void ExplicitAgentsUseTheirOwnSchemasAndLegacyInstallOnlyWritesSkills()
    {
        Assert.True(Setup.Run(["install"]).Success);
        Assert.True(File.Exists(Shared));
        Assert.False(File.Exists(Codex));
        Assert.True(Setup.Run(["setup", "--agent", "agy", "--agent", "codex"]).Success);
        Assert.True(File.Exists(Codex));
        var agy = Path.Combine(_home.FullName, ".gemini", "config", "hooks.json");
        var handler = JsonNode.Parse(File.ReadAllText(agy))!["asura-session-start"]!["SessionStart"]![0]!;
        Assert.Contains("injectSteps", handler["command"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.True(Setup.Run(["remove"]).Success);
        Assert.False(File.Exists(agy));
    }
}
