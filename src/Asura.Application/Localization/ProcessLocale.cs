using System.Globalization;

namespace Asura.Application.Localization;

/// <summary>
/// How this process started: the cultures it applied and what they came
/// from. Recorded once, before anything reads text or formats.
/// </summary>
/// <param name="Preferences">The person's choices as read at startup; the defaults in a helper.</param>
/// <param name="System">What the operating system reported; unknown in a helper.</param>
/// <param name="ShippedLanguages">The languages this build can show.</param>
/// <param name="Resolved">The cultures applied.</param>
public sealed record LocaleStartup(
    LocalePreferences Preferences,
    SystemLocale System,
    IReadOnlyList<string> ShippedLanguages,
    ResolvedLocale Resolved);

/// <summary>
/// The process's cultures, and how Asura's own helper processes receive them.
///
/// A helper started from Asura's executable (a connection backend, a database
/// worker, the credential session helper) gets
/// <see cref="EnvironmentVariable"/> on its own start information, applies
/// it, and removes it from its environment so nothing it starts inherits it.
/// The variable is never in the desktop process's own environment, so
/// terminals and the tools Asura runs never see it.
/// </summary>
public static class ProcessLocale
{
    public const string EnvironmentVariable = "ASURA_LOCALE";

    private static LocaleStartup? _current;

    /// <summary>What this process started with, or null before startup recorded it.</summary>
    public static LocaleStartup? Current => Volatile.Read(ref _current);

    /// <summary>Records the startup once; later calls are ignored, as the cultures never change.</summary>
    public static void Record(LocaleStartup startup)
    {
        ArgumentNullException.ThrowIfNull(startup);
        Interlocked.CompareExchange(ref _current, startup, null);
    }

    /// <summary>The value a helper receives, or null before startup recorded the cultures.</summary>
    public static string? EnvironmentValue => Current is { } current ? Encode(current.Resolved) : null;

    /// <summary>Hands this process's cultures to a helper about to start from Asura's executable.</summary>
    public static void AddTo(IDictionary<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (EnvironmentValue is { } value)
        {
            environment[EnvironmentVariable] = value;
        }
    }

    public static string Encode(ResolvedLocale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        var clock = locale.Clock switch
        {
            ClockPreference.TwelveHour => "12",
            ClockPreference.TwentyFourHour => "24",
            _ => string.Empty,
        };
        return string.Join('|', locale.Language, locale.Region, clock);
    }

    /// <summary>
    /// The cultures a parent handed down, or null when the value is absent or
    /// names a language this build does not ship or a region .NET does not know.
    /// </summary>
    public static ResolvedLocale? Decode(string? value, IReadOnlyList<string> shippedLanguages)
    {
        ArgumentNullException.ThrowIfNull(shippedLanguages);
        if (string.IsNullOrEmpty(value) || value.Length > 256)
        {
            return null;
        }

        var parts = value.Split('|');
        if (parts.Length != 3)
        {
            return null;
        }

        var language = shippedLanguages.FirstOrDefault(shipped => string.Equals(shipped, parts[0], StringComparison.OrdinalIgnoreCase));
        var region = LocaleResolution.SpecificRegion(parts[1]);
        ClockPreference? clock = parts[2] switch
        {
            "" => ClockPreference.System,
            "12" => ClockPreference.TwelveHour,
            "24" => ClockPreference.TwentyFourHour,
            _ => null,
        };
        return language is null || region is null || clock is null
            ? null
            : new ResolvedLocale(language, region, clock.Value);
    }

    /// <summary>
    /// The first thing a helper with an entry point of its own does (the
    /// connection backend that runs inside an isolated workspace): applies
    /// the cultures its parent handed down and records them, so the helpers
    /// it starts receive them in turn, and removes the variable so nothing
    /// else it starts inherits it. Without a usable value .NET's cultures stay.
    /// </summary>
    public static void ApplyHandedDown()
    {
        var inherited = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (inherited is null)
        {
            return;
        }

        Environment.SetEnvironmentVariable(EnvironmentVariable, null);
        var shipped = LocaleResolution.ShippedLanguagesOfThisBuild;
        if (Decode(inherited, shipped) is not { } handedDown)
        {
            return;
        }

        var (language, formats) = LocaleResolution.CreateCultures(handedDown);
        Apply(language, formats);
        Record(new LocaleStartup(LocalePreferences.Default, SystemLocale.Unknown, shipped, handedDown));
    }

    /// <summary>Sets the process's default cultures and the calling thread's.</summary>
    public static void Apply(CultureInfo language, CultureInfo formats)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(formats);
        CultureInfo.DefaultThreadCurrentUICulture = language;
        CultureInfo.DefaultThreadCurrentCulture = formats;
        CultureInfo.CurrentUICulture = language;
        CultureInfo.CurrentCulture = formats;
    }
}
