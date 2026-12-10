using Asura.Core.Vocabulary;

namespace Asura.Core;

/// <summary>Where a shortcut applies, as a person reads it.</summary>
public static class CommandContextText
{
    /// <summary>The names of the contexts in <paramref name="contexts"/>, as a list.</summary>
    public static string Describe(CommandContext contexts) =>
        ListText.Join(CommandContextRules.Enumerate(contexts).Select(Name));

    private static string Name(CommandContext context) => context switch
    {
        CommandContext.Global => SettingsText.ShortcutContextGlobal,
        CommandContext.Window => SettingsText.ShortcutContextWindow,
        CommandContext.Workspace => SettingsText.ShortcutContextWorkspace,
        CommandContext.Tab => SettingsText.ShortcutContextTab,
        CommandContext.Panel => SettingsText.ShortcutContextPanel,
        CommandContext.Terminal => SettingsText.ShortcutContextTerminal,
        CommandContext.Browser => SettingsText.ShortcutContextBrowser,
        CommandContext.TextEditing => SettingsText.ShortcutContextTextEditing,
        CommandContext.QuickTerminal => SettingsText.ShortcutContextQuickTerminal,
        CommandContext.Modal => SettingsText.ShortcutContextModal,
        _ => throw new ArgumentOutOfRangeException(nameof(context), context, null),
    };
}
