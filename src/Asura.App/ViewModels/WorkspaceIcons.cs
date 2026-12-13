using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

/// <summary>
/// The workspace icon catalog.
///
/// This is the single place that knows which icon identifiers a workspace may
/// store and what each one draws as. The identifier is what persists, so the
/// catalog can grow without touching stored definitions — but the mapping must
/// live in one place, or a workspace picks an icon in the editor and renders a
/// different one in the shell.
/// </summary>
internal static class WorkspaceIcons
{
    /// <summary>
    /// Keywords let the picker find an icon by what it is for rather than only
    /// by its own name — "prod" should reach the rocket, "db" the database.
    /// The name and keywords match in English as well as in the language Asura
    /// runs in, which is fixed until it restarts.
    /// </summary>
    public static IReadOnlyList<WorkspaceIconOption> All { get; } = Build();

    /// <summary>
    /// The icons the picker offers without being asked. The full catalog is a
    /// wall of tiles, and a wall is read as "choose carefully" rather than
    /// "choose"; these ten cover what workspaces are usually named after, and
    /// the rest stay one search away.
    /// </summary>
    public static IReadOnlyList<WorkspaceIconOption> Common { get; } =
        [.. new[]
        {
            WorkspaceDefinition.DefaultIcon,
            "rocket",
            "code",
            "database",
            "pulse",
            "terminal",
            "layers",
            "cloud",
            "server",
            "folder",
        }
        .Select(id => All.Single(option => string.Equals(option.Id, id, StringComparison.Ordinal)))];

    private static readonly Dictionary<string, WorkspaceIconOption> ById =
        All.ToDictionary(option => option.Id, StringComparer.Ordinal);

    /// <summary>
    /// The catalog entry behind an identifier, or the default one. Callers that
    /// only draw an icon want <see cref="SymbolFor"/>; this exists for the ones
    /// that also need its name.
    /// </summary>
    public static WorkspaceIconOption OptionFor(string? icon) =>
        icon is not null && ById.TryGetValue(icon, out var option) ? option : All[0];

    /// <summary>
    /// An unknown identifier draws the default rather than nothing, so a
    /// definition written by a newer build still renders here.
    /// </summary>
    public static Symbol SymbolFor(string? icon) =>
        icon is not null && ById.TryGetValue(icon, out var option)
            ? option.Symbol
            : Symbol.Window;

    /// <summary>The durable icon that initially identifies a runtime panel's tab.</summary>
    public static string ForPanel(PanelKind kind) => kind switch
    {
        PanelKind.Terminal => "terminal",
        PanelKind.Browser => "globe",
        PanelKind.FileViewer => "folder",
        PanelKind.Statistics => "pulse",
        PanelKind.ProcessMonitor => "gauge",
        PanelKind.DatabaseViewer => "database",
        PanelKind.Docker => "box",
        PanelKind.Git => "branch",
        PanelKind.Kubernetes => "cloud",
        PanelKind.Placeholder => WorkspaceDefinition.DefaultIcon,
        _ => WorkspaceDefinition.DefaultIcon,
    };

