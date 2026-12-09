using System.Globalization;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Renders enum options as the items of a pop-up menu. Option lists bind
/// straight to enum values, so without this a menu reads
/// <c>DiscardAndShowHint</c> or <c>ConfirmBeforeOpen</c> — the identifier
/// rather than the choice. Each value's label is a vocabulary entry
/// (<see cref="EnumLabels"/>), so it can be translated. Non-enum values pass
/// through untouched so lists of profiles and descriptors keep their own text.
/// </summary>
public sealed class EnumDisplayConverter : IValueConverter
{
    public static EnumDisplayConverter Instance { get; } = new();

    public object? Convert(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture) =>
        value is Enum member ? EnumLabels.For(member) ?? member.ToString() : value?.ToString();

    public object? ConvertBack(
        object? value,
        Type targetType,
        object? parameter,
        CultureInfo culture) =>
        throw new NotSupportedException(
            "Enum display text is one-way; bind SelectedItem to the enum value itself.");
}
