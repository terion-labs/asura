using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Asura.Application;

namespace Asura.Agent.Runtime;

/// <summary>
/// One field of a provider-facing tool that picks which internal tool a call
/// runs. A flag is a boolean; any other selector is a closed set of words.
/// </summary>
internal sealed record ProviderToolSelector(
    string Property,
    bool IsFlag = false,
    string? Default = null,
    string? Description = null);

/// <summary>
/// One internal tool a provider-facing tool can run. <paramref name="Preset"/>
/// names arguments the selecting word already decides, such as a double click
/// being a click of kind double: a model does not write them.
/// </summary>
internal sealed record ProviderToolVariant(
    string InternalName,
    ImmutableArray<string> SelectorValues,
    ImmutableArray<KeyValuePair<string, string>> Preset = default)
{
    public ImmutableArray<KeyValuePair<string, string>> Preset { get; } =
        Preset.IsDefault ? [] : Preset;
}

/// <summary>
/// How one provider-facing tool is spelled and which internal tools it stands
/// for. Internal tool names stay the authorization, approval and audit
/// identity; a rule only decides what a model reads and writes.
/// </summary>
internal sealed record ProviderToolRule(
    string Name,
    string? Description,
    ImmutableArray<ProviderToolSelector> Selectors,
    ImmutableArray<ProviderToolVariant> Variants)
{
    /// <summary>
    /// True when a call needs only its name translated: its arguments are the
    /// internal tool's arguments exactly.
    /// </summary>
    public bool IsRename => Selectors.IsEmpty && Variants.All(variant => variant.Preset.IsEmpty);
}

internal static partial class ProviderToolRules
{
    public const string PodFlag = "pod";

    private static readonly ProviderToolSelector Pod = new(
        PodFlag,
        IsFlag: true,
        Default: "false",
        Description: "Set for a Kubernetes pod terminal.");

