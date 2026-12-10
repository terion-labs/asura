using System.Globalization;
using System.Runtime.CompilerServices;

namespace Asura.Testing;

/// <summary>
/// Pins every test assembly to US English before any test runs, so a test
/// that reads formatted numbers, dates, or vocabulary text passes on any
/// machine whatever its language and region. Directory.Build.props links
/// this file into every project whose name ends in "Tests". A test that needs
/// another culture sets <see cref="CultureInfo.CurrentCulture"/> or
/// <see cref="CultureInfo.CurrentUICulture"/> itself and restores it.
/// </summary>
file static class TestCulture
{
    [ModuleInitializer]
    internal static void PinToUnitedStatesEnglish()
    {
        var english = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = english;
        CultureInfo.DefaultThreadCurrentUICulture = english;
        CultureInfo.CurrentCulture = english;
        CultureInfo.CurrentUICulture = english;
    }
}
