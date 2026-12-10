using System.Globalization;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Views;

/// <summary>
/// Converters that write a bound count with its noun, in the right number:
/// "No slots", "1 slot", "3 slots", "1,204 slots". Each noun is its own
/// vocabulary message, so a translation can inflect it.
/// </summary>
internal static class CountLabel
{
    public static IValueConverter Panels { get; } = new CountConverter(CommonText.PanelCountOrNone);

    public static IValueConverter Slots { get; } = new CountConverter(SettingsText.SlotCountOrNone);

    public static IValueConverter Conflicts { get; } = new CountConverter(SettingsText.ConflictCountOrNone);

    public static IValueConverter Warnings { get; } = new CountConverter(SettingsText.WarningCountOrNone);

    public static IValueConverter Tabs { get; } = new CountConverter(SettingsText.TabCountOrNone);

    private sealed class CountConverter(Func<long, string> format) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            _ = targetType;
            _ = parameter;
            _ = culture;
            return value is null ? null : format(System.Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