    private static readonly ImmutableArray<ProviderToolRule> Merged =
    [
        new(
            "terminal_send",
            "Send text to a terminal. submit, the default, pastes the text and presses Enter in "
            + "one delivery: use it for shell commands and prompts. paste inserts the text "
            + "without Enter. type sends printable characters as if typed.",
            [new("mode", Default: "submit"), Pod],
            [
                new(BuiltInAgentTools.TerminalSubmitText, ["submit", "false"]),
                new(BuiltInAgentTools.TerminalPaste, ["paste", "false"]),
                new(BuiltInAgentTools.TerminalSendText, ["type", "false"]),
                new(BuiltInAgentTools.KubernetesTerminalSubmitText, ["submit", "true"]),
                new(BuiltInAgentTools.KubernetesTerminalPaste, ["paste", "true"]),
                new(BuiltInAgentTools.KubernetesTerminalSendText, ["type", "true"]),
            ]),
        new(
            "terminal_find",
            "Find exact literal text in a terminal without moving the viewport. history searches "
            + "scrollback. screen searches the current viewport, including full-screen program "
            + "content. rendered searches every retained rendered row and returns row anchors for "
            + "terminal_jump_to_rendered_history. direction is required for history and rendered, "
            + "and not accepted for screen.",
            [new("scope")],
            [
                new(BuiltInAgentTools.TerminalFind, ["history"]),
                new(BuiltInAgentTools.TerminalFindOnScreen, ["screen"]),
                new(BuiltInAgentTools.TerminalFindRenderedHistory, ["rendered"]),
            ]),
        PodPair(BuiltInAgentTools.TerminalSendKeys, BuiltInAgentTools.KubernetesTerminalSendKeys),
        PodPair(BuiltInAgentTools.TerminalSendChord, BuiltInAgentTools.KubernetesTerminalSendChord),
        PodPair(BuiltInAgentTools.TerminalSendMouse, BuiltInAgentTools.KubernetesTerminalSendMouse),
        PodPair(BuiltInAgentTools.TerminalInterrupt, BuiltInAgentTools.KubernetesTerminalInterrupt),
        PodPair(BuiltInAgentTools.TerminalResize, BuiltInAgentTools.KubernetesTerminalResize),
        PodPair(
            BuiltInAgentTools.TerminalScrollViewport,
            BuiltInAgentTools.KubernetesTerminalScrollViewport),
        PodPair(
            BuiltInAgentTools.TerminalJumpToRenderedHistory,
            BuiltInAgentTools.KubernetesTerminalJumpToRenderedHistory),
        new(
            "browser_navigate",
            "Navigate a browser panel. goto, the default, loads url: an absolute HTTP(S) URL or "
            + "about:blank. back, forward, reload and stop take no url.",
            [new("action", Default: "goto")],
            [
                new(BuiltInAgentTools.BrowserNavigate, ["goto"]),
                new(BuiltInAgentTools.BrowserBack, ["back"]),
                new(BuiltInAgentTools.BrowserForward, ["forward"]),
                new(BuiltInAgentTools.BrowserReload, ["reload"]),
                new(BuiltInAgentTools.BrowserStop, ["stop"]),
            ]),
        new(
            "browser_click",
            "Activate one element by reference. check makes sure a checkbox or switch is checked "
            + "instead of clicking it. reference and document_revision must come from the same "
            + "browser_snapshot.",
            [new("action", Default: "click")],
            [
                new(BuiltInAgentTools.BrowserClick, ["click"]),
                new(BuiltInAgentTools.BrowserCheck, ["check"]),
            ]),
        new(
            "browser_key",
            Description: null,
            [],
            [new(BuiltInAgentTools.BrowserKey, [], [new("action", "press")])]),
        new(
            "desktop_act",
            "Act on one control by ref, without moving the pointer. click, double_click and "
            + "right_click activate it. set_value replaces its value with text; type types text "
            + "into it; clear empties it. select picks option, the visible name of one option of "
            + "a pop-up, combo box or list. toggle, check and uncheck are for a checkbox or "
            + "switch; expand and collapse for a disclosure control or outline row. scroll moves "
            + "a container by direction and amount, or with no direction brings the element "
            + "itself into view. " + DesktopRefRule,
            [new("action")],
            [
                new(BuiltInAgentTools.DesktopClick, ["click"]),
                new(BuiltInAgentTools.DesktopClick, ["double_click"], [new("kind", "double")]),
                new(BuiltInAgentTools.DesktopClick, ["right_click"], [new("kind", "right")]),
                new(BuiltInAgentTools.DesktopSetValue, ["set_value"]),
                new(BuiltInAgentTools.DesktopTypeText, ["type"]),
                new(BuiltInAgentTools.DesktopClear, ["clear"]),
                new(BuiltInAgentTools.DesktopSelect, ["select"]),
                new(BuiltInAgentTools.DesktopToggle, ["toggle"]),
                new(BuiltInAgentTools.DesktopToggle, ["check"], [new("kind", "check")]),
                new(BuiltInAgentTools.DesktopToggle, ["uncheck"], [new("kind", "uncheck")]),
                new(BuiltInAgentTools.DesktopExpand, ["expand"]),
                new(BuiltInAgentTools.DesktopExpand, ["collapse"], [new("kind", "collapse")]),
                new(BuiltInAgentTools.DesktopScroll, ["scroll"]),
            ]),
        new(
            "files_read",
            "Read one path of a file panel. content, the default, returns a UTF-8 text preview "
            + "of a file; metadata returns the path's type, size and times; access returns its "
            + "access-control metadata. path_segments is the path from the panel's root, one "
            + "name per item.",
            [new("what", Default: "content")],
            [
                new(BuiltInAgentTools.FilesRead, ["content"]),
                new(BuiltInAgentTools.FilesStat, ["metadata"]),
                new(BuiltInAgentTools.FilesAccessRead, ["access"]),
            ]),
        new(
            "docker_files",
            "Browse the filesystem of a container or image by resource_ref and absolute path. "
            + "list returns the entries under a directory; stat returns one path's metadata; "
            + "read returns UTF-8 text and never binary content. A container without a shell "
            + "answers list with docker_filesystem_unavailable; reading a known path may still "
            + "work.",
            [new("action")],
            [
                new(BuiltInAgentTools.DockerFilesList, ["list"]),
                new(BuiltInAgentTools.DockerFilesStat, ["stat"]),
                new(BuiltInAgentTools.DockerFileRead, ["read"]),
            ]),
    ];

