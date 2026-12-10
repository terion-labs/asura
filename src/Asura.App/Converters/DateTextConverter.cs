using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Writes a bound <see cref="DateTimeOffset"/> with <see cref="DateText"/>; anything else is left empty.</summary>
public static class DateTextConverter
{
    /// <summary>The local short date and short time, as every list writes a moment.</summary>
    public static IValueConverter DateAndTime { get; } =
        new FuncValueConverter<object?, string>(value =>
            value is DateTimeOffset date ? DateText.Format(date) : "");
}
