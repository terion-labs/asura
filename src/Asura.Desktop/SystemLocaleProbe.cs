using System.Globalization;
using Asura.Application.Localization;

namespace Asura.Desktop;

/// <summary>
/// What the operating system reports about language and formats, gathered at
/// the start of the process. Kept thin: the decisions are in
/// <see cref="LocaleResolution"/> and the parsing in <see cref="LocaleNames"/>.
/// </summary>
internal static class SystemLocaleProbe
{
    public static SystemLocale Read()
    {
        if (OperatingSystem.IsMacOS())
        {
            return MacOsSystemLocale.TryRead() ?? FromDotNet();
        }

        if (OperatingSystem.IsLinux())
        {
            return LinuxLocaleEnvironment.Read(Environment.GetEnvironmentVariable);
        }

        // Windows: .NET maps the display language to the UI culture and the
        // regional format, with the person's own changes to it, to the
        // culture. No API for the ordered language list is wrapped here.
        return FromDotNet();
    }

    private static SystemLocale FromDotNet() => new(
        [CultureInfo.CurrentUICulture.Name],
        CultureInfo.CurrentCulture.Name,
        ClockPreference.System);
}
