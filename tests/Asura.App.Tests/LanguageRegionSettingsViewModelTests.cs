using Asura.App.ViewModels;
using Asura.Application.Localization;

namespace Asura.App.Tests;

public sealed class LanguageRegionSettingsViewModelTests
{
    // English in Germany: a region every platform's locale data has. Linux
    // has no English (Ukraine), so a test built on it would pass only on macOS.
    private static readonly SystemLocale Germany = new(["en-US", "de-DE"], "en-DE", ClockPreference.System);

    [Fact]
    public void System_default_names_what_it_resolves_to_and_comes_first()
    {
        var viewModel = new LanguageRegionSettingsViewModel(Settings(new MemoryStore(LocalePreferences.Default), productionBuild: true));

        Assert.Equal("System Default (English)", viewModel.LanguageChoices[0].DisplayName);
        Assert.Equal("English", viewModel.LanguageChoices[1].DisplayName);
        Assert.Equal(LocaleResolution.ShippedLanguages(productionBuild: true), viewModel.LanguageChoices.Skip(1).Select(choice => choice.Value), StringComparer.Ordinal);
        Assert.Equal("System Default (English (Germany))", viewModel.RegionChoices[0].DisplayName);
        Assert.Null(viewModel.RegionChoices[0].Value);
        Assert.Equal(["System Default", "12-Hour", "24-Hour"], viewModel.ClockChoices.Select(choice => choice.DisplayName), StringComparer.Ordinal);
        Assert.Same(viewModel.LanguageChoices[0], viewModel.SelectedLanguage);
        Assert.Same(viewModel.RegionChoices[0], viewModel.SelectedRegion);
        Assert.False(viewModel.RequiresRestart);
    }

    [Fact]
    public void A_development_build_offers_the_pseudo_language()
    {
        var viewModel = new LanguageRegionSettingsViewModel(Settings(new MemoryStore(LocalePreferences.Default), productionBuild: false));

        Assert.Equal(LocaleResolution.ShippedLanguages(productionBuild: false), viewModel.LanguageChoices.Skip(1).Select(choice => choice.Value), StringComparer.Ordinal);
        Assert.Equal("Pseudolocalized English", viewModel.LanguageChoices[^1].DisplayName);
    }

    [Fact]
    public void Regions_are_specific_cultures_sorted_by_name_for_people()
    {
        var viewModel = new LanguageRegionSettingsViewModel(Settings(new MemoryStore(LocalePreferences.Default), productionBuild: true));
        var regions = viewModel.RegionChoices.Skip(1).ToArray();

        Assert.True(regions.Length > 300);
        Assert.Contains(regions, choice => choice is { Value: "de-DE", DisplayName: "German (Germany)" });
        Assert.DoesNotContain(regions, choice => choice.Value is "de" or "" or "qps-Ploc");
        var names = regions.Select(choice => choice.DisplayName).ToArray();
        Assert.Equal(names.Order(StringComparer.Create(System.Globalization.CultureInfo.CurrentUICulture, ignoreCase: true)), names, StringComparer.Ordinal);
    }

    [Fact]
    public void A_choice_is_saved_at_once_and_asks_for_a_restart_only_when_it_changes_the_cultures()
    {
        var store = new MemoryStore(LocalePreferences.Default);
        var settings = Settings(store, productionBuild: true);
        var restarts = 0;
        settings.Restart = () => restarts++;
        var viewModel = new LanguageRegionSettingsViewModel(settings);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // English explicitly is what the system default already gives.
        viewModel.SelectedLanguage = viewModel.LanguageChoices[1];
        Assert.Equal("en", store.Saved?.Language);
        Assert.False(viewModel.RequiresRestart);
        Assert.False(viewModel.CanRestartNow);
        viewModel.RestartNow();
        Assert.Equal(0, restarts);

        viewModel.SelectedRegion = viewModel.RegionChoices.First(choice => string.Equals(choice.Value, "de-DE", StringComparison.Ordinal));
        viewModel.SelectedClock = viewModel.ClockChoices[1];

        Assert.Equal(new LocalePreferences("en", "de-DE", ClockPreference.TwelveHour), store.Saved);
        Assert.True(viewModel.RequiresRestart);
        Assert.True(viewModel.CanRestartNow);
        Assert.Contains(nameof(LanguageRegionSettingsViewModel.Sample), changed, StringComparer.Ordinal);
        Assert.Contains(nameof(LanguageRegionSettingsViewModel.CanRestartNow), changed, StringComparer.Ordinal);
        viewModel.RestartNow();
        Assert.Equal(1, restarts);

        viewModel.SelectedRegion = viewModel.RegionChoices[0];
        viewModel.SelectedClock = viewModel.ClockChoices[0];
        Assert.False(viewModel.RequiresRestart);
    }

    [Fact]
    public void Without_a_way_to_restart_the_note_shows_without_the_button()
    {
        var viewModel = new LanguageRegionSettingsViewModel(Settings(new MemoryStore(LocalePreferences.Default), productionBuild: true));

        viewModel.SelectedClock = viewModel.ClockChoices[1];

        Assert.True(viewModel.RequiresRestart);
        Assert.False(viewModel.CanRestartNow);
    }

    [Theory]
    [InlineData("en-US", ClockPreference.System, "1/31/2026 · 4:05 PM · 1,234,567.89 · 1.5 MB")]
    [InlineData("de-DE", ClockPreference.System, "31.01.2026 · 16:05 · 1.234.567,89 · 1,5 MB")]
    [InlineData("de-DE", ClockPreference.TwelveHour, "31.01.2026 · 4:05 PM · 1.234.567,89 · 1,5 MB")]
    public void The_sample_shows_the_pending_formats(string region, ClockPreference clock, string expected)
    {
        var viewModel = new LanguageRegionSettingsViewModel(
            Settings(new MemoryStore(new LocalePreferences(null, region, clock)), productionBuild: true));

        Assert.Equal(expected, viewModel.Sample);
        Assert.Equal(region, viewModel.SelectedRegion.Value);
    }

    [Fact]
    public void A_stored_value_that_is_not_offered_shows_as_the_system_default()
    {
        var viewModel = new LanguageRegionSettingsViewModel(
            Settings(new MemoryStore(new LocalePreferences("xx", "xx-YY", ClockPreference.System)), productionBuild: true));

        Assert.Same(viewModel.LanguageChoices[0], viewModel.SelectedLanguage);
        Assert.Same(viewModel.RegionChoices[0], viewModel.SelectedRegion);
    }

    private static LocaleSettings Settings(MemoryStore store, bool productionBuild)
    {
        var shipped = LocaleResolution.ShippedLanguages(productionBuild);
        return new LocaleSettings(
            store,
            new LocaleStartup(
                LocalePreferences.Default,
                Germany,
                shipped,
                LocaleResolution.Resolve(LocalePreferences.Default, Germany, shipped)));
    }

    private sealed class MemoryStore(LocalePreferences preferences) : ILocalePreferencesStore
    {
        public LocalePreferences? Saved { get; private set; }

        public LocalePreferences Load() => Saved ?? preferences;

        public void Save(LocalePreferences preferences) => Saved = preferences;
    }
}
