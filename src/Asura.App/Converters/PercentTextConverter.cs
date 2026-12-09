using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Writes a bound number as a percentage with <see cref="PercentText"/>.</summary>
public static class PercentTextConverter
{
    /// <summary>A whole percentage, "42%", with the sign placed as the language places it.</summary>
    public static IValueConverter WholeNumber { get; } =
        new FuncValueConverter<double, string>(value => PercentText.Format(value));
}
