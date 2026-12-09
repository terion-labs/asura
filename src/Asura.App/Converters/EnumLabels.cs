using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Asura.Git;

namespace Asura.App.Converters;

/// <summary>
/// The label of each enum value a person picks from a pop-up menu, from the
/// vocabulary. Every type here is in <see cref="DisplayedTypes"/>, and a test
/// walks every member of every listed type, so a member added without a
/// label fails the build's tests rather than showing its identifier.
/// </summary>
internal static class EnumLabels
{
    /// <summary>The enum types whose values reach the screen through <see cref="EnumDisplayConverter"/>.</summary>
    public static IReadOnlyList<Type> DisplayedTypes { get; } =
    [
        typeof(AiProviderKind),
        typeof(AiProviderProtocol),
        typeof(GitHostingProvider),
        typeof(GitRebaseAction),
        typeof(ConnectionAuthenticationChoice),
        typeof(SshHostKeyPolicy),
        typeof(FtpSecurityMode),
        typeof(FtpConnectionMode),
        typeof(SmbCredentialMode),
        typeof(FileEntrySortField),
        typeof(FileEntrySortDirection),
        typeof(FileBrowserViewMode),
        typeof(RedisSubscriptionKind),
        typeof(FailedSequenceBehavior),
        typeof(SecretKind),
        typeof(PlatformProfile),
        typeof(BrowserAuthenticationScheme),
        typeof(TerminalCursorStyle),
        typeof(TerminalClipboardAccess),
        typeof(TerminalLinkPolicy),
        typeof(TerminalShellIntegrationMode),
        typeof(TerminalBellMode),
        typeof(TerminalCompatibilityProfile),
    ];

