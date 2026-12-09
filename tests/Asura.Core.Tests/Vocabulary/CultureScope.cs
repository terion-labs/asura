using System.Globalization;

namespace Asura.Core.Tests.Vocabulary;

/// <summary>Sets the region and UI language for one test and restores both.</summary>
internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public CultureScope(string region, string language)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(region);
        CultureInfo.CurrentUICulture = string.Equals(language, Asura.Core.Vocabulary.PseudoLocalization.CultureName, StringComparison.Ordinal)
            ? new CultureInfo(language)
            : CultureInfo.GetCultureInfo(language);
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}
