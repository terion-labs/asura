using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// CLDR cardinal plural rules for integers and decimals, one entry per language
/// Asura ships. A language without an entry uses <see cref="PluralCategory.Other"/>
/// for every count, which keeps a message readable but not grammatical: add the
/// language's rule (both integer and fractional) when its translation is added.
/// </summary>
public static class PluralRules
{
    private readonly record struct LanguageRule(
        Func<long, PluralCategory> Integer,
        Func<ulong, PluralCategory> Fraction);

    private static readonly Func<long, PluralCategory> IntegerOtherOnly = static _ => PluralCategory.Other;
    private static readonly Func<ulong, PluralCategory> FractionOtherOnly = static _ => PluralCategory.Other;
    private static readonly Func<ulong, PluralCategory> FractionZeroOrOne = static integerPart =>
        integerPart is 0 or 1 ? PluralCategory.One : PluralCategory.Other;
    private static readonly Func<ulong, PluralCategory> FractionMany = static _ => PluralCategory.Many;
    private static readonly Func<ulong, PluralCategory> FractionFew = static _ => PluralCategory.Few;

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

    private static readonly LanguageRule FallbackRule = new(IntegerOtherOnly, FractionOtherOnly);
    private static readonly LanguageRule GermanicRule = new(GermanicOneOther, FractionOtherOnly);
    private static readonly LanguageRule DanishRule = new(GermanicOneOther, FractionZeroOrOne);
    private static readonly LanguageRule RomanceRule = new(RomanceOneManyOther, FractionOtherOnly);
    private static readonly LanguageRule FrenchPortugueseRule = new(FrenchPortugueseOneManyOther, FractionZeroOrOne);
    private static readonly LanguageRule EastSlavicRule = new(EastSlavic, FractionOtherOnly);
    private static readonly LanguageRule CzechRule = new(Czech, FractionMany);
    private static readonly LanguageRule PolishRule = new(Polish, FractionOtherOnly);
    private static readonly LanguageRule RomanianRule = new(Romanian, FractionFew);

    private static readonly Dictionary<string, LanguageRule> ByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cs"] = CzechRule,
        ["da"] = DanishRule,
        ["de"] = GermanicRule,
        ["el"] = GermanicRule,
        ["en"] = GermanicRule,
        ["es"] = RomanceRule,
        ["fi"] = GermanicRule,
        ["fr"] = FrenchPortugueseRule,
        ["hu"] = GermanicRule,
        ["id"] = FallbackRule,
        ["it"] = RomanceRule,
        ["ja"] = FallbackRule,
        ["ko"] = FallbackRule,
        ["nb"] = GermanicRule,
        ["nl"] = GermanicRule,
        ["pl"] = PolishRule,
        ["pt"] = FrenchPortugueseRule,
        ["pt-BR"] = FrenchPortugueseRule,
        ["pt-PT"] = RomanceRule,
        ["ro"] = RomanianRule,
        ["ru"] = EastSlavicRule,
        ["sv"] = GermanicRule,
        ["th"] = FallbackRule,
        ["tr"] = GermanicRule,
        ["uk"] = EastSlavicRule,
        ["vi"] = FallbackRule,
        ["zh"] = FallbackRule,
        ["zh-Hans"] = FallbackRule,
        ["zh-Hant"] = FallbackRule,
    };

    /// <summary>The category <paramref name="count"/> takes in <paramref name="language"/>.</summary>
    public static PluralCategory Select(CultureInfo language, long count) => RuleFor(language).Integer(count);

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

        var rule = RuleFor(language);
        var invariant = Math.Abs(value).ToString("0.###", CultureInfo.InvariantCulture);
        var dot = invariant.IndexOf('.', StringComparison.Ordinal);
        if (dot < 0)
        {
            return long.TryParse(invariant, NumberStyles.None, CultureInfo.InvariantCulture, out var integer)
                ? rule.Integer(integer)
                : PluralCategory.Other;
        }

        return ulong.TryParse(invariant.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out var intPart)
            ? rule.Fraction(intPart)
            : PluralCategory.Other;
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

    /// <summary>The integer rule of <paramref name="language"/> or the nearest parent culture that has one.</summary>
    internal static Func<long, PluralCategory> For(CultureInfo language) => RuleFor(language).Integer;

    private static LanguageRule RuleFor(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        for (var culture = language; culture.Name.Length > 0; culture = culture.Parent)
        {
            if (ByLanguage.TryGetValue(culture.Name, out var rule))
            {
                return rule;
            }
        }

        return FallbackRule;
    }

    private static ulong Abs(long count) =>
        count < 0 ? unchecked((ulong)(-count)) : (ulong)count;
}
