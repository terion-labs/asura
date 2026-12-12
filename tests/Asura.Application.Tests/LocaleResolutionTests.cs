using System.Globalization;
using Asura.Application.Localization;

namespace Asura.Application.Tests;

public sealed class LocaleResolutionTests
{
    private static readonly IReadOnlyList<string> Development = LocaleResolution.ShippedLanguages(productionBuild: false);
    private static readonly IReadOnlyList<string> Production = LocaleResolution.ShippedLanguages(productionBuild: true);

    private static SystemLocale System(string? formats, params string[] languages) =>
        new(languages, formats, ClockPreference.System);

    [Fact]
    public void DefaultsFollowTheSystemLanguageThroughItsParentsAndTheSystemRegion()
    {
        var resolved = LocaleResolution.Resolve(LocalePreferences.Default, System("de-DE", "en-GB", "de-DE"), Production);

        Assert.Equal(new ResolvedLocale("en", "de-DE", ClockPreference.System), resolved);
    }

    [Fact]
    public void TheFirstPreferredLanguageThatShipsWins()
    {
        var resolved = LocaleResolution.Resolve(LocalePreferences.Default, System("uk-UA", "sw-KE", "uk-UA", "ru-RU", "en-US"), Production);

        Assert.Equal("uk", resolved.Language);
        Assert.Equal("uk-UA", resolved.Region);
    }

    [Fact]
    public void NoShippedPreferredLanguageFallsBackToEnglish()
    {
        var resolved = LocaleResolution.Resolve(LocalePreferences.Default, System("ja-JP", "sw-KE", "not a culture"), Production);

        Assert.Equal("en", resolved.Language);
    }

    [Theory]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-PT")]
    [InlineData("pt", "pt-PT")]
    [InlineData("pt-AO", "pt-PT")]
    [InlineData("pt-CV", "pt-PT")]
    [InlineData("pt-GQ", "pt-PT")]
    [InlineData("pt-GW", "pt-PT")]
    [InlineData("pt-LU", "pt-PT")]
    [InlineData("pt-MO", "pt-PT")]
    [InlineData("pt-MZ", "pt-PT")]
    [InlineData("pt-ST", "pt-PT")]
    [InlineData("pt-TL", "pt-PT")]
    public void PortugueseVariantsKeepBrazilianAndFallBackOthersToEuropeanPortuguese(string preferred, string expected)
    {
        var resolved = LocaleResolution.Resolve(LocalePreferences.Default, System(preferred, preferred), Production);

        Assert.Equal(expected, resolved.Language);
    }

    [Fact]
    public void PortugueseFallbackRespectsWhichVariantsShip()
    {
        Assert.Equal("pt-BR", LocaleResolution.MatchShipped("pt-AO", ["en", "pt-BR"]));
        Assert.Null(LocaleResolution.MatchShipped("pt-AO", ["en"]));
    }

    [Fact]
    public void TheLanguageOverrideCountsOnlyWhenItShips()
    {
        var pseudo = new LocalePreferences("qps-ploc", null, ClockPreference.System);

        Assert.Equal("qps-Ploc", LocaleResolution.Resolve(pseudo, System("en-US", "en-US"), Development).Language);
        Assert.Equal("en", LocaleResolution.Resolve(pseudo, System("en-US", "en-US"), Production).Language);
        Assert.Equal("de", LocaleResolution.Resolve(pseudo with { Language = "de" }, System("en-US", "en-US"), Production).Language);
        Assert.Equal("en", LocaleResolution.Resolve(pseudo with { Language = "sw" }, System("en-US", "en-US"), Development).Language);
    }

    [Fact]
    public void TheRegionOverrideMustBeASpecificCulture()
    {
        var system = System("en-US", "en-US");

        Assert.Equal("fr-FR", LocaleResolution.Resolve(new("en", "fr-fr", ClockPreference.System), system, Production).Region);
        Assert.Equal("en-US", LocaleResolution.Resolve(new("en", "fr", ClockPreference.System), system, Production).Region);
        Assert.Equal("en-US", LocaleResolution.Resolve(new("en", "xx-YY", ClockPreference.System), system, Production).Region);
        Assert.Equal("en-US", LocaleResolution.Resolve(new("en", "qps-Ploc", ClockPreference.System), system, Production).Region);
    }

