using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.Application.Localization;

/// <summary>
/// Decides, once per process, which language Asura's text is in and which
/// region its dates, times and numbers follow, from the person's choices in
/// Settings and what the operating system reports. Pure: the platform probes
/// only gather the inputs.
/// </summary>
public static class LocaleResolution
{
    /// <summary>The source language and the fallback for every message.</summary>
    public const string English = "en";

    private const string FallbackRegion = "en-US";

    private static readonly string[] ProductionLanguages =
    [
        English,
        "cs",
        "da",
        "de",
        "el",
        "es",
        "fi",
        "fr",
        "hu",
        "id",
        "it",
        "ja",
        "ko",
        "nb",
        "nl",
        "pl",
        "pt-BR",
        "pt-PT",
        "ro",
        "ru",
        "sv",
        "th",
        "tr",
        "uk",
        "vi",
        "zh-Hans",
        "zh-Hant",
    ];

    private static readonly Dictionary<string, string[]> FallbackShipped = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt"] = ["pt-PT", "pt-BR"],
    };

    private static readonly string[] DevelopmentLanguages =
    [
        .. ProductionLanguages,
        PseudoLocalization.CultureName,
    ];

    /// <summary>
    /// The languages this build ships: English and all translated packs, plus
    /// the pseudo-language in development builds (which a production build must
    /// never apply).
    /// </summary>
    public static IReadOnlyList<string> ShippedLanguages(bool productionBuild) =>
        productionBuild ? ProductionLanguages : DevelopmentLanguages;

    /// <summary>The languages of the build this code is part of.</summary>
    public static IReadOnlyList<string> ShippedLanguagesOfThisBuild { get; } =
#if ASURA_PRODUCTION
        ShippedLanguages(productionBuild: true);
#else
        ShippedLanguages(productionBuild: false);
#endif

    public static ResolvedLocale Resolve(
        LocalePreferences preferences,
        SystemLocale system,
        IReadOnlyList<string> shippedLanguages)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(shippedLanguages);

        var language = ShippedName(preferences.Language, shippedLanguages)
            ?? system.PreferredLanguages
                .Select(candidate => MatchShipped(candidate, shippedLanguages))
                .FirstOrDefault(match => match is not null)
            ?? English;
        var region = SpecificRegion(preferences.Region)
            ?? SystemRegion(system.FormatLocale)
            ?? DefaultRegionFor(language);
        var clock = preferences.Clock != ClockPreference.System ? preferences.Clock : system.Clock;
        return new ResolvedLocale(language, region, clock);
    }

    /// <summary>
    /// The shipped language a preferred language falls back to through its
    /// parents (<c>en-GB</c>, then <c>en</c>) or regional fallback (<c>pt-AO</c>
    /// to <c>pt-PT</c>), or null.
    /// </summary>
    public static string? MatchShipped(string? candidate, IReadOnlyList<string> shippedLanguages)
    {
        ArgumentNullException.ThrowIfNull(shippedLanguages);
        if (TryGetCulture(candidate, predefinedOnly: false) is not { } culture)
        {
            return ShippedName(candidate, shippedLanguages);
        }

        for (var depth = 0; depth < 8 && !string.IsNullOrEmpty(culture.Name); depth++)
        {
            if (ShippedName(culture.Name, shippedLanguages) is { } shipped)
            {
                return shipped;
            }

            if (FallbackShipped.TryGetValue(culture.Name, out var fallbacks))
            {
                foreach (var fallback in fallbacks)
                {
                    if (ShippedName(fallback, shippedLanguages) is { } fallbackShipped)
                    {
                        return fallbackShipped;
                    }
                }
            }

            culture = culture.Parent;
        }

        return null;
    }

    /// <summary>
    /// The canonical name of a specific culture .NET knows, or null: the
    /// regions Settings offers and the only ones an override may name.
    /// </summary>
    public static string? SpecificRegion(string? name)
    {
        var culture = TryGetCulture(name, predefinedOnly: true);
        return culture is { IsNeutralCulture: false, Name.Length: > 0 } && !PseudoLocalization.IsPseudo(culture)
            ? culture.Name
            : null;
    }

    /// <summary>
    /// The two cultures to apply: the language, and the region's formats with
    /// the clock override written into its time patterns. On Windows a region
    /// that is the person's own keeps their customized formats.
    /// </summary>
    public static (CultureInfo Language, CultureInfo Formats) CreateCultures(ResolvedLocale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        var language = CultureInfo.GetCultureInfo(locale.Language);
        // useUserOverride: Windows applies the person's own format choices
        // only when the name is their own region, which is what is wanted.
        var formats = new CultureInfo(locale.Region, useUserOverride: true);
        ApplyClock(formats, locale.Clock);
        return (language, CultureInfo.ReadOnly(formats));
    }

    /// <summary>Rewrites a writable culture's short and long time patterns for a clock override.</summary>
    public static void ApplyClock(CultureInfo culture, ClockPreference clock)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (clock == ClockPreference.System)
        {
            return;
        }

        var format = culture.DateTimeFormat;
        if (clock == ClockPreference.TwentyFourHour)
        {
            format.ShortTimePattern = TimePattern.ToTwentyFourHour(format.ShortTimePattern);
            format.LongTimePattern = TimePattern.ToTwentyFourHour(format.LongTimePattern);
            return;
        }

        var leading = TimePattern.LeadingDesignator(culture);
        format.ShortTimePattern = TimePattern.ToTwelveHour(format.ShortTimePattern, leading);
        format.LongTimePattern = TimePattern.ToTwelveHour(format.LongTimePattern, leading);
        if (format.AMDesignator.Length == 0 || format.PMDesignator.Length == 0)
        {
            // A 24-hour region may name no half of the day; a 12-hour clock
            // without one would be ambiguous.
            format.AMDesignator = CultureInfo.InvariantCulture.DateTimeFormat.AMDesignator;
            format.PMDesignator = CultureInfo.InvariantCulture.DateTimeFormat.PMDesignator;
        }
    }

    private static string? SystemRegion(string? name)
    {
        var culture = TryGetCulture(name, predefinedOnly: true);
        if (culture is null || culture.Name.Length == 0 || PseudoLocalization.IsPseudo(culture))
        {
            return null;
        }

        return culture.IsNeutralCulture ? SpecificRegion(CreateSpecific(culture.Name)) : culture.Name;
    }

    private static string DefaultRegionFor(string language) =>
        SpecificRegion(CreateSpecific(language)) ?? FallbackRegion;

    private static string? CreateSpecific(string name)
    {
        try
        {
            return CultureInfo.CreateSpecificCulture(name).Name;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private static string? ShippedName(string? name, IReadOnlyList<string> shippedLanguages) =>
        string.IsNullOrWhiteSpace(name)
            ? null
            : shippedLanguages.FirstOrDefault(shipped => string.Equals(shipped, name, StringComparison.OrdinalIgnoreCase));

    private static CultureInfo? TryGetCulture(string? name, bool predefinedOnly)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 85)
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(name, predefinedOnly);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
