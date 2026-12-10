using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Agent, AI provider and MCP text that puts a bound value into a vocabulary message.</summary>
public static class AgentTextConverters
{
    /// <summary>"Expires …" on a permission request card.</summary>
    public static IValueConverter CapabilityRequestExpires { get; } = Message(AgentText.CapabilityRequestExpires);

    /// <summary>"Expires · …" on a question card.</summary>
    public static IValueConverter QuestionExpires { get; } = Message(AgentText.QuestionExpires);

    /// <summary>"In production-api" on an approval card.</summary>
    public static IValueConverter ApprovalTargetIn { get; } = Message(AgentText.ApprovalTargetIn);

    /// <summary>Accessibility name of a reply's token usage.</summary>
    public static IValueConverter TokenUsageName { get; } = Message(AgentText.TokenUsageName);

    /// <summary>"Running in …" for the active tool.</summary>
    public static IValueConverter ActiveToolRunningIn { get; } = Message(AgentText.ActiveToolRunningIn);

    /// <summary>"Tool: …" for the active tool.</summary>
    public static IValueConverter ActiveToolName { get; } = Message(AgentText.ActiveToolName);

    /// <summary>"Target: …" for the active tool.</summary>
    public static IValueConverter ActiveToolTarget { get; } = Message(AgentText.ActiveToolTarget);

    /// <summary>Accessibility name of the button that cancels the current terminal action.</summary>
    public static IValueConverter CancelActionName { get; } = Message(AgentText.CancelActionName);

    /// <summary>Accessibility name of a recorded action's details.</summary>
    public static IValueConverter AuditEntryDetailsName { get; } = Message(AgentText.AuditEntryDetailsName);

    /// <summary>Accessibility name of the button that removes an attached image.</summary>
    public static IValueConverter RemoveAttachedImageName { get; } = Message(AgentText.RemoveAttachedImageName);

    /// <summary>Accessibility name of the button that removes an attached file.</summary>
    public static IValueConverter RemoveAttachedFileName { get; } = Message(AgentText.RemoveAttachedFileName);

    /// <summary>Accessibility name of the button that moves an MCP server row up.</summary>
    public static IValueConverter McpMoveRowUpName { get; } = Message(AgentText.McpMoveRowUpName);

    /// <summary>Accessibility name of the button that moves an MCP server row down.</summary>
    public static IValueConverter McpMoveRowDownName { get; } = Message(AgentText.McpMoveRowDownName);

    /// <summary>Accessibility name of the button that removes an MCP server row.</summary>
    public static IValueConverter McpRemoveRowName { get; } = Message(AgentText.McpRemoveRowName);

    /// <summary>Subtitle of the MCP server trust confirmation, naming the server.</summary>
    public static IValueConverter McpTrustSubtitle { get; } = Message(AgentText.McpTrustSubtitle);

    /// <summary>"Credential · …" in the MCP server trust confirmation.</summary>
    public static IValueConverter McpTrustCredentialReference { get; } = Message(AgentText.McpTrustCredentialReference);

    /// <summary>Accessibility name of the Store API Key button, naming the secret store.</summary>
    public static string ProviderStoreApiKeyName => AgentText.ProviderStoreApiKeyName(PlatformTerms.SecretStore);

    /// <summary>Note under the API key field, naming the secret store.</summary>
    public static string ProviderStoreApiKeyNote => AgentText.ProviderStoreApiKeyNote(PlatformTerms.SecretStore);

    /// <summary>Help text of the AI Settings button when no provider is connected, naming the secret store.</summary>
    public static string SetupCredentialsHelp => AgentText.SetupCredentialsHelp(PlatformTerms.SecretStore);

    private static FuncValueConverter<object?, string?> Message(Func<string, string> format) =>
        new(value => value is null ? null : format(System.Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty));
}