    [Fact]
    public void AnUnknownSystemRegionFallsBackToTheLanguage()
    {
        Assert.Equal("en-US", LocaleResolution.Resolve(LocalePreferences.Default, System(null, "en-GB"), Production).Region);
        Assert.Equal("en-US", LocaleResolution.Resolve(LocalePreferences.Default, System("", "en-GB"), Production).Region);
        Assert.Equal("de-DE", LocaleResolution.Resolve(LocalePreferences.Default, System("de"), Production).Region);
    }

    [Fact]
    public void TheClockOverrideWinsOverTheSystemSwitch()
    {
        var system = new SystemLocale(["en-US"], "en-US", ClockPreference.TwentyFourHour);

        Assert.Equal(ClockPreference.TwentyFourHour, LocaleResolution.Resolve(LocalePreferences.Default, system, Production).Clock);
        Assert.Equal(ClockPreference.TwelveHour,
            LocaleResolution.Resolve(LocalePreferences.Default with { Clock = ClockPreference.TwelveHour }, system, Production).Clock);
    }

    [Theory]
    [InlineData("en-US", ClockPreference.TwentyFourHour, "13:05", "13:05:09")]
    [InlineData("de-DE", ClockPreference.TwelveHour, "1:05 PM", "1:05:09 PM")]
    [InlineData("fr-FR", ClockPreference.TwelveHour, "1:05 PM", "1:05:09 PM")]
    [InlineData("ja-JP", ClockPreference.TwelveHour, "午後1:05", "午後1:05:09")]
    [InlineData("ko-KR", ClockPreference.TwentyFourHour, "13:05", "13:05:09")]
    [InlineData("ar-SA", ClockPreference.TwentyFourHour, "13:05", "13:05:09")]
    [InlineData("zh-TW", ClockPreference.TwentyFourHour, "13:05", "13:05:09")]
    [InlineData("en-US", ClockPreference.System, "1:05 PM", "1:05:09 PM")]
    [InlineData("de-DE", ClockPreference.System, "13:05", "13:05:09")]
    public void TheClockOverrideRewritesTheTimePatterns(string region, ClockPreference clock, string shortTime, string longTime)
    {
        var (_, formats) = LocaleResolution.CreateCultures(new ResolvedLocale("en", region, clock));
        var time = new DateTime(2026, 1, 31, 13, 5, 9, DateTimeKind.Unspecified);

        // ar-SA writes Arabic-Indic digits only with its own digit
        // substitution; .NET formats with ASCII digits, which is what this
        // checks.
        Assert.Equal(shortTime, time.ToString("t", formats));
        Assert.Equal(longTime, time.ToString("T", formats));
        Assert.True(formats.IsReadOnly);
    }

    [Theory]
    [InlineData("h:mm tt", "H:mm")]
    [InlineData("h:mm tt", "H:mm")]
    [InlineData("h:mm:ss tt", "H:mm:ss")]
    [InlineData("tt h:mm", "H:mm")]
    [InlineData("tth:mm:ss", "H:mm:ss")]
    [InlineData("hh:mm tt", "HH:mm")]
    [InlineData("h 'h' mm tt", "H 'h' mm")]
    [InlineData("HH:mm", "HH:mm")]
    [InlineData("mm:ss", "mm:ss")]
    public void TwentyFourHourDropsTheDesignatorAndItsSpace(string pattern, string expected) =>
        Assert.Equal(expected, TimePattern.ToTwentyFourHour(pattern));

    [Theory]
    [InlineData("HH:mm", null, "h:mm tt")]
    [InlineData("H:mm:ss", null, "h:mm:ss tt")]
    [InlineData("HH 'h' mm", null, "h 'h' mm tt")]
    [InlineData("H:mm", "tt", "tth:mm")]
    [InlineData("HH:mm", "tt ", "tt h:mm")]
    [InlineData("h:mm tt", null, "h:mm tt")]
    [InlineData("'H' mm", null, "'H' mm")]
    public void TwelveHourAddsTheDesignatorWhereTheLanguagePutsIt(string pattern, string? leading, string expected) =>
        Assert.Equal(expected, TimePattern.ToTwelveHour(pattern, leading));

    [Fact]
    public void ProductionShipsNoPseudoLanguage()
    {
        Assert.Contains("en", Production, StringComparer.Ordinal);
        Assert.DoesNotContain("qps-Ploc", Production, StringComparer.Ordinal);
        Assert.Equal([.. Production, "qps-Ploc"], Development, StringComparer.Ordinal);
    }

