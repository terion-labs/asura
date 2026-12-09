using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// Percentages as a person reads or hears them. The number follows the region
/// (<see cref="CultureInfo.CurrentCulture"/>) and the sign's placement comes
/// from <see cref="FormatsText"/>: "12.5%" in en-US, "12,5 %" in a French
/// translation.
/// </summary>
public static class PercentText
{
    /// <summary>"12.5%". <paramref name="value"/> is already in percent (12.5, not 0.125).</summary>
    /// <param name="value">The percentage.</param>
    /// <param name="numberFormat">A .NET numeric format for the number, such as "0" or "0.#".</param>
    public static string Format(double value, string numberFormat = "0") =>
        FormatsText.Percent(value.ToString(numberFormat, CultureInfo.CurrentCulture));

    /// <summary>"12.5 percent", for an accessibility name.</summary>
    /// <param name="value">The percentage.</param>
    /// <param name="numberFormat">A .NET numeric format for the number, such as "0" or "0.#".</param>
    public static string Spoken(double value, string numberFormat = "0") =>
        FormatsText.PercentSpoken(value.ToString(numberFormat, CultureInfo.CurrentCulture));
}
