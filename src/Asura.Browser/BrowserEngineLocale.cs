using System.Globalization;

namespace Asura.Browser;

/// <summary>
/// The Chromium locale for one of Asura's languages. Chromium draws its own
/// text in it (context menus, error pages, form validation) and offers it to
/// sites as the preferred language.
/// </summary>
public static class BrowserEngineLocale
{
    /// <summary>
    /// The locale name Chromium ships for <paramref name="language"/>, or
    /// <see langword="null"/> to leave the choice to Chromium. Chromium names
    /// Chinese and English by region and has no plain Portuguese; every other
    /// language Asura ships has the same name in both.
    /// </summary>
    public static string? For(CultureInfo language)
    {
        ArgumentNullException.ThrowIfNull(language);
        for (var culture = language; culture.Name.Length > 0; culture = culture.Parent)
        {
            switch (culture.Name)
            {
                case "zh-Hans":
                    return "zh-CN";
                case "zh-Hant":
                    return "zh-TW";
                case "pt-PT" or "pt-BR" or "en-GB":
                    return culture.Name;
                case "pt":
                    return "pt-BR";
                case "en":
                    return "en-US";
            }

            if (culture.IsNeutralCulture)
            {
                return culture.Name;
            }
        }

        return null;
    }
}
