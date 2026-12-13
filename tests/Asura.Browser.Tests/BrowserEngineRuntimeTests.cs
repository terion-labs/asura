using System.Globalization;
using Asura.Application.Localization;
using Asura.SecurityCampaign.Tests;
using Exclr8Cef;

namespace Asura.Browser.Tests;

public sealed class BrowserEngineRuntimeTests
{
    [Fact]
    public void DesktopPumpDoesNotEnterNativeCodeBeforeBrowserInitialization()
    {
        // This test host has no initialized CEF runtime. Failed browser startup
        // must leave the Avalonia dispatcher safe to keep running.
        BrowserEngineRuntime.PumpIfRunning();
        BrowserEngineRuntime.PumpIfRunning();
    }

    [Fact]
    public void RuntimeDisablesEveryUnusedOnDeviceModelStartupPath()
    {
        Assert.Equal(
            "OptimizationGuideOnDeviceModel,LogOnDeviceMetricsOnStartup",
            BrowserEngineRuntime.DisabledChromiumFeatures);
    }

    [Fact]
    public void RuntimeRoutesChromeAuthenticationThroughCefCallbacks()
    {
        Assert.Equal(
            "disable-chrome-login-prompt",
            BrowserEngineRuntime.DisableChromeLoginPromptSwitch);
    }

    [Fact]
    public void ExactPinnedRuntimeVersionIsAccepted()
    {
        BrowserEngineRuntime.ValidateVersions(
            new CefVersions(
                "0.8.0-asura.11",
                "150.0.9",
                "150.0.7871.46"));
    }

