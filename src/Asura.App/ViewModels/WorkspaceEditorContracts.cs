using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public enum WorkspaceEditorEntryKind
{
    Connection,
    SavedScreen,
    WorkspaceTab,
}

/// <summary>
/// The tabs of a workspace's settings, in the order the tab strip shows
/// them. The values are the strip's segment indexes.
/// </summary>
public enum WorkspaceSettingsSection
{
    /// <summary>What the workspace is: its name, mark, and environment.</summary>
    General,

    /// <summary>What it opens.</summary>
    Tabs,

    /// <summary>The connections only it lists.</summary>
    Connections,

    /// <summary>The route its traffic takes.</summary>
    Network,

    /// <summary>Its AI agent.</summary>
    Ai,
}

public enum WorkspaceEditorCancelDisposition
{
    Close,
    ConfirmDiscard,
}

public sealed record WorkspaceEditorSaveRequest(
    WorkspaceDefinition Definition,
    long? ExpectedRevision);

public sealed record WorkspaceEditorOperationResult(
    bool IsSuccess,
    WorkspaceEntryId? EntryId,
    string? Error)
{
    public static WorkspaceEditorOperationResult Applied(WorkspaceEntryId entryId) =>
        new(true, entryId, null);

    public static WorkspaceEditorOperationResult Rejected(string error) =>
        new(false, null, error);
}

/// <summary>
/// What a new tab opens.
///
/// A tab holds one thing: a connection, or a screen. "Just for this workspace"
/// qualifies that thing rather than the tab — a screen created here belongs to
/// the workspace and nothing else opens it, where a linked one stays shared.
/// </summary>
public abstract record WorkspaceTabSource
{
    private WorkspaceTabSource()
    {
    }

    /// <summary>A saved connection, opened as its own tab.</summary>
    public sealed record Connection(ConnectionId Id) : WorkspaceTabSource;

    /// <summary>A saved screen, still shared: later edits to it apply here too.</summary>
    public sealed record LinkedScreen(ScreenId Id) : WorkspaceTabSource;

    /// <summary>A copy of a saved screen, from here on this workspace's alone.</summary>
    public sealed record CopiedScreen(ScreenId Id) : WorkspaceTabSource;

    /// <summary>A screen that exists only in this workspace, built from a layout.</summary>
    public sealed record NewScreen(LayoutId LayoutId, string Name) : WorkspaceTabSource;
}

public sealed record WorkspaceScreenOption(
    ScreenId Id,
    string Name,
    string LayoutName,
    bool IsAvailable)
{
    public string DisplayName => IsAvailable
        ? $"{Name} · {LayoutName}"
        : WorkspacesText.MissingOption(Name);
}

public sealed record WorkspaceLayoutOption(
    LayoutId Id,
    string Name,
    bool IsAvailable,
    LayoutDefinition? Definition)
{
    public string DisplayName => IsAvailable ? Name : WorkspacesText.MissingOption(Name);
}

public sealed record WorkspaceLayoutSlotOption(
    LayoutSlotId Id,
    string Name,
    bool IsAvailable)
{
    public string DisplayName => IsAvailable ? Name : WorkspacesText.MissingOption(Name);
}

/// <summary>
/// A workspace named where the app's settings say who doesn't follow them,
/// and the tab of its settings the name leads to.
/// </summary>
public sealed record WorkspaceSettingsLink(
    WorkspaceId Id,
    string Name,
    WorkspaceSettingsSection Section)
{
    public string AccessibleName =>
        WorkspacesText.SettingsLinkAccessibleName(Name, WorkspaceEditorViewModel.SectionTitle(Section));

    /// <summary>
    /// The workspaces <paramref name="hasOwn"/> picks, in name order, each
    /// leading to <paramref name="section"/>.
    /// </summary>
    public static IReadOnlyList<WorkspaceSettingsLink> For(
        IEnumerable<WorkspaceDefinition> workspaces,
        WorkspaceSettingsSection section,
        Func<WorkspaceDefinition, bool> hasOwn) =>
        [.. workspaces
            .Where(hasOwn)
            .OrderBy(workspace => workspace.Name, DisplayOrder.Instance)
            .ThenBy(workspace => workspace.Id.Value, StringComparer.Ordinal)
            .Select(workspace => new WorkspaceSettingsLink(workspace.Id, workspace.Name, section))];
}

/// <summary>
/// A saved connection being moved into one workspace, or back to all of them
/// when <see cref="Owner"/> is null.
/// </summary>
public sealed record ConnectionMoveRequest(
    LauncherConnectionViewModel Connection,
    WorkspaceId? Owner);

/// <summary>
/// The connections a workspace's settings show: the ones only it lists, how
/// many more every workspace shares, and the credentials stored for its own
/// connections and routes.
/// </summary>
public sealed record WorkspaceOwnConnections(
    IReadOnlyList<LauncherConnectionViewModel> Own,
    int SharedCount)
{
    public static WorkspaceOwnConnections None { get; } = new([], 0);

    public IReadOnlyList<SecretMetadataViewModel> Credentials { get; init; } = [];
}

/// <summary>
/// What a workspace gets where it follows the app default, so the editor can
/// say what "Use App Default" means today. A null member is one the editor
/// was not told.
/// </summary>
public sealed record WorkspaceAppDefaults(
    AgentPolicy? AgentPolicy = null,
    TerminalMultiplexingMode? TerminalMultiplexing = null,
    bool? IsolatesBrowserProfile = null)
{
    public static WorkspaceAppDefaults Unknown { get; } = new();
}

public sealed record WorkspaceTerminalMultiplexingOption(
    TerminalMultiplexingMode? Mode,
    string DisplayName);

public sealed record WorkspaceBrowserProfileOption(
    WorkspaceBrowserProfileMode? Mode,
    string DisplayName);

/// <summary>
/// One choice in the workspace icon picker. <paramref name="Keywords"/> exists so
/// the picker can be searched by purpose ("prod", "db") and not only by the
/// icon's own name.
/// </summary>
public sealed record WorkspaceIconOption(
    string Id,
    string Name,
    Symbol Symbol = Symbol.Window,
    string Keywords = "")
{
    public bool Matches(string term) =>
        Name.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Id.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Keywords.Contains(term, StringComparison.OrdinalIgnoreCase);
}
