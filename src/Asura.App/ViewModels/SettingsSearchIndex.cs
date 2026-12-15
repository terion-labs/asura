using System.Collections.Concurrent;
using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// The Settings pages as the sidebar lists them, each with the one name its
/// sidebar item, its heading and the Settings window's title all use.
/// </summary>
public static class SettingsPanes
{
    /// <summary>The pages in sidebar order. MCP is a section of the AI page.</summary>
    public static IReadOnlyList<SettingsPage> Sidebar { get; } =
    [
        SettingsPage.Appearance,
        SettingsPage.Workspaces,
        SettingsPage.Keybindings,
        SettingsPage.Notifications,
        SettingsPage.Connections,
        SettingsPage.Networking,
        SettingsPage.Agent,
        SettingsPage.Files,
        SettingsPage.Browser,
        SettingsPage.Terminal,
        SettingsPage.QuickTerminal,
        SettingsPage.Git,
        SettingsPage.Secrets,
        SettingsPage.Diagnostics,
        SettingsPage.About,
    ];

    public static string Title(SettingsPage page) => page switch
    {
        SettingsPage.Appearance => SettingsText.NavAppearanceLabel,
        SettingsPage.Workspaces => SettingsText.NavWorkspacesScreensLabel,
        SettingsPage.Connections => SettingsText.NavConnectionsLabel,
        SettingsPage.Networking => SettingsText.NavNetworkingLabel,
        SettingsPage.Keybindings => SettingsText.NavKeyboardShortcutsLabel,
        SettingsPage.Files => SettingsText.NavFilesTransfersLabel,
        SettingsPage.Browser => SettingsText.NavBrowserLabel,
        SettingsPage.Terminal => SettingsText.NavTerminalLabel,
        SettingsPage.QuickTerminal => SettingsText.NavQuickTerminalLabel,
        SettingsPage.Git => "Git",
        SettingsPage.Notifications => SettingsText.NavNotificationsLabel,
        SettingsPage.Secrets => SettingsText.NavSecuritySecretsLabel,
        SettingsPage.Diagnostics => SettingsText.NavDataDiagnosticsLabel,
        SettingsPage.Agent or SettingsPage.Mcp => SettingsText.NavAILabel,
        SettingsPage.About => SettingsText.NavAboutLabel,
        _ => SettingsText.SettingsWindowTitle,
    };

    /// <summary>The sidebar page that shows <paramref name="page"/>.</summary>
    public static SettingsPage SidebarPage(SettingsPage page) =>
        page == SettingsPage.Mcp ? SettingsPage.Agent : page;

    /// <summary>A page stored by name, or null for a name this build doesn't know.</summary>
    public static SettingsPage? Parse(string? name) =>
        Enum.TryParse<SettingsPage>(name, ignoreCase: false, out var page)
        && Enum.IsDefined(page)
            ? page
            : null;
}

/// <summary>
/// What the Settings search field matches: each page's name, the words people
/// use for what is on it, and the text of its rows. A query matches when every
/// word of it appears in one entry, so "dark mode" finds Appearance and "ssh
/// tmux" finds the multiplexing row without matching every page that says
/// "SSH" somewhere. A page's name and words are entries in the language Asura
/// runs in and in English, so the English words people type out of habit
/// still find the page.
/// </summary>
public sealed class SettingsSearchIndex
{
    private static readonly ConcurrentDictionary<(string Culture, SettingsPage Page), string[]> PageTextCache = new();

    private readonly List<(SettingsPage Page, string Text)> _entries = [];

    public SettingsSearchIndex()
    {
        foreach (var page in SettingsPanes.Sidebar)
        {
            foreach (var text in PageTexts(page))
            {
                Add(page, text);
            }
        }
    }

    /// <summary>Adds the text of something on <paramref name="page"/>: a row, a heading.</summary>
    public void Add(SettingsPage page, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            _entries.Add((SettingsPanes.SidebarPage(page), text));
        }
    }

    /// <summary>The pages with something matching <paramref name="query"/>, in sidebar order.</summary>
    public IReadOnlyList<SettingsPage> Match(string? query)
    {
        var tokens = Tokens(query);
        if (tokens.Length == 0)
        {
            return SettingsPanes.Sidebar;
        }

        var matched = _entries
            .Where(entry => Contains(entry.Text, tokens))
            .Select(entry => entry.Page)
            .ToHashSet();
        return [.. SettingsPanes.Sidebar.Where(matched.Contains)];
    }

    /// <summary>
    /// Whether the page itself answers the query — its name or its keywords —
    /// in which case every row on it stays in view.
    /// </summary>
    public static bool MatchesPage(SettingsPage page, string? query)
    {
        var tokens = Tokens(query);
        if (tokens.Length == 0)
        {
            return true;
        }

        return PageTexts(SettingsPanes.SidebarPage(page)).Any(text => Contains(text, tokens));
    }

    /// <summary>Whether one piece of text holds every word of the query.</summary>
    public static bool Matches(string? text, string? query)
    {
        var tokens = Tokens(query);
        return tokens.Length == 0 || (text is not null && Contains(text, tokens));
    }

    /// <summary>
    /// A page's name and search words, in the current language and in
    /// English. The language is fixed while Asura runs; the cache is keyed by
    /// it only so tests can change it.
    /// </summary>
    private static string[] PageTexts(SettingsPage page) =>
        PageTextCache.GetOrAdd(
            (CultureInfo.CurrentUICulture.Name, page),
            static key =>
            {
                var title = () => SettingsPanes.Title(key.Page);
                var keywords = () => Keywords(key.Page);
                return [.. new[] { title(), keywords(), EnglishText.Of(title), EnglishText.Of(keywords) }
                    .Where(text => text.Length > 0)
                    .Distinct(StringComparer.Ordinal)];
            });

    private static string Keywords(SettingsPage page) => page switch
    {
        SettingsPage.Appearance => SettingsText.SearchKeywordsAppearance,
        SettingsPage.Workspaces => SettingsText.SearchKeywordsWorkspaces,
        SettingsPage.Connections => SettingsText.SearchKeywordsConnections,
        SettingsPage.Networking => SettingsText.SearchKeywordsNetworking,
        SettingsPage.Keybindings => SettingsText.SearchKeywordsKeybindings,
        SettingsPage.Files => SettingsText.SearchKeywordsFiles,
        SettingsPage.Browser => SettingsText.SearchKeywordsBrowser,
        SettingsPage.Terminal => SettingsText.SearchKeywordsTerminal,
        SettingsPage.QuickTerminal => SettingsText.SearchKeywordsQuickTerminal,
        SettingsPage.Git => SettingsText.SearchKeywordsGit,
        SettingsPage.Notifications => SettingsText.SearchKeywordsNotifications,
        SettingsPage.Secrets => SettingsText.SearchKeywordsSecrets,
        SettingsPage.Diagnostics => SettingsText.SearchKeywordsDiagnostics,
        SettingsPage.Agent => SettingsText.SearchKeywordsAgent,
        SettingsPage.About => SettingsText.SearchKeywordsAbout,
        _ => string.Empty,
    };

    private static string[] Tokens(string? query) =>
        string.IsNullOrWhiteSpace(query)
            ? []
            : query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool Contains(string text, string[] tokens) =>
        tokens.All(token => text.Contains(token, StringComparison.CurrentCultureIgnoreCase));
}
