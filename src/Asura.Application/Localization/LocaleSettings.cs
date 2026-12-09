using System.Globalization;

namespace Asura.Application.Localization;

/// <summary>
/// What Settings › Appearance › Language &amp; Region works with: the stored
/// choices, what this process started with, and a way to restart into a new
/// choice.
/// </summary>
public sealed class LocaleSettings
{
    private readonly ILocalePreferencesStore _store;

    public LocaleSettings(ILocalePreferencesStore store, LocaleStartup startup)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Startup = startup ?? throw new ArgumentNullException(nameof(startup));
    }

    public LocaleStartup Startup { get; }

    /// <summary>
    /// Restarts Asura after its normal shutdown, or null where this process
    /// cannot start itself again. Set by the desktop host once its lifetime exists.
    /// </summary>
    public Action? Restart { get; set; }

    public LocalePreferences Load() => _store.Load();

    public void Save(LocalePreferences preferences) => _store.Save(preferences);

    /// <summary>The cultures the given choices would give, on this system.</summary>
    public ResolvedLocale Resolve(LocalePreferences preferences) =>
        LocaleResolution.Resolve(preferences, Startup.System, Startup.ShippedLanguages);

    /// <summary>
    /// Settings for a process that recorded no startup, such as a test or
    /// Design QA: the current cultures stand for the system, and the choices
    /// are kept in memory.
    /// </summary>
    public static LocaleSettings ForCurrentProcess()
    {
        if (ProcessLocale.Current is { } current)
        {
            return new LocaleSettings(new InMemoryLocalePreferencesStore(current.Preferences), current);
        }

        var system = new SystemLocale(
            [CultureInfo.CurrentUICulture.Name],
            CultureInfo.CurrentCulture.Name,
            ClockPreference.System);
        var shipped = LocaleResolution.ShippedLanguagesOfThisBuild;
        var resolved = LocaleResolution.Resolve(LocalePreferences.Default, system, shipped);
        return new LocaleSettings(
            new InMemoryLocalePreferencesStore(LocalePreferences.Default),
            new LocaleStartup(LocalePreferences.Default, system, shipped, resolved));
    }

    private sealed class InMemoryLocalePreferencesStore(LocalePreferences preferences) : ILocalePreferencesStore
    {
        private LocalePreferences _preferences = preferences;

        public LocalePreferences Load() => _preferences;

        public void Save(LocalePreferences preferences) =>
            _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
    }
}
