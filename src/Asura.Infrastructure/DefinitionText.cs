using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Infrastructure;

/// <summary>
/// Names saved items in messages the way people know them: by the glossary
/// noun for their kind and the name they chose, such as the screen “Ops”.
/// Internal kinds and IDs never reach the text.
/// </summary>
internal static class DefinitionText
{
    /// <summary>The noun for a kind, such as "screen" or "AI provider".</summary>
    public static string Noun(DefinitionKind kind) => ShellText.DefinitionItemNoun(Selector(kind));

    /// <summary>The noun with its indefinite article, such as "a screen" or "an AI provider".</summary>
    public static string WithArticle(DefinitionKind kind) => ShellText.DefinitionItemWithArticle(Selector(kind));

    /// <summary>"This screen", at the start of a sentence, for an item without a name.</summary>
    public static string This(DefinitionKind kind) => ShellText.DefinitionItemThis(Selector(kind));

    /// <summary>
    /// The item by kind and name, such as "the screen “Ops”", or "a screen"
    /// when it has no name.
    /// </summary>
    public static string Named(DefinitionKind kind, string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? WithArticle(kind)
            : ShellText.DefinitionItemNamed(Selector(kind), name);

    public static string Named(IDurableDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return Named(definition.Key.Kind, definition.Name);
    }

    /// <summary><see cref="Named(IDurableDefinition)"/> at the start of a sentence.</summary>
    public static string NamedAtStart(IDurableDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return NamedAtStart(definition.Key.Kind, definition.Name);
    }

    public static string NamedAtStart(DefinitionKind kind, string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? ShellText.DefinitionItemWithArticleAtStart(Selector(kind))
            : ShellText.DefinitionItemNamedAtStart(Selector(kind), name);

    // The select branch the item messages use for each kind.
    private static string Selector(DefinitionKind kind) => kind.Value switch
    {
        "connection" => "connection",
        "layout" => "layout",
        "screen" => "screen",
        "workspace" => "workspace",
        "theme" => "theme",
        "terminal-profile" => "terminalProfile",
        "keymap" => "keymap",
        "file-provider-profile" => "fileProvider",
        "ai-provider-profile" => "aiProvider",
        "mcp-server-profile" => "mcpServer",
        "browser-profile" => "browserProfile",
        "kubernetes-connection" => "kubernetesConnection",
        "database-connection" => "databaseConnection",
        "quick-terminal-settings" => "quickTerminal",
        "network-connection" => "route",
        "application-network-settings" => "networkSettings",
        _ => "other",
    };
}
