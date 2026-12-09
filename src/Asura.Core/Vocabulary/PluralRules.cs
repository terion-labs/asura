using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// CLDR plural rules for integers, one entry per language Asura ships. A
/// language without an entry uses <see cref="PluralCategory.Other"/> for
/// every count, which keeps a message readable but not grammatical: add the
/// language's rule when its translation is added.
/// </summary>
public static class PluralRules
{
    private static readonly Dictionary<string, Func<long, PluralCategory>> ByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        // https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html#en
        ["en"] = static count => count is 1 or -1 ? PluralCategory.One : PluralCategory.Other,
    };

    private static readonly Func<long, PluralCategory> OtherOnly = static _ => PluralCategory.Other;

    /// <summary>The category <paramref name="count"/> takes in <paramref name="language"/>.</summary>
    public static PluralCategory Select(CultureInfo language, long count) => For(language)(count);

    /// <summary>The rule of <paramref name="language"/> or the nearest parent culture that has one.</summary>
    internal static Func<long, PluralCategory> For(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        for (var culture = language; culture.Name.Length > 0; culture = culture.Parent)
        {
            if (ByLanguage.TryGetValue(culture.Name, out var rule))
            {
                return rule;
            }
        }

        return OtherOnly;
    }
}
