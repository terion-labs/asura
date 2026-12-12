using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// CLDR cardinal plural rules for integers, one entry per language Asura ships.
/// A language without an entry uses <see cref="PluralCategory.Other"/> for
/// every count, which keeps a message readable but not grammatical: add the
/// language's rule when its translation is added.
/// </summary>
public static class PluralRules
{
    private static readonly Func<long, PluralCategory> OtherOnly = static _ => PluralCategory.Other;

    // https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html
    private static readonly Func<long, PluralCategory> GermanicOneOther = static count =>
        Abs(count) == 1 ? PluralCategory.One : PluralCategory.Other;

    private static readonly Func<long, PluralCategory> RomanceOneManyOther = static count =>
    {
        var n = Abs(count);
        if (n == 1)
        {
            return PluralCategory.One;
        }

        return n != 0 && n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    };

    private static readonly Func<long, PluralCategory> FrenchPortugueseOneManyOther = static count =>
    {
        var n = Abs(count);
        if (n is 0 or 1)
        {
            return PluralCategory.One;
        }

        return n % 1_000_000 == 0 ? PluralCategory.Many : PluralCategory.Other;
    };

    private static readonly Func<long, PluralCategory> EastSlavic = static count =>
    {
        var n = Abs(count);
        var mod10 = n % 10;
        var mod100 = n % 100;
        if (mod10 == 1 && mod100 != 11)
        {
            return PluralCategory.One;
        }

        if (mod10 is >= 2 and <= 4 && mod100 is not (>= 12 and <= 14))
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Many;
    };

    private static readonly Func<long, PluralCategory> Czech = static count =>
    {
        var n = Abs(count);
        if (n == 1)
        {
            return PluralCategory.One;
        }

        return n is >= 2 and <= 4 ? PluralCategory.Few : PluralCategory.Other;
    };

    private static readonly Func<long, PluralCategory> Polish = static count =>
    {
        var n = Abs(count);
        if (n == 1)
        {
            return PluralCategory.One;
        }

        var mod10 = n % 10;
        var mod100 = n % 100;
        if (mod10 is >= 2 and <= 4 && mod100 is not (>= 12 and <= 14))
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Many;
    };

    private static readonly Func<long, PluralCategory> Romanian = static count =>
    {
        var n = Abs(count);
        if (n == 1)
        {
            return PluralCategory.One;
        }

        if (n == 0 || n % 100 is >= 1 and <= 19)
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Other;
    };

    private static readonly Dictionary<string, Func<long, PluralCategory>> ByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cs"] = Czech,
        ["da"] = GermanicOneOther,
        ["de"] = GermanicOneOther,
        ["el"] = GermanicOneOther,
        ["en"] = GermanicOneOther,
        ["es"] = RomanceOneManyOther,
        ["fi"] = GermanicOneOther,
        ["fr"] = FrenchPortugueseOneManyOther,
        ["hu"] = GermanicOneOther,
        ["id"] = OtherOnly,
        ["it"] = RomanceOneManyOther,
        ["ja"] = OtherOnly,
        ["ko"] = OtherOnly,
        ["nb"] = GermanicOneOther,
        ["nl"] = GermanicOneOther,
        ["pl"] = Polish,
        ["pt"] = FrenchPortugueseOneManyOther,
        ["pt-BR"] = FrenchPortugueseOneManyOther,
        ["pt-PT"] = RomanceOneManyOther,
        ["ro"] = Romanian,
        ["ru"] = EastSlavic,
        ["sv"] = GermanicOneOther,
        ["th"] = OtherOnly,
        ["tr"] = GermanicOneOther,
        ["uk"] = EastSlavic,
        ["vi"] = OtherOnly,
        ["zh"] = OtherOnly,
        ["zh-Hans"] = OtherOnly,
        ["zh-Hant"] = OtherOnly,
    };

    /// <summary>The category <paramref name="count"/> takes in <paramref name="language"/>.</summary>
    public static PluralCategory Select(CultureInfo language, long count) => For(language)(count);

    /// <summary>
    /// The CLDR cardinal plural category for a numeric value formatted with
    /// up to three decimal places (<c>0.###</c>).
    /// </summary>
    public static PluralCategory Select(CultureInfo language, double value)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (!double.IsFinite(value))
        {
            return PluralCategory.Other;
        }

        var invariant = Math.Abs(value).ToString("0.###", CultureInfo.InvariantCulture);
        var dot = invariant.IndexOf('.', StringComparison.Ordinal);
        if (dot < 0)
        {
            return long.TryParse(invariant, NumberStyles.None, CultureInfo.InvariantCulture, out var integer)
                ? Select(language, integer)
                : PluralCategory.Other;
        }

        for (var culture = language; culture.Name.Length > 0; culture = culture.Parent)
        {
            if (string.Equals(culture.Name, "pt-PT", StringComparison.OrdinalIgnoreCase))
            {
                return PluralCategory.Other;
            }

            if (string.Equals(culture.Name, "cs", StringComparison.OrdinalIgnoreCase))
            {
                return PluralCategory.Many;
            }

            if (string.Equals(culture.Name, "ro", StringComparison.OrdinalIgnoreCase))
            {
                return PluralCategory.Few;
            }

            if (string.Equals(culture.Name, "fr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(culture.Name, "pt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(culture.Name, "pt-BR", StringComparison.OrdinalIgnoreCase))
            {
                return invariant[..dot] is "0" or "1" ? PluralCategory.One : PluralCategory.Other;
            }

            if (ByLanguage.ContainsKey(culture.Name))
            {
                return PluralCategory.Other;
            }
        }

        return PluralCategory.Other;
    }

    /// <summary>The CLDR plural keyword (<c>one</c>, <c>few</c>, <c>many</c>, <c>other</c>, …) for <paramref name="value"/> in <paramref name="language"/>.</summary>
    public static string SelectCategoryName(CultureInfo language, double value) => Select(language, value) switch
    {
        PluralCategory.Zero => "zero",
        PluralCategory.One => "one",
        PluralCategory.Two => "two",
        PluralCategory.Few => "few",
        PluralCategory.Many => "many",
        _ => "other",
    };

    /// <summary>Whether <paramref name="language"/> (or one of its parent cultures) has an explicit CLDR rule registered.</summary>
    public static bool HasRule(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        for (var culture = language; culture.Name.Length > 0; culture = culture.Parent)
        {
            if (ByLanguage.ContainsKey(culture.Name))
            {
                return true;
            }
        }

        return false;
    }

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

    private static ulong Abs(long count) =>
        count < 0 ? unchecked((ulong)(-count)) : (ulong)count;
}
