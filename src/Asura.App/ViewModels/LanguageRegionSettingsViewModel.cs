using System.Globalization;
using Asura.Application.Localization;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>One item of the Language or Region pop-up button; a null value follows the system.</summary>
public sealed record LocaleChoice(string? Value, string DisplayName);

/// <summary>One item of the Time format pop-up button.</summary>
public sealed record ClockChoice(ClockPreference Value, string DisplayName);

/// <summary>
/// Settings › Appearance › Language &amp; region. A choice is saved the moment
/// it changes and applies at the next start; while it differs from what this
/// process runs with, the group says so and offers Restart Now.
/// </summary>
public sealed class LanguageRegionSettingsViewModel : ObservableObject
{
    // A day after the 12th and an hour after noon, so the sample shows the
    // order of day and month and which clock is in use.
    private static readonly DateTimeOffset SampleTime = new(2026, 1, 31, 16, 5, 0, TimeSpan.Zero);
    private const double SampleNumber = 1234567.89;
    private const long SampleBytes = 1_500_000;

    private static readonly Lazy<IReadOnlyList<LocaleChoice>> Regions = new(CreateRegions);

    private readonly LocaleSettings _settings;
    private readonly LocaleChoice _systemRegion;
    private LocalePreferences _pending;
    private IReadOnlyList<LocaleChoice>? _regionChoices;

    public LanguageRegionSettingsViewModel(LocaleSettings? settings)
    {
        _settings = settings ?? LocaleSettings.ForCurrentProcess();
        _pending = _settings.Load();
        var systemDefault = _settings.Resolve(LocalePreferences.Default);
        LanguageChoices =
        [
            new(null, SettingsText.SystemDefaultWithValue(LanguageName(systemDefault.Language))),
            .. _settings.Startup.ShippedLanguages.Select(language => new LocaleChoice(language, LanguageName(language))),
        ];
        _systemRegion = new(null, SettingsText.SystemDefaultWithValue(RegionName(systemDefault.Region)));
        ClockChoices =
        [
            new(ClockPreference.System, SettingsText.SystemDefault),
            new(ClockPreference.TwelveHour, SettingsText.TwelveHour),
            new(ClockPreference.TwentyFourHour, SettingsText.TwentyFourHour),
        ];
    }

    public IReadOnlyList<LocaleChoice> LanguageChoices { get; }

    /// <summary>System Default, then every region .NET knows, by name. Built when first shown.</summary>
    public IReadOnlyList<LocaleChoice> RegionChoices => _regionChoices ??= [_systemRegion, .. Regions.Value];

    public IReadOnlyList<ClockChoice> ClockChoices { get; }

    public LocaleChoice SelectedLanguage
    {
        get => Find(LanguageChoices, _pending.Language);
        set
        {
            if (value is not null)
            {
                Update(_pending with { Language = value.Value });
            }
        }
    }

    public LocaleChoice SelectedRegion
    {
        get => _pending.Region is null ? _systemRegion : Find(RegionChoices, _pending.Region);
        set
        {
            if (value is not null)
            {
                Update(_pending with { Region = value.Value });
            }
        }
    }

    public ClockChoice SelectedClock
    {
        get => ClockChoices.FirstOrDefault(choice => choice.Value == _pending.Clock) ?? ClockChoices[0];
        set
        {
            if (value is not null)
            {
                Update(_pending with { Clock = value.Value });
            }
        }
    }

    /// <summary>A date, a time, a number and a size as the pending choice would show them.</summary>
    public string Sample
    {
        get
        {
            var (_, formats) = LocaleResolution.CreateCultures(_settings.Resolve(_pending));
            return SettingsText.FormatSample(
                DateText.Format(SampleTime, DateTextStyle.Date, formats, TimeZoneInfo.Utc),
                DateText.Format(SampleTime, DateTextStyle.Time, formats, TimeZoneInfo.Utc),
                SampleNumber.ToString("N2", formats),
                ByteSize.FormatForRegion(SampleBytes, formats));
        }
    }

    /// <summary>Whether the pending choice would give other cultures than this process runs with.</summary>
    public bool RequiresRestart => _settings.Resolve(_pending) != _settings.Startup.Resolved;

    /// <summary>Whether Restart Now is offered: the choice needs it and this process can start itself again.</summary>
    public bool CanRestartNow => RequiresRestart && _settings.Restart is not null;

    public void RestartNow()
    {
        if (CanRestartNow)
        {
            _settings.Restart?.Invoke();
        }
    }

    private void Update(LocalePreferences preferences)
    {
        if (preferences == _pending)
        {
            return;
        }

        _pending = preferences;
        _settings.Save(preferences);
        OnPropertyChanged(nameof(SelectedLanguage));
        OnPropertyChanged(nameof(SelectedRegion));
        OnPropertyChanged(nameof(SelectedClock));
        OnPropertyChanged(nameof(Sample));
        OnPropertyChanged(nameof(RequiresRestart));
        OnPropertyChanged(nameof(CanRestartNow));
    }

    private static LocaleChoice Find(IReadOnlyList<LocaleChoice> choices, string? value) =>
        choices.FirstOrDefault(choice => string.Equals(choice.Value, value, StringComparison.OrdinalIgnoreCase))
        ?? choices[0];

    /// <summary>A language in its own name, as a language list shows it.</summary>
    private static string LanguageName(string language)
    {
        if (string.Equals(language, PseudoLocalization.CultureName, StringComparison.OrdinalIgnoreCase))
        {
            return SettingsText.PseudoLanguageName;
        }

        var culture = CultureInfo.GetCultureInfo(language);
        var name = culture.NativeName;
        return name.Length == 0 ? language : char.ToUpper(name[0], culture) + name[1..];
    }

    private static string RegionName(string region) => CultureInfo.GetCultureInfo(region).DisplayName;

    private static List<LocaleChoice> CreateRegions()
    {
        // Culture-aware on purpose: these are names a person reads down a
        // list, so they sort the way the person's language sorts them.
        var order = StringComparer.Create(CultureInfo.CurrentUICulture, CompareOptions.IgnoreCase);
        return
        [
            .. CultureInfo.GetCultures(CultureTypes.SpecificCultures)
                .Where(culture => LocaleResolution.SpecificRegion(culture.Name) is not null)
                .Select(culture => new LocaleChoice(culture.Name, culture.DisplayName))
                .OrderBy(choice => choice.DisplayName, order)
                .ThenBy(choice => choice.Value, StringComparer.Ordinal),
        ];
    }
}
