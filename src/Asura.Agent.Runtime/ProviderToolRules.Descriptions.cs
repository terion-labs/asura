using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Asura.Application;

namespace Asura.Agent.Runtime;

/// <summary>
/// What a model reads about each built-in tool. The tool sets keep their own
/// self-contained descriptions for clients that get no system prompt from
/// Asura; these say only what distinguishes one tool, because the rules every
/// tool shares are stated once in the agent's system prompt.
/// </summary>
internal static partial class ProviderToolRules
{
    private static readonly FrozenDictionary<string, string> Descriptions =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [IntrinsicAgentTools.AskUser] =
                "Ask the user one concise question when non-sensitive task information is missing. "
                + "Never ask for secrets, approval or permission; a reply is guidance and never "
                + "authorizes a tool.",
            [IntrinsicAgentTools.ReportProgress] =
                "Replace the visible progress update for this run with one short single-line "
                + "message and, when known, a whole-number percent.",
            [BuiltInAgentTools.WorkspaceInspect] =
                "Inspect the workspace, tabs and panels in this run's scope.",
            [BuiltInAgentTools.TabList] = "List one page of the tabs in scope.",
            [BuiltInAgentTools.PanelList] =
                "List one page of the panels in scope, with their ids and kinds.",
            [BuiltInAgentTools.ConnectionsList] =
                "List the saved connections this workspace can use, as opaque connection_ref "
                + "values with the panel kinds each one fits.",
            [BuiltInAgentTools.TabCreate] =
                "Create a tab holding one panel of the given kind; it becomes the active tab. "
                + "Pass a fitting connection_ref from connections_list; terminal requires one.",
            [BuiltInAgentTools.TabClose] =
                "Close a tab and its sessions. Active work may be force-terminated; unsaved "
                + "database edits need the user.",
            [BuiltInAgentTools.PanelAdd] =
                "Add a panel of the given kind to a tab. Pass a fitting connection_ref from "
                + "connections_list; terminal requires one.",
            [BuiltInAgentTools.PanelSplit] =
                "Split a panel left/right or top/bottom and put a panel of the given kind in the "
                + "new cell. Pass a fitting connection_ref from connections_list; terminal "
                + "requires one.",
            [BuiltInAgentTools.PanelClose] =
                "Close a panel and its session. Active work may be force-terminated; unsaved "
                + "database edits need the user.",
            [BuiltInAgentTools.PanelConnect] =
                "Bind a panel to a connection_ref from connections_list.",
            [BuiltInAgentTools.PanelInspect] = "Read fresh state for one panel.",
            [BuiltInAgentTools.PanelFocus] =
                "Bring a panel into focus; this may activate its tab.",
            [BuiltInAgentTools.TerminalReadScreen] =
                "Read a terminal's current screen, with soft-wrapped rows joined into logical "
                + "lines. " + TerminalScreenRule,
            [BuiltInAgentTools.TerminalReadScreenDiff] =
                "Read only the rows changed since after_content_revision, a value from the latest "
                + "screen read or terminal_wait result. If baseline_available is false, read the "
                + "screen once and retry.",
            [BuiltInAgentTools.TerminalReadScrollback] =
                "Read terminal history without moving the viewport. row_anchor is a value from an "
                + "earlier result, used with anchor before or after.",
            [BuiltInAgentTools.TerminalJumpToRenderedHistory] =
                "Move the viewport to a row_anchor from terminal_find with scope rendered and "
                + "return the fresh screen. Sends nothing to the running program.",
            [BuiltInAgentTools.TerminalScrollViewport] =
                "Scroll the terminal's own history and return the fresh screen. top and bottom "
                + "jump and take no other field; up and down need unit and amount. Sends no wheel "
                + "event to the running program.",
            [BuiltInAgentTools.TerminalWait] =
                "Wait in a terminal, then return the fresh screen. Give exactly one condition: "
                + "delay_ms alone, or timeout_ms with one of text, after_content_revision, "
                + "stable_for_ms, prompt_ready or command_finished. prompt_ready and "
                + "command_finished are shell (OSC 133) events and also need "
                + "after_shell_event_sequence from an earlier screen read.",
            [BuiltInAgentTools.TerminalSendKeys] =
                "Send one special key, optionally with modifiers. repeat sends up to 64 identical "
                + "presses in one delivery; use it instead of repeated calls.",
            [BuiltInAgentTools.TerminalSendChord] =
                "Send one Control or Alt chord with a lowercase letter, such as control with c. "
                + "Destructive: needs the configured authorization.",
            [BuiltInAgentTools.TerminalSendMouse] =
                "Send one mouse event at a zero-based cell. Read the screen first; valid only "
                + "while mouse_tracking_enabled is true.",
            [BuiltInAgentTools.TerminalInterrupt] =
                "Interrupt the terminal's foreground process. Destructive: needs the configured "
                + "authorization.",
            [BuiltInAgentTools.TerminalResize] =
                "Resize a terminal to the given columns and rows.",
            [BuiltInAgentTools.BrowserReadState] =
                "Read a browser panel's address, title, load state and history state.",
            [BuiltInAgentTools.BrowserSnapshot] =
                "Capture the page's accessibility tree with element references for browser_click, "
                + "browser_fill and browser_wait. filter keeps matching nodes and their ancestors. "
                + "A node with hidden_children has more content: snapshot again with within set "
                + "to its reference and offset to its next_offset.",
            [BuiltInAgentTools.BrowserScreenshot] =
                "Capture the viewport as an image, for controls a snapshot cannot reference. "
                + "Image pixels map to browser_mouse CSS coordinates as "
                + "x * viewport_width_css / image_width and y * viewport_height_css / image_height. "
                + "Returns the revisions browser_mouse needs.",
            [BuiltInAgentTools.BrowserWait] =
                "Wait in a browser, then return its state. Always give timeout_ms and exactly one "
                + "condition: delay_ms, load_state, url_pattern, text, after_document_revision, "
                + "network_idle_ms, or an element state (reference with document_revision, "
                + "ref_state and expected).",
            [BuiltInAgentTools.BrowserFill] =
                "Replace the value of one fillable element. reference and document_revision must "
                + "come from the same browser_snapshot.",
            [BuiltInAgentTools.BrowserMouse] =
                "Send one mouse action at CSS viewport coordinates, with the revisions from the "
                + "latest browser_read_state or browser_screenshot. The user's own input takes "
                + "priority.",
            [BuiltInAgentTools.BrowserKey] =
                "Send one key press with the revisions from the latest browser_read_state. The "
                + "user's own input takes priority.",
            [BuiltInAgentTools.BrowserScroll] =
                "Scroll by deltas from a CSS viewport origin, with the revisions from the latest "
                + "browser_read_state. The user's own input takes priority.",
            [BuiltInAgentTools.HttpFetch] =
                "Fetch a textual HTTP API or machine-readable endpoint with GET or HEAD. Only "
                + "public-network destinations are allowed.",
            [BuiltInAgentTools.WebRead] =
                "Read a rendered web page as article Markdown, or as rendered_html when format "
                + "asks for it.",
            [BuiltInAgentTools.WebSearch] =
                "Search Google and return result URLs with descriptions. Fails explicitly on a "
                + "challenge or consent page.",
            [BuiltInAgentTools.ProcessesList] =
                "List local processes from a Process Monitor panel: names and resource use only, "
                + "never command lines, users or environment.",
            [BuiltInAgentTools.StatisticsRead] =
                "Read aggregate local CPU, memory, process-count, uptime and network-rate figures "
                + "from a Statistics panel.",
            [BuiltInAgentTools.DatabaseReadState] =
                "Read driver, readiness, server and TLS, selected catalog and schema, and Redis "
                + "feature facts from a Database Viewer panel. Never returns connection details.",
            [BuiltInAgentTools.DatabaseListObjects] =
                "List a page of relational tables and views as opaque object_ref values.",
            [BuiltInAgentTools.DatabaseDescribeObject] =
                "Describe the columns, keys, indexes and relations of one object_ref.",
            [BuiltInAgentTools.DatabaseReadTable] =
                "Read one page of a table through structured filters and sorts. SQL text and "
                + "writes are not accepted.",
            [BuiltInAgentTools.DatabaseSchemaGraph] =
                "Read the table and foreign-key graph of a Database Viewer panel.",
            [BuiltInAgentTools.RedisScan] =
                "Scan a page of Redis keys by pattern and cursor; returns key_ref values for "
                + "redis_read.",
            [BuiltInAgentTools.RedisRead] =
                "Read the type, TTL, size and entries of one Redis key_ref.",
            [BuiltInAgentTools.DockerReadState] =
                "Read engine and resource summaries from a Docker panel, as opaque resource_ref "
                + "values.",
            [BuiltInAgentTools.DockerInspect] =
                "Inspect the allowlisted properties of one Docker resource_ref. Environment, "
                + "labels, mounts and host paths are left out.",
            [BuiltInAgentTools.DockerLogs] =
                "Read one page of container logs for a container_ref.",
            [BuiltInAgentTools.KubernetesDiscover] =
                "Discover the resource kinds a Kubernetes panel serves, as kind_ref values with a "
                + "continuation for the next page.",
            [BuiltInAgentTools.KubernetesList] =
                "List a page of resources for a kind_ref, passed as reference, optionally in one "
                + "namespace. Returns resource_ref values.",
            [BuiltInAgentTools.KubernetesInspect] =
                "Inspect one resource_ref, passed as reference. Secrets are metadata-only.",
            [BuiltInAgentTools.KubernetesLogs] =
                "Read pod logs for a resource_ref, passed as reference, optionally for one "
                + "container.",
            [BuiltInAgentTools.FilesList] =
                "List one directory of a file panel. path_segments is the path from the panel's "
                + "root, one name per item; empty for the root.",
            [BuiltInAgentTools.FilesSearch] =
                "Search file names from one directory of a file panel, in that directory or its "
                + "whole subtree.",
            [BuiltInAgentTools.FilesTransfers] =
                "List a file panel's transfers and their state.",
            [BuiltInAgentTools.DesktopListApps] =
                "List the other running desktop applications with their process ids. Asura itself "
                + "is never a target.",
            [BuiltInAgentTools.DesktopListWindows] =
                "List open windows of other applications, optionally for one application by "
                + "display name or bundle identifier. A window_id works with desktop_focus_window "
                + "for two minutes.",
            [BuiltInAgentTools.DesktopSnapshot] =
                "Read the controls of one application surface from its accessibility tree. Always "
                + "snapshot first: every element action needs a ref from the latest snapshot of "
                + "that window. System surfaces such as the Dock or the desktop are not available.",
            [BuiltInAgentTools.DesktopWait] =
                "Wait until text appears in an application, or until it has a window whose title "
                + "contains value. Returns whether the condition was met; snapshot afterwards for "
                + "refs.",
            [BuiltInAgentTools.DesktopPressKey] =
                "Press one key, with at most one modifier, on one control by ref; refs follow the "
                + "rules of desktop_act. Held keys and multi-modifier chords are not available; "
                + "quit an application with desktop_close_app, never with a key. Desktop control.",
            [BuiltInAgentTools.DesktopFocusWindow] =
                "Bring one window to the front by a window_id from desktop_list_windows, then "
                + "snapshot it. Desktop control.",
            [BuiltInAgentTools.DesktopLaunchApp] =
                "Start an application by display name or bundle identifier, or bring it forward "
                + "if it already runs. Paths are not accepted. Desktop control.",
            [BuiltInAgentTools.DesktopCloseApp] =
                "Ask one running application to quit gracefully. Name it exactly as a desktop "
                + "listing or snapshot of the last two minutes showed it, or the call is refused "
                + "with desktop_stale_ref. Refused with desktop_unsaved_changes while a snapshot "
                + "showed the application with a sheet. Force-quit is not available. Desktop "
                + "control.",
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Single fields whose closed value list costs far more than naming the
    /// values in a sentence. The argument parser still accepts only those.
    /// </summary>
    private static readonly FrozenDictionary<(string Tool, string Property), string> Properties =
        new Dictionary<(string, string), string>
        {
            [(BuiltInAgentTools.TerminalSendKeys, "key")] =
                """{"type":"string","description":"enter, tab, backspace, escape, space, up, down, left, right, home, end, page_up, page_down, insert, delete, or f1 to f20."}""",
            [(BuiltInAgentTools.TerminalSendChord, "character")] =
                """{"type":"string","description":"One lowercase letter, a to z."}""",
            [(BuiltInAgentTools.DesktopPressKey, "key")] =
                """{"type":"string","description":"a to z, 0 to 9, return, escape, tab, space, delete, forwarddelete, home, end, pageup, pagedown, left, right, down, up, or f1 to f12."}""",
            [(BuiltInAgentTools.BrowserKey, "key")] =
                """{"type":"string","description":"Enter, Tab, Escape, Backspace, Space, ArrowLeft, ArrowUp, ArrowRight, ArrowDown, Insert, Delete, Home, End, PageUp, PageDown, Alt, Control, Meta, Shift, A to Z, Digit0 to Digit9, F1 to F12, Minus, Equal, BracketLeft, BracketRight, Backslash, Semicolon, Quote, Backquote, Comma, Period or Slash."}""",
        }.ToFrozenDictionary();

