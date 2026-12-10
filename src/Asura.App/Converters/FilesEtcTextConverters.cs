using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Files, Browser, Terminal and Statistics text that puts a bound value into a vocabulary message.</summary>
public static class FilesEtcTextConverters
{
    /// <summary>"deploy can run this" for the execute checkbox of a permission row.</summary>
    public static IValueConverter AccountCanRunName { get; } =
        new FuncValueConverter<string?, string?>(name => FilesText.AccountCanRunName(name ?? string.Empty));

    /// <summary>"Browser: Ready" under the Browser panel title.</summary>
    public static IValueConverter BrowserStatusDescription { get; } =
        new FuncValueConverter<string?, string?>(status => BrowserText.PanelStatusDescription(status ?? string.Empty));

    /// <summary>"Profile: Work" for the pinned browser profile.</summary>
    public static IValueConverter BrowserPinnedProfile { get; } =
        new FuncValueConverter<string?, string?>(profile => BrowserText.PinnedProfileLabel(profile ?? string.Empty));

    /// <summary>"Terminal session: Running" under the Terminal panel title.</summary>
    public static IValueConverter TerminalStatusDescription { get; } =
        new FuncValueConverter<string?, string?>(status => TerminalText.PanelStatusDescription(status ?? string.Empty));

    /// <summary>"8 logical processors" in the Statistics panel.</summary>
    public static IValueConverter LogicalProcessorCount { get; } =
        new FuncValueConverter<string?, string?>(count => MonitorText.LogicalProcessorCount(count ?? string.Empty));
}
