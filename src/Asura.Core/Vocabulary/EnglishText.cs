using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// A message in English whatever language Asura runs in. Search uses it so
/// the English words people type out of habit ("ssh", "prod", "dark") still
/// find a page or an icon when the app is in another language.
/// </summary>
public static class EnglishText
{
    /// <summary>
    /// Runs <paramref name="message"/> in English: a generated vocabulary
    /// member such as <c>() =&gt; SettingsText.NavAppearanceLabel</c>, or
    /// anything built from such members. English is the neutral resource, so
    /// the invariant culture reads it.
    /// </summary>
    public static T Of<T>(Func<T> message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var current = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            return message();
        }
        finally
        {
            CultureInfo.CurrentUICulture = current;
        }
    }
}
