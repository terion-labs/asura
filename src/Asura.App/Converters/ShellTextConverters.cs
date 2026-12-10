using System.Globalization;
using Asura.App.Views.Components;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Shell text that puts a bound value into a vocabulary message.</summary>
public static class ShellTextConverters
{
    /// <summary>"Any other workspace color" on a swatch picker's free color picker.</summary>
    public static IValueConverter SwatchOtherColor { get; } =
        new FuncValueConverter<SwatchPickerPurpose, string>(purpose => purpose switch
        {
            SwatchPickerPurpose.WorkspaceColor => ShellText.SwatchPickerOtherWorkspaceColorName,
            _ => ShellText.SwatchPickerOtherColorGenericName,
        });

    /// <summary>"Sample the workspace color from the screen" on a swatch picker's eyedropper.</summary>
    public static IValueConverter SwatchSampleColor { get; } =
        new FuncValueConverter<SwatchPickerPurpose, string>(purpose => purpose switch
        {
            SwatchPickerPurpose.WorkspaceColor => ShellText.SwatchPickerSampleWorkspaceColorName,
            _ => ShellText.SwatchPickerSampleColorGenericName,
        });

    /// <summary>"Close Terminal" on a tab's close button.</summary>
    public static IValueConverter CloseTab { get; } = Format(ShellText.TabCloseName);

    /// <summary>"Open saved screen Deploy in a tab" on a launcher row.</summary>
    public static IValueConverter OpenSavedScreen { get; } = Format(ShellText.LauncherOpenSavedScreenName);

    /// <summary>"Reopen session api logs" on a launcher history row.</summary>
    public static IValueConverter ReopenSession { get; } = Format(ShellText.LauncherReopenSessionName);

    private static FuncValueConverter<object?, string> Format(Func<string, string> message) =>
        new(value => message(System.Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty));
}