    [Theory]
    [InlineData("149.0.0", "150.0.7871.46")]
    [InlineData("150.0.9", "151.0.0.0")]
    public void RuntimeVersionMismatchFailsClosed(
        string cefVersion,
        string chromiumVersion)
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            BrowserEngineRuntime.ValidateVersions(
                new CefVersions(
                    "0.8.0-asura.11",
                    cefVersion,
                    chromiumVersion)));

        Assert.Contains("does not match", error.Message);
    }

    [Fact]
    public void UnpatchedShimVersionFailsClosed()
    {
        Assert.Throws<InvalidOperationException>(() =>
            BrowserEngineRuntime.ValidateVersions(
                new CefVersions(
                    "0.8.0",
                    "150.0.9",
                    "150.0.7871.46")));
    }

    [Fact]
    public void RuntimeOptionsNormalizePaths()
    {
        var options = new BrowserEngineRuntimeOptions(
            Path.Combine("relative", "profile"),
            Path.Combine("relative", "logs", "cef.log"),
            "1.0.0");

        Assert.True(Path.IsPathFullyQualified(options.ProfileDirectory));
        Assert.True(Path.IsPathFullyQualified(options.LogFilePath));
        Assert.Equal("1.0.0", options.ProductVersion);
    }

    [Fact]
    public void RuntimeSettingsProvideAParentForDurableRequestContexts()
    {
        var options = new BrowserEngineRuntimeOptions(
            Path.Combine("relative", "profile"),
            Path.Combine("relative", "logs", "cef.log"),
            "1.0.0");

        var settings = BrowserEngineRuntime.CreateSettings(options);

        Assert.Null(settings.UserAgent);
        Assert.Null(settings.UserAgentProduct);
        Assert.Null(settings.CachePath);
        Assert.Equal(options.ProfileDirectory, settings.RootCachePath);
        Assert.True(settings.PersistSessionCookies);
        Assert.Equal(Cef.CefLogSeverity.Disable, settings.LogSeverity);
    }

    [Theory]
    [InlineData("en", "en-US")]
    [InlineData("en-US", "en-US")]
    [InlineData("en-GB", "en-GB")]
    [InlineData("de", "de")]
    [InlineData("de-AT", "de")]
    [InlineData("nb-NO", "nb")]
    [InlineData("pt", "pt-BR")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-PT")]
    [InlineData("zh-Hans", "zh-CN")]
    [InlineData("zh-Hans-CN", "zh-CN")]
    [InlineData("zh-Hant", "zh-TW")]
    [InlineData("zh-TW", "zh-TW")]
    public void TheBrowserLocaleFollowsTheAppLanguage(string language, string expected)
    {
        Assert.Equal(expected, BrowserEngineLocale.For(CultureInfo.GetCultureInfo(language)));
    }

    [Fact]
    public void EveryShippedLanguageHasAChromiumLocale()
    {
        // The locale files of the pinned CEF runtime, without the grammatical
        // gender variants Chromium loads beside each one.
        string[] chromium =
        [
            "af", "am", "ar", "bg", "bn", "ca", "cs", "da", "de", "el", "en-GB", "en-US", "es", "es-419",
            "et", "fa", "fi", "fil", "fr", "gu", "he", "hi", "hr", "hu", "id", "it", "ja", "kn", "ko", "lt",
            "lv", "ml", "mr", "ms", "nb", "nl", "pl", "pt-BR", "pt-PT", "ro", "ru", "sk", "sl", "sr", "sv",
            "sw", "ta", "te", "th", "tr", "uk", "ur", "vi", "zh-CN", "zh-TW",
        ];

        foreach (var language in LocaleResolution.ShippedLanguages(productionBuild: true))
        {
            Assert.Contains(BrowserEngineLocale.For(CultureInfo.GetCultureInfo(language)), chromium, StringComparer.Ordinal);
        }
    }

    [Fact]
    public void TheBrowserLocaleIsLeftToChromiumWithoutALanguage()
    {
        Assert.Null(BrowserEngineLocale.For(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void RuntimeSettingsCarryTheAppLanguage()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-Hant");
            var settings = BrowserEngineRuntime.CreateSettings(new BrowserEngineRuntimeOptions(
                Path.Combine("relative", "profile"),
                Path.Combine("relative", "logs", "cef.log"),
                "1.0.0"));

            Assert.Equal("zh-TW", settings.Locale);
            Assert.Null(settings.AcceptLanguageList);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact(DisplayName = "secrecy.cef-console-adapter managed CEF callback redacts shared canaries")]
    [Trait("SecurityCampaignCase", "secrecy.cef-console-adapter")]
    public void ConsoleCallbackDropsPageControlledCanaries()
    {
        var diagnostics = new List<string>();
        var message = new ConsoleMessageEventArgs(
            Cef.CefLogSeverity.Warning,
            SecurityCampaignCanaries.Joined,
            $"https://example.test/{SecurityCampaignCanaries.Joined}",
            42);

        CefConsoleMessagePolicy.Handle(message, diagnostics.Add);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(
            "[asura:browser-console] code=browser.console.warning line=42",
            diagnostic);
        Assert.All(
            SecurityCampaignCanaries.Values,
            canary => Assert.DoesNotContain(canary, diagnostic, StringComparison.Ordinal));
    }

    [Fact]
    public void StartupPreservesRecoveredGlobalStateAndRecoveryContexts()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "asura-cef-layout-tests",
            Guid.NewGuid().ToString("N"));
        var legacy = Path.Combine(root, "Default");
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "Cookies"), "existing-cookie-db");
        Directory.CreateDirectory(Path.Combine(root, "runtime"));
        File.WriteAllText(Path.Combine(root, "runtime", "Cache"), "cache");
        Directory.CreateDirectory(Path.Combine(root, "profiles", "global", "local"));
        File.WriteAllText(
            Path.Combine(root, "profiles", "global", "local", "History"),
            "history");
        File.WriteAllText(Path.Combine(root, "Local State"), "state");
        Directory.CreateDirectory(Path.Combine(root, "contexts", "orphan"));
        File.WriteAllText(
            Path.Combine(root, "contexts", "orphan", ".asura-profile"),
            "recovery");
        try
        {
            BrowserEngineRuntime.PrepareProfileLayout(root);

            Assert.True(Directory.Exists(root));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                    File.GetUnixFileMode(root));
            }
            Assert.True(Directory.Exists(legacy));
            Assert.True(Directory.Exists(Path.Combine(root, "runtime")));
            Assert.True(Directory.Exists(Path.Combine(root, "profiles")));
            Assert.True(File.Exists(Path.Combine(root, "Local State")));
            Assert.True(File.Exists(
                Path.Combine(root, "contexts", "orphan", ".asura-profile")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void StartupNeverFollowsAChildLinkInTheRecoveredRoot()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(
            Path.GetTempPath(),
            "asura-cef-layout-tests",
            Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(
            Path.GetTempPath(),
            "asura-cef-layout-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(outside);
        var outsideFile = Path.Combine(outside, "must-survive");
        File.WriteAllText(outsideFile, "outside");
        Directory.CreateSymbolicLink(Path.Combine(root, "linked"), outside);
        try
        {
            BrowserEngineRuntime.PrepareProfileLayout(root);

            Assert.True(File.Exists(outsideFile));
            Assert.True(Directory.Exists(root));
            Assert.True(Directory.Exists(Path.Combine(root, "linked")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }

            if (Directory.Exists(outside))
            {
                Directory.Delete(outside, recursive: true);
            }
        }
    }

    [Fact]
    public void LegacyCleanupFailsClosedWhenTheRootIsAFileSystemLink()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(
            Path.GetTempPath(),
            "asura-cef-layout-tests",
            Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(
            Path.GetTempPath(),
            "asura-cef-layout-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        var outsideFile = Path.Combine(outside, "must-survive");
        File.WriteAllText(outsideFile, "outside");
        Directory.CreateSymbolicLink(root, outside);
        try
        {
            Assert.Throws<IOException>(() =>
                BrowserEngineRuntime.PrepareProfileLayout(root));

            Assert.True(File.Exists(outsideFile));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root);
            }

            if (Directory.Exists(outside))
            {
                Directory.Delete(outside, recursive: true);
            }
        }
    }
}
