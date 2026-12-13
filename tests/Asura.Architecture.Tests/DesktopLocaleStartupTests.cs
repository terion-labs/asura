using System.Text.RegularExpressions;
using Asura.Application.Localization;
using Asura.Desktop;
using Asura.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Asura.Architecture.Tests;

public sealed class DesktopLocaleStartupTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly IReadOnlyList<string> Production = LocaleResolution.ShippedLanguages(productionBuild: true);
    private static readonly IReadOnlyList<string> Development = LocaleResolution.ShippedLanguages(productionBuild: false);
    private static readonly SystemLocale German = new(["de-DE", "en-GB"], "de-DE", ClockPreference.System);

    [Fact]
    public void Cultures_are_applied_before_the_first_helper_branch()
    {
        var program = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "Asura.Desktop", "Program.cs"));
        var main = program.IndexOf("public static void Main(string[] args)", StringComparison.Ordinal);
        Assert.True(main >= 0);
        var body = program[(program.IndexOf('{', main) + 1)..];
        var firstStatement = body
            .Split('\n')
            .Select(line => line.Trim())
            .First(line => line.Length > 0 && !line.StartsWith("//", StringComparison.Ordinal));

        Assert.Equal("DesktopLocaleStartup.Apply(args);", firstStatement);
        var apply = body.IndexOf("DesktopLocaleStartup.Apply(args);", StringComparison.Ordinal);
        foreach (var branch in new[]
        {
            "ConnectionBackendCommand.Marker",
            "DatabaseOperationWorker.Marker",
            "DatabaseDiagramWorker.Marker",
            "WorkspaceSshCommand.IsInvocation",
            "WorkspaceSocksProxyCommand.IsInvocation",
            "ConnectionCredentialProcessHost.IsPrivateHelperInvocation",
            "DesktopStartupFailurePresenter.RecoveryUiSwitch",
            "BrowserEngineRuntime.ExecuteSubprocess",
            "DesktopProfileConfiguration.FromCommandLine",
        })
        {
            var index = body.IndexOf(branch, StringComparison.Ordinal);
            Assert.True(index > apply, $"{branch} must come after the cultures are applied.");
        }
    }

    [Fact]
    public void The_handed_down_variable_is_never_put_into_a_process_environment()
    {
        // Porta.Pty adds a terminal's variables over this process's own and
        // cannot remove one, so anything set here would reach every shell.
        var assignments = Directory
            .EnumerateFiles(Path.Combine(RepositoryRoot, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(path => Regex.Matches(
                    File.ReadAllText(path),
                    @"SetEnvironmentVariable\(\s*ProcessLocale\.EnvironmentVariable\s*,\s*(?<value>[^)]*)\)",
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromSeconds(1))
                .Select(match => (Path.GetFileName(path), match.Groups["value"].Value.Trim())))
            .ToArray();

        Assert.Equal([("DesktopLocaleStartup.cs", "null")], assignments);
    }

    [Fact]
    public void A_helper_applies_exactly_what_its_parent_handed_down()
    {
        var handedDown = ProcessLocale.Encode(new ResolvedLocale("en", "fr-FR", ClockPreference.TwentyFourHour));

        var startup = DesktopLocaleStartup.Resolve(
            ["--asura-connection-backend"], handedDown, Production, productionBuild: true,
            () => throw new InvalidOperationException("A helper does not ask the system."),
            _ => throw new InvalidOperationException("A helper does not read the file."));

        Assert.Equal(new ResolvedLocale("en", "fr-FR", ClockPreference.TwentyFourHour), startup.Resolved);
    }

    [Fact]
    public void Without_a_usable_hand_down_the_process_resolves_from_its_profile_and_the_system()
    {
        string? readFrom = null;
        var startup = DesktopLocaleStartup.Resolve(
            [], "garbage", Production, productionBuild: true,
            () => German,
            directory =>
            {
                readFrom = directory;
                return new LocalePreferences(null, null, ClockPreference.TwelveHour);
            });

        Assert.Equal(AsuraDataPaths.CreateDefault().DataDirectory, readFrom);
        Assert.Equal(new ResolvedLocale("de", "de-DE", ClockPreference.TwelveHour), startup.Resolved);
        Assert.Equal(German, startup.System);
    }

    [Fact]
    public void A_production_build_ignores_a_stored_pseudo_language()
    {
        var stored = new LocalePreferences("qps-Ploc", null, ClockPreference.System);

        Assert.Equal("de", DesktopLocaleStartup.Resolve([], null, Production, true, () => German, _ => stored).Resolved.Language);
        Assert.Equal("qps-Ploc", DesktopLocaleStartup.Resolve([], null, Development, false, () => German, _ => stored).Resolved.Language);
        Assert.Null(ProcessLocale.Decode("qps-Ploc|de-DE|", Production));
    }

    [Theory]
    [InlineData("")]
    [InlineData("--recovery-workspace")]
    [InlineData("--recovery-workspace=3")]
    [InlineData("--startup-recovery --recovery-workspace=2")]
    public void The_startup_file_is_the_one_settings_writes_for_the_same_profile(string commandLine)
    {
        var arguments = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var profileArguments = arguments.Where(argument => !string.Equals(argument, "--startup-recovery", StringComparison.Ordinal)).ToArray();
        var profile = DesktopProfileConfiguration.FromCommandLine(profileArguments, productionBuild: false);

        Assert.Equal(profile.Data.DataDirectory, DesktopProfileConfiguration.DataDirectoryFor(arguments, productionBuild: false));
    }

    [Fact]
    public async Task A_throwaway_profile_keeps_its_own_locale_file()
    {
        var root = Directory.CreateTempSubdirectory("asura-locale-test-");
        try
        {
            var path = OperatingSystem.IsMacOS() && root.FullName.StartsWith("/var/", StringComparison.Ordinal)
                ? "/private" + root.FullName : root.FullName;
            string[] arguments = ["--throwaway-profile", path];
            var expected = DesktopProfileConfiguration.DataDirectoryFor(arguments, productionBuild: false);
            var profile = DesktopProfileConfiguration.FromCommandLine(arguments, productionBuild: false);

            Assert.Equal(profile.Data.DataDirectory, expected);
            Assert.Equal(profile.Data.DataDirectory, DesktopProfileConfiguration.DataDirectoryFor(
                ["--resume-throwaway-profile", path], productionBuild: false));
            Assert.Equal(AsuraDataPaths.CreateDefault().DataDirectory, DesktopProfileConfiguration.DataDirectoryFor(arguments, productionBuild: true));

            await using var services = DesktopComposition.CreateServiceProvider(profile);
            var settings = services.GetRequiredService<LocaleSettings>();
            settings.Save(new LocalePreferences("en", "de-DE", ClockPreference.TwentyFourHour));
            Assert.True(File.Exists(Path.Combine(expected, FileLocalePreferencesStore.FileName)));
            Assert.Equal(
                new LocalePreferences("en", "de-DE", ClockPreference.TwentyFourHour),
                FileLocalePreferencesStore.InDataDirectory(expected).Load());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"language":"en","region":"de-DE","clock":"TwelveHour"}""", "en", "de-DE", ClockPreference.TwelveHour)]
    [InlineData("""{"schemaVersion":1,"clock":"Sundial"}""", null, null, ClockPreference.System)]
    [InlineData("""{"schemaVersion":1,"clock":7}""", null, null, ClockPreference.System)]
    [InlineData("""{"schemaVersion":2,"language":"en"}""", null, null, ClockPreference.System)]
    [InlineData("""{"schemaVersion":1,"language":"  "}""", null, null, ClockPreference.System)]
    [InlineData("not json", null, null, ClockPreference.System)]
    [InlineData("", null, null, ClockPreference.System)]
    public void Unknown_or_invalid_content_loads_as_the_defaults(string content, string? language, string? region, ClockPreference clock)
    {
        var directory = Directory.CreateTempSubdirectory("asura-locale-file-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, FileLocalePreferencesStore.FileName), content);

            Assert.Equal(new LocalePreferences(language, region, clock), FileLocalePreferencesStore.InDataDirectory(directory.FullName).Load());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_missing_file_loads_as_the_defaults()
    {
        var directory = Path.Combine(Path.GetTempPath(), "asura-locale-missing-" + Guid.NewGuid().ToString("N"));

        Assert.Equal(LocalePreferences.Default, FileLocalePreferencesStore.InDataDirectory(directory).Load());
    }

    [Fact]
    public void The_macos_probe_reads_the_ordered_languages_and_the_format_locale()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var system = MacOsSystemLocale.TryRead();

        Assert.NotNull(system);
        Assert.NotEmpty(system.PreferredLanguages);
        Assert.NotNull(LocaleResolution.SpecificRegion(system.FormatLocale));
    }

    [Fact]
    public void Only_a_language_chosen_in_settings_is_handed_to_the_system_frameworks()
    {
        var system = new SystemLocale(["en-US"], "en-US", ClockPreference.System);
        IReadOnlyList<string> shipped = ["en", "de"];
        LocaleStartup Startup(string? chosen)
        {
            var preferences = new LocalePreferences(chosen, null, ClockPreference.System);
            return new LocaleStartup(preferences, system, shipped, LocaleResolution.Resolve(preferences, system, shipped));
        }

        Assert.Equal("de", DesktopLocaleStartup.SystemFrameworkLanguage(Startup("de")));
        Assert.Null(DesktopLocaleStartup.SystemFrameworkLanguage(Startup(null)));
    }

    [Fact]
    public void The_macos_language_override_is_what_the_frameworks_read_until_it_is_withdrawn()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var before = MacOsSystemLocale.TryRead()?.PreferredLanguages;
        try
        {
            Assert.True(MacOsSystemLocale.PreferLanguage("de"));
            Assert.Equal(["de"], MacOsSystemLocale.TryRead()?.PreferredLanguages);
        }
        finally
        {
            MacOsSystemLocale.PreferLanguage(null);
        }

        Assert.Equal(before, MacOsSystemLocale.TryRead()?.PreferredLanguages);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Asura.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not find the Asura repository root.");
    }
}
