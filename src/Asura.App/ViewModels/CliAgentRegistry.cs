using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

internal sealed record CliAgentDefinition(string Name, string Executable, Symbol Icon, params string[] Aliases)
{
    public CliAgentProfile? Profile { get; init; }

    public bool IsCodex => Executable is "codex";
    public bool IsClaude => Executable is "claude";
    public bool UsesSymbol => !IsCodex && !IsClaude;

    // A shared Codex daemon can inherit a different terminal's environment.
    // Keep the built-in local launch bound to its own PTY. Saved arguments win.
    internal string LaunchArguments(ConnectionId? connection) =>
        Profile?.Arguments ?? (IsCodex && connection == BuiltInConnections.Local.Id ? "--no-daemon" : string.Empty);

    internal bool Matches(string value) =>
        string.Equals(Executable, value, StringComparison.OrdinalIgnoreCase)
        || Aliases.Contains(value, StringComparer.OrdinalIgnoreCase);

    internal bool Contains(string query) =>
        Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || Executable.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Aliases.Any(alias => alias.Contains(query, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The desktop shares one registry across its windows. Profiles stay on their saved connection.</summary>
public sealed class CliAgentRegistry(ICliAgentProfileStore? store = null)
{
    internal static IReadOnlyList<CliAgentDefinition> BuiltIns { get; } =
    [
        new(ShellText.CliCodex, "codex", Symbol.WindowConsole, "codex-cli", "openai-codex"),
        new(ShellText.CliClaude, "claude", Symbol.Bot, "claude-code", "claude_code"),
        new(ShellText.CliOpenCode, "opencode", Symbol.Code, "open-code"),
        new(ShellText.CliGemini, "gemini", Symbol.Star, "gemini-cli"),
        new(ShellText.CliCursor, "agent", Symbol.Cursor, "cursor", "cursor-agent"),
        new(ShellText.CliCopilot, "copilot", Symbol.Bot, "github-copilot", "copilot-cli"),
        new(ShellText.CliPi, "pi", Symbol.Grid, "pi-coding-agent"),
        new(ShellText.CliAmp, "amp", Symbol.Flash, "amp-code"),
        new(ShellText.CliAntigravity, "agy", Symbol.Rocket, "antigravity"),
        new(ShellText.CliCrush, "crush", Symbol.Diamond),
        new(ShellText.CliDeepSeek, "dsh-tui", Symbol.Water, "deepseek"),
        new(ShellText.CliGoose, "goose", Symbol.Send),
        new(ShellText.CliGrok, "grok", Symbol.Globe, "grok-build"),
        new(ShellText.CliHermes, "hermes", Symbol.ArrowRouting, "hermes-agent"),
        new(ShellText.CliKimi, "kimi", Symbol.Keyboard, "kimi-code", "kimicodecli"),
        new(ShellText.CliKiro, "kiro-cli", Symbol.BrainCircuit, "kiro"),
        new(ShellText.CliOmp, "omp", Symbol.Layer, "oh-my-pi"),
        new(ShellText.CliPig, "pig", Symbol.Beaker),
        new(ShellText.CliQoder, "qodercli", Symbol.Branch, "qoder"),
    ];

    private readonly List<CliAgentDefinition> _profiles = [];
    private bool _loaded;

    internal static CliAgentDefinition? FindBuiltIn(string? app) =>
        string.IsNullOrWhiteSpace(app) ? null : BuiltIns.FirstOrDefault(item => item.Matches(app));

    internal IEnumerable<CliAgentDefinition> ForConnection(ConnectionId connection) =>
        _profiles.Where(item => item.Profile?.Connection == connection)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).Concat(BuiltIns);

    internal string? Recognize(string? app, ConnectionId connection) =>
        FindBuiltIn(app)?.Name ?? _profiles.FirstOrDefault(item => item.Profile?.Connection == connection
            && string.Equals(item.Executable, app, StringComparison.OrdinalIgnoreCase))?.Name;

    internal async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        if (_loaded || store is null)
        {
            return true;
        }

        try
        {
            var profiles = await store.LoadAsync(cancellationToken);
            if (!_loaded)
            {
                _profiles.AddRange(profiles.Where(Valid).Select(Definition));
                _loaded = true;
            }

            return true;
        }
        catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            // A storage error must not block startup or the built-in launchers.
            return false;
        }
    }

    internal async Task<bool> UpdateAsync(CliAgentProfile profile, bool delete, CancellationToken cancellationToken)
    {
        if (!Valid(profile) || !await LoadAsync(cancellationToken))
        {
            return false;
        }

        var existing = _profiles.FirstOrDefault(item => item.Profile?.Id == profile.Id);
        if ((existing is not null && existing.Profile?.Connection != profile.Connection)
            || (delete && existing is null)
            || (!delete && ForConnection(profile.Connection).Any(item => item != existing
                && string.Equals(item.Name, profile.Name, StringComparison.OrdinalIgnoreCase))))
        {
            return false;
        }

        if (store is not null)
        {
            if (delete)
            {
                await store.DeleteAsync(profile.Id, cancellationToken);
            }
            else
            {
                await store.SaveAsync(profile, cancellationToken);
            }
        }

        _profiles.RemoveAll(item => item.Profile?.Id == profile.Id);
        if (!delete)
        {
            _profiles.Add(Definition(profile));
        }

        return true;
    }

    private static bool Valid(CliAgentProfile profile) =>
        profile.Id != Guid.Empty && !string.IsNullOrWhiteSpace(profile.Name) && profile.Name.Length <= 80
        && !profile.Name.Any(char.IsControl) && profile.Directory.Length <= 4096 && !profile.Directory.Any(char.IsControl)
        && MainWindowViewModel.TryCliCommand(profile.Executable, profile.Arguments, out _);

    private static CliAgentDefinition Definition(CliAgentProfile profile) =>
        new(profile.Name, profile.Executable, FindBuiltIn(profile.Executable)?.Icon ?? Symbol.WindowConsole)
        {
            Profile = profile,
        };
}
