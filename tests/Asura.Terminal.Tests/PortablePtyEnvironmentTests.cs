using Asura.Terminal;

namespace Asura.Terminal.Tests;

public sealed class PortablePtyEnvironmentTests
{
    [Fact]
    public void Process_environment_advertises_the_supported_interactive_state_protocol()
    {
        var environment = PortaPtyFactory.CreateProcessEnvironment(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["LANG"] = "C",
                ["TERM"] = "inherited-terminal",
                ["COLORTERM"] = "inherited-color-mode",
                ["TERM_PROGRAM"] = "WarpTerminal",
                ["TERM_PROGRAM_VERSION"] = "0.2026.03.04.08.11.stable_03",
                ["ASURA_INTERACTIVE_STATE_PROTOCOL"] = "unsupported-version",
            });

        Assert.Equal("C", environment["LANG"]);
        Assert.Equal("xterm-256color", environment["TERM"]);
        Assert.Equal("truecolor", environment["COLORTERM"]);
        Assert.Equal("ghostty", environment["TERM_PROGRAM"]);
        Assert.False(environment.ContainsKey("TERM_PROGRAM_VERSION"));
        Assert.Equal(
            "terminal.interactive-state.v1",
            environment["ASURA_INTERACTIVE_STATE_PROTOCOL"]);
    }

    [Fact]
    public void A_shell_without_a_locale_gets_the_system_region_with_utf8()
    {
        var environment = PortaPtyFactory.CreateProcessEnvironment(
            new Dictionary<string, string>(StringComparer.Ordinal),
            _ => null,
            "uk_UA.UTF-8");

        Assert.Equal("uk_UA.UTF-8", environment["LANG"]);
        Assert.False(environment.ContainsKey(Asura.Application.Localization.ProcessLocale.EnvironmentVariable));
    }

    [Theory]
    [InlineData("LANG", "de_DE.UTF-8")]
    [InlineData("LC_ALL", "C")]
    [InlineData("LC_CTYPE", "UTF-8")]
    public void A_locale_the_shell_already_has_is_kept(string name, string value)
    {
        var inherited = PortaPtyFactory.CreateProcessEnvironment(
            new Dictionary<string, string>(StringComparer.Ordinal),
            variable => string.Equals(variable, name, StringComparison.Ordinal) ? value : null,
            "uk_UA.UTF-8");
        var configured = PortaPtyFactory.CreateProcessEnvironment(
            new Dictionary<string, string>(StringComparer.Ordinal) { [name] = value },
            _ => null,
            "uk_UA.UTF-8");

        Assert.False(inherited.ContainsKey("LANG"));
        Assert.Equal(value, configured[name]);
        Assert.Equal(string.Equals(name, "LANG", StringComparison.Ordinal), configured.ContainsKey("LANG"));
    }

    [Theory]
    [InlineData("uk-UA", "uk_UA.UTF-8")]
    [InlineData("en-DE", "en_US.UTF-8")]
    [InlineData("de-AT", "de_DE.UTF-8")]
    [InlineData("xx-YY", null)]
    [InlineData(null, null)]
    public void The_fallback_is_an_installed_locale_for_the_system_region(string? region, string? expected)
    {
        string[] installed = ["uk_UA.UTF-8", "en_US.UTF-8", "de_DE.UTF-8", "C.UTF-8"];

        Assert.Equal(expected, TerminalLocale.Choose(region, name => installed.Contains(name, StringComparer.Ordinal)));
    }

    [Fact]
    public void The_fallback_ends_at_the_utf8_c_locale()
    {
        Assert.Equal("C.UTF-8", TerminalLocale.Choose("ja-JP", name => string.Equals(name, "C.UTF-8", StringComparison.Ordinal)));
        Assert.Null(TerminalLocale.Choose("ja-JP", _ => false));
    }
}
