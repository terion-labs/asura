using System.Globalization;
using Asura.Application.Localization;

namespace Asura.Terminal;

/// <summary>
/// The <c>LANG</c> a shell gets when nothing set a locale for it. An app
/// opened from the Finder has no <c>LANG</c>, <c>LC_ALL</c> or
/// <c>LC_CTYPE</c>, so its shells would run in the C locale and treat text
/// as ASCII. Like Terminal.app, Asura then sets <c>LANG</c> from the
/// system's region with UTF-8 — the system's, never Asura's own Language or
/// Region override — and only to a locale the system has installed.
/// </summary>
internal static class TerminalLocale
{
    private const string MacOsLocaleDirectory = "/usr/share/locale";

    private static readonly Lazy<string?> SystemLang = new(() =>
        OperatingSystem.IsMacOS()
            ? Choose(
                ProcessLocale.Current?.System.FormatLocale,
                name => Directory.Exists(Path.Combine(MacOsLocaleDirectory, name)))
            : null);

    /// <summary>What to set <c>LANG</c> to when it is missing, or null to leave it unset.</summary>
    public static string? Fallback => SystemLang.Value;

    internal static bool HasLocale(IReadOnlyDictionary<string, string> configured, Func<string, string?> inherited)
    {
        foreach (var name in (ReadOnlySpan<string>)["LC_ALL", "LC_CTYPE", "LANG"])
        {
            if ((configured.TryGetValue(name, out var value) ? value : inherited(name)) is { Length: > 0 })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The region's own locale (<c>uk_UA.UTF-8</c>); where the system has no
    /// such locale, as for English in Ukraine, the language's usual one
    /// (<c>en_US.UTF-8</c>); then <c>C.UTF-8</c>.
    /// </summary>
    internal static string? Choose(string? systemFormatLocale, Func<string, bool> isInstalled)
    {
        ArgumentNullException.ThrowIfNull(isInstalled);
        if (LocaleResolution.SpecificRegion(systemFormatLocale) is not { } region)
        {
            return null;
        }

        var culture = CultureInfo.GetCultureInfo(region);
        string?[] candidates =
        [
            PosixName(culture),
            PosixName(LanguageDefault(culture)),
            "C.UTF-8",
        ];
        return candidates.FirstOrDefault(candidate => candidate is not null && isInstalled(candidate));
    }

    private static CultureInfo? LanguageDefault(CultureInfo culture)
    {
        try
        {
            return CultureInfo.CreateSpecificCulture(culture.TwoLetterISOLanguageName);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private static string? PosixName(CultureInfo? culture)
    {
        if (culture is null || culture.IsNeutralCulture || culture.Name.Length == 0)
        {
            return null;
        }

        try
        {
            var region = new RegionInfo(culture.Name).TwoLetterISORegionName;
            var language = culture.TwoLetterISOLanguageName;
            return region.Length == 2 && language.Length is 2 or 3
                ? $"{language}_{region}.UTF-8"
                : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
