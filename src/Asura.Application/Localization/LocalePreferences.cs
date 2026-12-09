namespace Asura.Application.Localization;

/// <summary>Which clock times are shown in.</summary>
public enum ClockPreference
{
    /// <summary>The region's own clock, or the operating system's 12- or 24-hour switch where it has one.</summary>
    System,

    TwelveHour,

    TwentyFourHour,
}

/// <summary>
/// Settings › Appearance › Language &amp; Region. Each value that is absent
/// follows the operating system. Read once at process start; a change applies
/// after a restart.
/// </summary>
/// <param name="Language">A culture name such as <c>en</c>, or null for the system's.</param>
/// <param name="Region">A specific culture name for formats, such as <c>de-DE</c>, or null for the system's.</param>
/// <param name="Clock">The 12- or 24-hour override.</param>
public sealed record LocalePreferences(string? Language, string? Region, ClockPreference Clock)
{
    public static LocalePreferences Default { get; } = new(null, null, ClockPreference.System);
}

/// <summary>Persists <see cref="LocalePreferences"/> where it can be read before the profile opens.</summary>
public interface ILocalePreferencesStore
{
    LocalePreferences Load();

    void Save(LocalePreferences preferences);
}

/// <summary>
/// What the operating system says about the person's language and formats.
/// </summary>
/// <param name="PreferredLanguages">Culture names, most preferred first.</param>
/// <param name="FormatLocale">The culture name of the system's format locale, or null when it cannot be told.</param>
/// <param name="Clock">A 12- or 24-hour switch the system keeps apart from the region, or <see cref="ClockPreference.System"/>.</param>
public sealed record SystemLocale(
    IReadOnlyList<string> PreferredLanguages,
    string? FormatLocale,
    ClockPreference Clock)
{
    public static SystemLocale Unknown { get; } = new([], null, ClockPreference.System);
}

/// <summary>
/// The cultures a process runs in: the language of its text, the specific
/// culture of its formats, and the clock forced onto those formats
/// (<see cref="ClockPreference.System"/> keeps the culture's own).
/// </summary>
public sealed record ResolvedLocale(string Language, string Region, ClockPreference Clock);
