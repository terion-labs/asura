using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// The pseudo-language for checking layouts and finding text that is not in
/// the vocabulary. With the UI culture set to <see cref="CultureName"/>, every
/// message is the English one with its literal text accented, about 40
/// percent longer, and wrapped in brackets: "[Šţåšĥ Çĥåñĝéš ~~~~]".
/// Placeholder values, select keys, and numbers are left as they are.
/// </summary>
public static class PseudoLocalization
{
    /// <summary>The Windows pseudo-locale name; ICU on macOS and Linux accepts it too.</summary>
    public const string CultureName = "qps-Ploc";

    private const string Upper = "ÅƁÇĐÉƑĜĤÎĴĶĹṀÑÖÞǪŔŠŢÛṼŴẊÝŽ";
    private const string Lower = "åƀçđéƒĝĥîĵķĺɱñöþǫŕšţûṽŵẋýž";

    public static bool IsPseudo(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return string.Equals(culture.Name, CultureName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Accents the ASCII letters of literal text.</summary>
    internal static string Accent(string text) => string.Create(text.Length, text, static (destination, source) =>
    {
        for (var index = 0; index < source.Length; index++)
        {
            var character = source[index];
            destination[index] = character switch
            {
                >= 'A' and <= 'Z' => Upper[character - 'A'],
                >= 'a' and <= 'z' => Lower[character - 'a'],
                _ => character,
            };
        }
    });

    /// <summary>
    /// The number of tildes that, with the space before them, make
    /// <paramref name="literalLength"/> characters about 40 percent longer.
    /// </summary>
    internal static int TildesFor(int literalLength) => Math.Max(1, (((literalLength * 2) + 2) / 5) - 1);
}