    /// <summary>The label for <paramref name="value"/>, or null when it has none.</summary>
    public static string? For(Enum value) => value switch
    {
        AiProviderKind member => member switch
        {
            AiProviderKind.Anthropic => AgentText.AiProviderKindAnthropic,
            AiProviderKind.OpenAi => AgentText.AiProviderKindOpenAi,
            AiProviderKind.OpenAiCompatible => AgentText.AiProviderKindOpenAiCompatible,
            AiProviderKind.Google => AgentText.AiProviderKindGoogle,
            AiProviderKind.XAi => AgentText.AiProviderKindXAi,
            AiProviderKind.DeepSeek => AgentText.AiProviderKindDeepSeek,
            AiProviderKind.MoonshotAi => AgentText.AiProviderKindMoonshotAi,
            AiProviderKind.OpenRouter => AgentText.AiProviderKindOpenRouter,
            AiProviderKind.GitHubCopilot => AgentText.AiProviderKindGitHubCopilot,
            AiProviderKind.Bedrock => AgentText.AiProviderKindBedrock,
            AiProviderKind.Ollama => AgentText.AiProviderKindOllama,
            _ => null,
        },
        AiProviderProtocol member => member switch
        {
            AiProviderProtocol.AnthropicMessages => AgentText.AiProviderProtocolAnthropicMessages,
            AiProviderProtocol.OpenAiResponses => AgentText.AiProviderProtocolOpenAiResponses,
            AiProviderProtocol.OpenAiChatCompletions => AgentText.AiProviderProtocolOpenAiChatCompletions,
            AiProviderProtocol.GitHubCopilot => AgentText.AiProviderProtocolGitHubCopilot,
            AiProviderProtocol.GoogleGenerativeAi => AgentText.AiProviderProtocolGoogleGenerativeAi,
            AiProviderProtocol.AmazonBedrockConverse => AgentText.AiProviderProtocolAmazonBedrockConverse,
            _ => null,
        },
        GitHostingProvider member => member switch
        {
            GitHostingProvider.GitHub => GitText.GitHostingProviderGitHub,
            GitHostingProvider.GitLab => GitText.GitHostingProviderGitLab,
            _ => null,
        },
        GitRebaseAction member => member switch
        {
            GitRebaseAction.Pick => GitText.GitRebaseActionPick,
            GitRebaseAction.Reword => GitText.GitRebaseActionReword,
            GitRebaseAction.Edit => GitText.GitRebaseActionEdit,
            GitRebaseAction.Squash => GitText.GitRebaseActionSquash,
            GitRebaseAction.Fixup => GitText.GitRebaseActionFixup,
            GitRebaseAction.Drop => GitText.GitRebaseActionDrop,
            _ => null,
        },
        ConnectionAuthenticationChoice member => member switch
        {
            ConnectionAuthenticationChoice.SystemConfiguration => ConnectionsText.ConnectionAuthenticationChoiceSystemConfiguration,
            ConnectionAuthenticationChoice.SshAgent => ConnectionsText.ConnectionAuthenticationChoiceSshAgent,
            ConnectionAuthenticationChoice.Password => ConnectionsText.ConnectionAuthenticationChoicePassword,
            ConnectionAuthenticationChoice.PrivateKey => ConnectionsText.ConnectionAuthenticationChoicePrivateKey,
            _ => null,
        },
        SshHostKeyPolicy member => member switch
        {
            SshHostKeyPolicy.NotApplicable => ConnectionsText.SshHostKeyPolicyNotApplicable,
            SshHostKeyPolicy.Strict => ConnectionsText.SshHostKeyPolicyStrict,
            SshHostKeyPolicy.AcceptNew => ConnectionsText.SshHostKeyPolicyAcceptNew,
            SshHostKeyPolicy.InsecureIgnore => ConnectionsText.SshHostKeyPolicyInsecureIgnore,
            _ => null,
        },
        FtpSecurityMode member => member switch
        {
            FtpSecurityMode.Plaintext => ConnectionsText.FtpSecurityModePlaintext,
            FtpSecurityMode.ExplicitTls => ConnectionsText.FtpSecurityModeExplicitTls,
            FtpSecurityMode.ImplicitTls => ConnectionsText.FtpSecurityModeImplicitTls,
            _ => null,
        },
        FtpConnectionMode member => member switch
        {
            FtpConnectionMode.AutoPassive => ConnectionsText.FtpConnectionModeAutoPassive,
            FtpConnectionMode.Passive => ConnectionsText.FtpConnectionModePassive,
            FtpConnectionMode.Active => ConnectionsText.FtpConnectionModeActive,
            _ => null,
        },
        SmbCredentialMode member => member switch
        {
            SmbCredentialMode.Guest => ConnectionsText.SmbCredentialModeGuest,
            SmbCredentialMode.UsernamePassword => ConnectionsText.SmbCredentialModeUsernamePassword,
            _ => null,
        },
        FileEntrySortField member => member switch
        {
            FileEntrySortField.Name => FilesText.FileEntrySortFieldName,
            FileEntrySortField.Kind => FilesText.FileEntrySortFieldKind,
            FileEntrySortField.Size => FilesText.FileEntrySortFieldSize,
            FileEntrySortField.Modified => FilesText.FileEntrySortFieldModified,
            _ => null,
        },
        FileEntrySortDirection member => member switch
        {
            FileEntrySortDirection.Ascending => FilesText.FileEntrySortDirectionAscending,
            FileEntrySortDirection.Descending => FilesText.FileEntrySortDirectionDescending,
            _ => null,
        },
        FileBrowserViewMode member => member switch
        {
            FileBrowserViewMode.Details => FilesText.FileBrowserViewModeDetails,
            FileBrowserViewMode.List => FilesText.FileBrowserViewModeList,
            FileBrowserViewMode.Grid => FilesText.FileBrowserViewModeGrid,
            _ => null,
        },
        RedisSubscriptionKind member => member switch
        {
            RedisSubscriptionKind.Channel => RedisText.RedisSubscriptionKindChannel,
            RedisSubscriptionKind.Pattern => RedisText.RedisSubscriptionKindPattern,
            RedisSubscriptionKind.Shard => RedisText.RedisSubscriptionKindShard,
            _ => null,
        },
        FailedSequenceBehavior member => member switch
        {
            FailedSequenceBehavior.DiscardAndShowHint => SettingsText.FailedSequenceBehaviorDiscardAndShowHint,
            FailedSequenceBehavior.PassThrough => SettingsText.FailedSequenceBehaviorPassThrough,
            _ => null,
        },
        SecretKind member => member switch
        {
            SecretKind.Password => SettingsText.SecretKindPassword,
            SecretKind.PrivateKey => SettingsText.SecretKindPrivateKey,
            SecretKind.Passphrase => SettingsText.SecretKindPassphrase,
            SecretKind.Token => SettingsText.SecretKindToken,
            SecretKind.ApiKey => SettingsText.SecretKindApiKey,
            SecretKind.Certificate => SettingsText.SecretKindCertificate,
            SecretKind.Other => SettingsText.SecretKindOther,
            _ => null,
        },
        PlatformProfile member => member switch
        {
            PlatformProfile.Automatic => SettingsText.PlatformProfileAutomatic,
            PlatformProfile.MacOsClassic => SettingsText.PlatformProfileMacOsClassic,
            PlatformProfile.MacOsLiquidGlass => SettingsText.PlatformProfileMacOsLiquidGlass,
            PlatformProfile.Windows11 => SettingsText.PlatformProfileWindows11,
            PlatformProfile.Gnome => SettingsText.PlatformProfileGnome,
            PlatformProfile.Kde => SettingsText.PlatformProfileKde,
            PlatformProfile.Asura => SettingsText.PlatformProfileAsura,
            PlatformProfile.Custom => SettingsText.PlatformProfileCustom,
            _ => null,
        },
        BrowserAuthenticationScheme member => member switch
        {
            BrowserAuthenticationScheme.Basic => BrowserText.BrowserAuthenticationSchemeBasic,
            BrowserAuthenticationScheme.Digest => BrowserText.BrowserAuthenticationSchemeDigest,
            _ => null,
        },
        TerminalCursorStyle member => member switch
        {
            TerminalCursorStyle.Block => TerminalText.TerminalCursorStyleBlock,
            TerminalCursorStyle.Bar => TerminalText.TerminalCursorStyleBar,
            TerminalCursorStyle.Underline => TerminalText.TerminalCursorStyleUnderline,
            _ => null,
        },
        TerminalClipboardAccess member => member switch
        {
            TerminalClipboardAccess.Ask => TerminalText.TerminalClipboardAccessAsk,
            TerminalClipboardAccess.Allow => TerminalText.TerminalClipboardAccessAllow,
            TerminalClipboardAccess.Deny => TerminalText.TerminalClipboardAccessDeny,
            _ => null,
        },
        TerminalLinkPolicy member => member switch
        {
            TerminalLinkPolicy.ConfirmBeforeOpen => TerminalText.TerminalLinkPolicyConfirmBeforeOpen,
            TerminalLinkPolicy.Open => TerminalText.TerminalLinkPolicyOpen,
            TerminalLinkPolicy.Disabled => TerminalText.TerminalLinkPolicyDisabled,
            _ => null,
        },
        TerminalShellIntegrationMode member => member switch
        {
            TerminalShellIntegrationMode.Detect => TerminalText.TerminalShellIntegrationModeDetect,
            TerminalShellIntegrationMode.Disabled => TerminalText.TerminalShellIntegrationModeDisabled,
            TerminalShellIntegrationMode.Bash => TerminalText.TerminalShellIntegrationModeBash,
            TerminalShellIntegrationMode.Elvish => TerminalText.TerminalShellIntegrationModeElvish,
            TerminalShellIntegrationMode.Fish => TerminalText.TerminalShellIntegrationModeFish,
            TerminalShellIntegrationMode.Nushell => TerminalText.TerminalShellIntegrationModeNushell,
            TerminalShellIntegrationMode.Zsh => TerminalText.TerminalShellIntegrationModeZsh,
            _ => null,
        },
        TerminalBellMode member => member switch
        {
            TerminalBellMode.Visual => TerminalText.TerminalBellModeVisual,
            TerminalBellMode.System => TerminalText.TerminalBellModeSystem,
            TerminalBellMode.SystemAndVisual => TerminalText.TerminalBellModeSystemAndVisual,
            TerminalBellMode.Disabled => TerminalText.TerminalBellModeDisabled,
            _ => null,
        },
        TerminalCompatibilityProfile member => TerminalProfileLabel.For(member),
        _ => null,
    };
}