    private static readonly FrozenDictionary<string, ProviderToolRule> MergedByInternalName =
        Merged
            .SelectMany(rule => rule.Variants
                .Select(variant => variant.InternalName)
                .Distinct(StringComparer.Ordinal)
                .Select(internalName => (InternalName: internalName, rule)))
            .ToFrozenDictionary(
                pair => pair.InternalName,
                pair => pair.rule,
                StringComparer.Ordinal);

    private static readonly Regex ToolReference = new(
        @"(?<![A-Za-z0-9_.])(?:"
            + string.Join(
                '|',
                BuiltInAgentTools.Catalog.Tools
                    .Select(tool => tool.Name)
                    .Append(IntrinsicAgentTools.RunSequence)
                    .Append("attachments.list")
                    .Select(name => name[..name.IndexOf('.', StringComparison.Ordinal)])
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .Select(Regex.Escape))
            + @")(?:\.[a-z][a-z0-9_]*)+",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(1));

    public static IEnumerable<ProviderToolRule> MergedRules => Merged;

    /// <summary>
    /// True for a tool Asura defines itself: its name has a dot, which no
    /// provider accepts in a tool name. A tool from elsewhere, such as an MCP
    /// server's, already has a provider-safe name and is shown to a model
    /// exactly as it was supplied.
    /// </summary>
    public static bool IsBuiltIn(string internalName) =>
        internalName.Contains('.', StringComparison.Ordinal);

    /// <summary>
    /// The rule that shows a built-in tool to a model. A tool no merge names is
    /// shown alone under its own name, with its dots spelled as underscores
    /// because provider tool names cannot contain dots.
    /// </summary>
    public static ProviderToolRule RuleFor(string internalName) =>
        MergedByInternalName.GetValueOrDefault(internalName)
        ?? new ProviderToolRule(
            internalName.Replace('.', '_'),
            Description: null,
            Selectors: [],
            Variants: [new ProviderToolVariant(internalName, [])]);

    /// <summary>
    /// Spells every built-in tool name in prose the way a model sees that tool.
    /// </summary>
    public static string RewriteReferences(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var rewritten = ToolReference.Replace(text, match => Reference(match.Value));
        return FamilyWildcard().Replace(rewritten, "${family}_*");
    }

    /// <summary>
    /// How prose points at one internal tool: the name a model sees, with the
    /// word that selects it when the tool is one of several folded together
    /// and is not the one a call gets by default.
    /// </summary>
    private static string Reference(string internalName)
    {
        var rule = RuleFor(internalName);
        var variant = rule.Variants
            .Where(candidate =>
                string.Equals(candidate.InternalName, internalName, StringComparison.Ordinal))
            .MinBy(candidate => candidate.Preset.Length);
        if (variant is null)
        {
            return rule.Name;
        }

        var choices = rule.Selectors
            .Zip(variant.SelectorValues)
            .Where(choice => !string.Equals(
                choice.Second,
                choice.First.Default,
                StringComparison.Ordinal))
            .Select(choice => $"{choice.First.Property}={choice.Second}")
            .ToArray();
        return choices.Length == 0
            ? rule.Name
            : $"{rule.Name} ({string.Join(", ", choices)})";
    }

    private static ProviderToolRule PodPair(string terminalTool, string podTool) =>
        new(
            terminalTool.Replace('.', '_'),
            Description: null,
            [Pod],
            [
                new ProviderToolVariant(terminalTool, ["false"]),
                new ProviderToolVariant(podTool, ["true"]),
            ]);

    [GeneratedRegex(
        @"(?<![A-Za-z0-9_.])(?<family>[a-z]+)\.\*",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        1000)]
    private static partial Regex FamilyWildcard();
}
