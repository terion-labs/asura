using Asura.Desktop;
using Asura.Infrastructure;

namespace Asura.Architecture.Tests;

public sealed class LinuxProfileSelectionTests : IDisposable
{
    private readonly DirectoryInfo _home = Directory.CreateTempSubdirectory("asura-linux-selection-");
    private string Marker => Path.Combine(_home.FullName, ".asura-profile", "selection");

    [Fact]
    public void A_fresh_install_never_claims_a_development_profile()
    {
        var selection = new LinuxProfileSelection(_home.FullName);
        Assert.False(selection.RequiresChoice);
        Assert.False(selection.UseLegacy);
        Assert.Empty(_home.EnumerateFileSystemInfos());
        Assert.Throws<IOException>(() => selection.Choose(legacy: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Existing_install_requires_consent_and_preserves_both_profiles(bool mixed)
    {
        var legacy = CreateProfile("asura-development");
        var standard = mixed ? CreateProfile("asura") : null;
        var selection = new LinuxProfileSelection(_home.FullName);
        var artifacts = new LocalArtifactPaths(
            Path.Combine(_home.FullName, "cache", "asura"),
            Path.Combine(_home.FullName, "state", "asura", "logs"));
        Assert.True(selection.RequiresChoice);
        Assert.False(selection.UseLegacy);
        Assert.Throws<InvalidOperationException>(() => DesktopProfileConfiguration.LinuxLegacyProfile(selection, artifacts));

        selection.Choose(legacy: true);
        var reopened = new LinuxProfileSelection(_home.FullName);
        Assert.False(reopened.RequiresChoice);
        var profile = DesktopProfileConfiguration.LinuxLegacyProfile(reopened, artifacts);
        Assert.Equal("sh.asura.development", profile.SecretServiceName);
        Assert.Equal(legacy, DesktopStorageMigration.CoordinationDirectory(profile));
        Assert.Equal(legacy, profile.Artifacts.DurableDataDirectory);
        Assert.Equal("asura-development", Path.GetFileName(profile.Artifacts.CacheDirectory));
        Assert.Equal(Path.Combine(_home.FullName, "state", "asura-development", "logs"), profile.Artifacts.ApplicationLogDirectory);
        Assert.EndsWith(Path.Combine("Asura Development", "browser-runtime"), profile.Browser.RuntimeDirectory, StringComparison.Ordinal);
        Assert.Equal("asura-development", File.ReadAllText(profile.Data.DatabasePath));
        Assert.Equal("asura-development", File.ReadAllText(Path.Combine(profile.Browser.PersistentDirectory, "archive")));
        Assert.False(DesktopVaultSelection.CanOpenLocalVault(legacy, profile.Data.DatabasePath));

        File.Delete(Marker);
        new LinuxProfileSelection(_home.FullName).Choose(legacy: false);
        Assert.False(new LinuxProfileSelection(_home.FullName).UseLegacy);
        Assert.Equal("asura-development", File.ReadAllText(profile.Data.DatabasePath));
        if (standard is not null)
        {
            Assert.Equal("asura", File.ReadAllText(Path.Combine(standard, "asura.db")));
        }
        else
        {
            Assert.False(Directory.Exists(Path.Combine(_home.FullName, "asura")));
        }
    }

    [Fact]
    public void Concurrent_launch_cannot_overwrite_the_first_selection_and_invalid_markers_fail_closed()
    {
        _ = CreateProfile("asura-development");
        var first = new LinuxProfileSelection(_home.FullName);
        var concurrent = new LinuxProfileSelection(_home.FullName);
        first.Choose(legacy: false);
        Assert.Throws<IOException>(() => concurrent.Choose(legacy: true));
        Assert.False(new LinuxProfileSelection(_home.FullName).UseLegacy);
        File.WriteAllText(Marker, "invalid");
        Assert.Throws<IOException>(() => new LinuxProfileSelection(_home.FullName));
    }

    [Fact]
    public void A_missing_old_profile_cannot_be_recreated_under_existing_vault_keys()
    {
        var legacy = CreateProfile("asura-development");
        new LinuxProfileSelection(_home.FullName).Choose(legacy: true);
        Directory.Move(legacy, legacy + ".offline");
        Assert.Throws<IOException>(() => new LinuxProfileSelection(_home.FullName));
        Assert.False(Directory.Exists(legacy));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Broken_selection_blocks_normal_startup_but_allows_explicit_recovery(bool missingProfile)
    {
        var legacy = CreateProfile("asura-development");
        LinuxProfileSelection Read() => new(_home.FullName);
        Read().Choose(legacy: true);
        Assert.True(LinuxProfileSelection.Resolve(recovery: true, Read)!.UseLegacy);
        if (missingProfile)
        {
            Directory.Move(legacy, legacy + ".offline");
        }
        else
        {
            File.WriteAllText(Marker, "damaged");
        }

        var original = File.ReadAllText(Marker);
        Assert.Throws<IOException>(() => LinuxProfileSelection.Resolve(recovery: false, Read));
        Assert.Null(LinuxProfileSelection.Resolve(recovery: true, Read));
        Assert.Equal(original, File.ReadAllText(Marker));
        Assert.Equal(!missingProfile, Directory.Exists(legacy));
        Assert.False(Directory.Exists(Path.Combine(_home.FullName, "asura")));
    }

    private string CreateProfile(string name)
    {
        var data = Path.Combine(_home.FullName, name);
        var browser = Directory.CreateDirectory(Path.Combine(data, "browser", "state"));
        File.WriteAllText(Path.Combine(data, "asura.db"), name);
        File.WriteAllText(Path.Combine(browser.FullName, "archive"), name);
        return data;
    }

    public void Dispose() => _home.Delete(recursive: true);
}