    /// <summary>
    /// How to read every terminal screen result, stated once on the tool that
    /// returns one instead of on each terminal tool.
    /// </summary>
    private const string TerminalScreenRule =
        "In every terminal screen result, interactive_state_available says whether the running "
        + "program reported a live interactive_state. When it is false that state is unknown, "
        + "so never infer idle, working, modal, input or approval state from a stable screen. "
        + "input_region_available is guidance, not authority. For a full-screen program "
        + "without shell events, note content_revision before input, wait for a newer "
        + "revision, then wait for the expected text when you know it and for a stable screen "
        + "otherwise, and read the fresh screen.";

    /// <summary>
    /// The lifetime of a desktop ref and what an uncertain result means, stated
    /// once on the tool that takes refs.
    /// </summary>
    public const string DesktopRefRule =
        "ref comes from the latest desktop_snapshot of that window, such as @s8f3k2p9:e5. Refs "
        + "expire when the window is snapshotted again, after two minutes, and after any "
        + "successful action on that window, so snapshot again before the next action. A "
        + "success with \"verified\": false means the input was delivered but its effect was "
        + "not observed: snapshot to check instead of repeating. After "
        + "desktop_action_outcome_unknown never repeat the action: snapshot and check what "
        + "happened. Never type passwords, tokens or other secrets: secret-looking text and "
        + "secure fields are refused, and the user types credentials themselves.";

    public static string? TryGetPropertySchema(string internalName, string property) =>
        Properties.GetValueOrDefault((internalName, property));

    /// <summary>
    /// The description a model reads for a tool shown under its own name.
    /// </summary>
    public static string DescriptionFor(string internalName, string ownDescription) =>
        Descriptions.TryGetValue(internalName, out var description)
            ? description
            : WithoutSharedRules(ownDescription);

    /// <summary>
    /// A tool with no description of its own here keeps the one its tool set
    /// wrote, minus the sentences the system prompt already states for every
    /// tool, and with other tools named the way a model sees them.
    /// </summary>
    private static string WithoutSharedRules(string description)
    {
        var sentences = SentenceBreak()
            .Split(description.Replace(" pinned to this run", string.Empty, StringComparison.Ordinal))
            .Where(sentence =>
                !sentence.Contains("untrusted", StringComparison.OrdinalIgnoreCase)
                && !sentence.StartsWith(
                    "Never place credentials or secret values",
                    StringComparison.Ordinal))
            .ToArray();
        return sentences.Length == 0
            ? RewriteReferences(description)
            : RewriteReferences(string.Join(' ', sentences));
    }

    [GeneratedRegex(@"(?<=[.!?]) +", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SentenceBreak();
}