    [Fact]
    public void AHelperReceivesTheSameCultures()
    {
        var locale = new ResolvedLocale("en", "de-DE", ClockPreference.TwelveHour);

        Assert.Equal(locale, ProcessLocale.Decode(ProcessLocale.Encode(locale), Production));
        Assert.Equal(locale with { Clock = ClockPreference.System },
            ProcessLocale.Decode(ProcessLocale.Encode(locale with { Clock = ClockPreference.System }), Production));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("en|de-DE")]
    [InlineData("en|de-DE|13")]
    [InlineData("sw|de-DE|")]
    [InlineData("en|xx-YY|")]
    [InlineData("qps-Ploc|en-US|")]
    public void AHelperIgnoresWhatItCannotApply(string? value) =>
        Assert.Null(ProcessLocale.Decode(value, Production));

    [Fact]
    public void ACurrentProcessWithoutAStartupStandsInWithItsOwnCultures()
    {
        var settings = LocaleSettings.ForCurrentProcess();

        // The test assembly pins both cultures to en-US.
        Assert.Equal(CultureInfo.CurrentCulture.Name, settings.Startup.Resolved.Region);
        settings.Save(new LocalePreferences("en", "fr-FR", ClockPreference.TwentyFourHour));
        Assert.Equal("fr-FR", settings.Load().Region);
    }
}

public sealed class LocaleNamesTests
{
    [Theory]
    [InlineData("de_DE.UTF-8@euro", "de-DE")]
    [InlineData("de_DE.UTF-8", "de-DE")]
    [InlineData("pt_BR", "pt-BR")]
    [InlineData("en", "en")]
    [InlineData("sr_RS@latin", "sr-Latn-RS")]
    [InlineData("es_419.UTF-8", "es-419")]
    [InlineData("C", null)]
    [InlineData("C.UTF-8", null)]
    [InlineData("POSIX", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("../etc", null)]
    public void PosixNamesBecomeCultureNames(string? locale, string? expected) =>
        Assert.Equal(expected, LocaleNames.FromPosix(locale));

    [Theory]
    [InlineData("en_US", "en-US")]
    [InlineData("en_US@rg=uazzzz", "en-UA")]
    [InlineData("en@rg=gbzzzz", "en-GB")]
    [InlineData("zh-Hans_CN", "zh-Hans-CN")]
    [InlineData("de_DE@calendar=gregorian", "de-DE")]
    [InlineData("en_US@rg=bad", "en-US")]
    [InlineData("", null)]
    public void AppleIdentifiersBecomeCultureNames(string? identifier, string? expected) =>
        Assert.Equal(expected, LocaleNames.FromApple(identifier));

    [Fact]
    public void LinuxReadsLanguageInOrderThenTheMessageLocale()
    {
        var system = LinuxLocaleEnvironment.Read(Variables(("LANGUAGE", "de_AT:fr"), ("LANG", "en_GB.UTF-8"), ("LC_TIME", "de_DE.UTF-8")));

        Assert.Equal(["de-AT", "fr", "en-GB"], system.PreferredLanguages);
        Assert.Equal("de-DE", system.FormatLocale);
        Assert.Equal(ClockPreference.System, system.Clock);
    }

    [Fact]
    public void LinuxLcAllOverridesEveryCategory()
    {
        var system = LinuxLocaleEnvironment.Read(Variables(("LC_ALL", "fr_FR.UTF-8"), ("LC_TIME", "de_DE.UTF-8"), ("LC_MESSAGES", "de_DE"), ("LANG", "en_US.UTF-8")));

        Assert.Equal(["fr-FR"], system.PreferredLanguages);
        Assert.Equal("fr-FR", system.FormatLocale);
    }

    [Fact]
    public void LinuxIgnoresLanguageUnderTheCLocale()
    {
        var system = LinuxLocaleEnvironment.Read(Variables(("LANGUAGE", "de"), ("LANG", "C.UTF-8")));

        Assert.Empty(system.PreferredLanguages);
        Assert.Null(system.FormatLocale);
    }

    private static Func<string, string?> Variables(params (string Name, string Value)[] values)
    {
        var map = values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);
        return name => map.GetValueOrDefault(name);
    }
}