    /// <summary>The catalog in the current language.</summary>
    internal static IReadOnlyList<WorkspaceIconOption> Build() =>
    [
        Icon(WorkspaceDefinition.DefaultIcon, () => WorkspacesText.IconWorkspace, Symbol.Window, () => WorkspacesText.IconWorkspaceKeywords),
        Icon("terminal", () => WorkspacesText.IconTerminal, Symbol.WindowConsole, () => WorkspacesText.IconTerminalKeywords),
        Icon("server", () => WorkspacesText.IconServer, Symbol.Server, () => WorkspacesText.IconServerKeywords),
        Icon("code", () => WorkspacesText.IconCode, Symbol.Code, () => WorkspacesText.IconCodeKeywords),
        Icon("cloud", () => WorkspacesText.IconCloud, Symbol.Cloud, () => WorkspacesText.IconCloudKeywords),
        Icon("database", () => WorkspacesText.IconDatabase, Symbol.Database, () => WorkspacesText.IconDatabaseKeywords),
        Icon("folder", () => WorkspacesText.IconFolder, Symbol.Folder, () => WorkspacesText.IconFolderKeywords),
        Icon("globe", () => WorkspacesText.IconGlobe, Symbol.Globe, () => WorkspacesText.IconGlobeKeywords),
        Icon("star", () => WorkspacesText.IconStar, Symbol.Star, () => WorkspacesText.IconStarKeywords),
        Icon("rocket", () => WorkspacesText.IconRocket, Symbol.Rocket, () => WorkspacesText.IconRocketKeywords),
        Icon("pulse", () => WorkspacesText.IconPulse, Symbol.PulseSquare, () => WorkspacesText.IconPulseKeywords),
        Icon("gauge", () => WorkspacesText.IconGauge, Symbol.Gauge, () => WorkspacesText.IconGaugeKeywords),
        Icon("layers", () => WorkspacesText.IconLayers, Symbol.Layer, () => WorkspacesText.IconLayersKeywords),
        Icon("shield", () => WorkspacesText.IconShield, Symbol.Shield, () => WorkspacesText.IconShieldKeywords),
        Icon("key", () => WorkspacesText.IconKey, Symbol.Key, () => WorkspacesText.IconKeyKeywords),
        Icon("bot", () => WorkspacesText.IconBot, Symbol.Bot, () => WorkspacesText.IconBotKeywords),
        Icon("flash", () => WorkspacesText.IconFlash, Symbol.Flash, () => WorkspacesText.IconFlashKeywords),
        Icon("branch", () => WorkspacesText.IconBranch, Symbol.Branch, () => WorkspacesText.IconBranchKeywords),
        Icon("bug", () => WorkspacesText.IconBug, Symbol.Bug, () => WorkspacesText.IconBugKeywords),
        Icon("beaker", () => WorkspacesText.IconBeaker, Symbol.Beaker, () => WorkspacesText.IconBeakerKeywords),
        Icon("building", () => WorkspacesText.IconBuilding, Symbol.Building, () => WorkspacesText.IconBuildingKeywords),
        Icon("people", () => WorkspacesText.IconPeople, Symbol.People, () => WorkspacesText.IconPeopleKeywords),
        Icon("book", () => WorkspacesText.IconBook, Symbol.Book, () => WorkspacesText.IconBookKeywords),
        Icon("bookmark", () => WorkspacesText.IconBookmark, Symbol.Bookmark, () => WorkspacesText.IconBookmarkKeywords),
        Icon("calendar", () => WorkspacesText.IconCalendar, Symbol.Calendar, () => WorkspacesText.IconCalendarKeywords),
        Icon("timer", () => WorkspacesText.IconTimer, Symbol.Timer, () => WorkspacesText.IconTimerKeywords),
        Icon("archive", () => WorkspacesText.IconArchive, Symbol.Archive, () => WorkspacesText.IconArchiveKeywords),
        Icon("storage", () => WorkspacesText.IconStorage, Symbol.Storage, () => WorkspacesText.IconStorageKeywords),
        Icon("box", () => WorkspacesText.IconBox, Symbol.Box, () => WorkspacesText.IconBoxKeywords),
        Icon("desktop", () => WorkspacesText.IconDesktop, Symbol.Desktop, () => WorkspacesText.IconDesktopKeywords),
        Icon("grid", () => WorkspacesText.IconGrid, Symbol.Grid, () => WorkspacesText.IconGridKeywords),
        Icon("home", () => WorkspacesText.IconHome, Symbol.Home, () => WorkspacesText.IconHomeKeywords),
        Icon("heart", () => WorkspacesText.IconHeart, Symbol.Heart, () => WorkspacesText.IconHeartKeywords),
        Icon("fire", () => WorkspacesText.IconFire, Symbol.Fire, () => WorkspacesText.IconFireKeywords),
        Icon("flag", () => WorkspacesText.IconFlag, Symbol.Flag, () => WorkspacesText.IconFlagKeywords),
        Icon("wrench", () => WorkspacesText.IconWrench, Symbol.Wrench, () => WorkspacesText.IconWrenchKeywords),
    ];

    private static WorkspaceIconOption Icon(
        string id,
        Func<string> name,
        Symbol symbol,
        Func<string> keywords) =>
        new(
            id,
            name(),
            symbol,
            string.Join(
                ' ',
                new[] { keywords(), EnglishText.Of(name), EnglishText.Of(keywords) }.Distinct(StringComparer.Ordinal)));

    public static IReadOnlyList<WorkspaceIconOption> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return All;
        }

        var terms = query.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Every term has to match something, so a second word narrows the result
        // rather than widening it.
        return [.. All.Where(option => terms.All(term => option.Matches(term)))];
    }
}
