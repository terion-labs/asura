using Asura.Application;
using Asura.Application.Localization;

namespace Asura.Desktop;

/// <summary>
/// The first thing every Asura process does: decide its two cultures and
/// apply them, before any helper branch, startup window or view exists.
///
/// A helper that Asura started from its own executable finds
/// <see cref="ProcessLocale.EnvironmentVariable"/> on its start information
/// and applies exactly what its parent applied. Every other process — the
/// desktop, a restarted desktop, the recovery window, a browser subprocess,
/// the SSH helpers Git and OpenSSH start — resolves from the same inputs: the
/// preference file of the profile its command line selects, and the system.
/// </summary>
internal static class DesktopLocaleStartup
{
    public static void Apply(string[] arguments)
    {
        LocaleStartup startup;
        try
        {
            var inherited = Environment.GetEnvironmentVariable(ProcessLocale.EnvironmentVariable);
            if (inherited is not null)
            {
                // Read once: nothing this process starts inherits it.
                Environment.SetEnvironmentVariable(ProcessLocale.EnvironmentVariable, null);
            }

            startup = Resolve(
                arguments,
                inherited,
                LocaleResolution.ShippedLanguagesOfThisBuild,
#if ASURA_PRODUCTION
                productionBuild: true,
#else
                productionBuild: false,
#endif
                SystemLocaleProbe.Read,
                dataDirectory => FileLocalePreferencesStore.InDataDirectory(dataDirectory).Load());
            var (language, formats) = LocaleResolution.CreateCultures(startup.Resolved);
            ProcessLocale.Apply(language, formats);
            if (OperatingSystem.IsMacOS() && SystemFrameworkLanguage(startup) is { } chosen)
            {
                MacOsSystemLocale.PreferLanguage(chosen);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The cultures .NET chose stay; Asura still opens.
            SecretSafeDiagnosticProjection.WriteStandardError("desktop.locale.failed", exception);
            startup = LocaleSettings.ForCurrentProcess().Startup;
        }

        ProcessLocale.Record(startup);
    }

    /// <summary>
    /// The language to hand the system's own panels and menus, or null to
    /// leave them to the system: only a language the person chose in Settings
    /// is handed on. Without a choice Asura follows the system, and so do they.
    /// </summary>
    internal static string? SystemFrameworkLanguage(LocaleStartup startup)
    {
        ArgumentNullException.ThrowIfNull(startup);
        return startup.Preferences.Language is null ? null : startup.Resolved.Language;
    }

    internal static LocaleStartup Resolve(
        string[] arguments,
        string? inherited,
        IReadOnlyList<string> shippedLanguages,
        bool productionBuild,
        Func<SystemLocale> probe,
        Func<string, LocalePreferences> loadPreferences)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(loadPreferences);
        if (ProcessLocale.Decode(inherited, shippedLanguages) is { } handedDown)
        {
            return new LocaleStartup(LocalePreferences.Default, SystemLocale.Unknown, shippedLanguages, handedDown);
        }

        var preferences = loadPreferences(DesktopProfileConfiguration.DataDirectoryFor(arguments, productionBuild));
        var system = probe();
        return new LocaleStartup(
            preferences,
            system,
            shippedLanguages,
            LocaleResolution.Resolve(preferences, system, shippedLanguages));
    }
}
