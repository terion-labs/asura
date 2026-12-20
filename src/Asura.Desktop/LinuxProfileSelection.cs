using System.Text;
using Asura.Files;
using Asura.Infrastructure;

namespace Asura.Desktop;

/// <summary>
/// Early Linux packages used the development identity. Keep the database, keys,
/// browser archives and single-instance lock together in their original home.
/// No attempt is made to identify a development profile by inspecting its data.
/// </summary>
internal sealed class LinuxProfileSelection
{
    internal const string Standard = "asura";
    internal const string Legacy = "asura-development";
    private readonly string _selectionDirectory;
    private readonly string _marker;
    internal string LegacyDirectory { get; }

    internal LinuxProfileSelection(string dataHome)
    {
        _selectionDirectory = Path.Combine(dataHome, ".asura-profile");
        _marker = Path.Combine(_selectionDirectory, "selection");
        LegacyDirectory = Path.Combine(dataHome, Legacy);
        if (File.Exists(_marker))
        {
            PrivateContentPathGuard.ValidatePrivateDirectory(_selectionDirectory);
            PrivateContentPathGuard.ValidatePrivateFile(_marker);
            if (new FileInfo(_marker).Length > 32)
            {
                throw new IOException("Invalid Linux profile selection.");
            }

            UseLegacy = File.ReadAllText(_marker) switch
            {
                Standard => false,
                Legacy => true,
                _ => throw new IOException("Invalid Linux profile selection."),
            };
            if (UseLegacy)
            {
                ValidateLegacy();
            }
        }
        else
        {
            RequiresChoice = HasLegacyData();
        }
    }

    // Resolve exactly once, before any desktop service sees a path. A concurrent
    // launch or change of preference cannot split the profile within a process.
    private static readonly Lazy<LinuxProfileSelection?> Startup = new(() =>
    {
#if ASURA_PRODUCTION
        if (OperatingSystem.IsLinux())
        {
            var data = AsuraDataPaths.CreateDefault().DataDirectory;
            return new LinuxProfileSelection(Path.GetDirectoryName(Path.GetFullPath(data))!);
        }
#endif
        return null;
    });

    // A damaged selection must never silently switch the person's normal
    // profile. An explicit recovery workspace, however, has its own directory,
    // browser state, lock and keyring namespace, even beside the standard profile.
    internal static LinuxProfileSelection? Resolve(
        bool recovery,
        Func<LinuxProfileSelection?>? read = null)
    {
        try
        {
            return read is null ? Startup.Value : read();
        }
        catch (Exception error) when (recovery && error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    internal static LinuxProfileSelection? ForArguments(string[] arguments) =>
        Resolve(arguments.Any(argument => argument.StartsWith(
            DesktopProfileConfiguration.RecoverySwitch, StringComparison.Ordinal)));

    internal bool RequiresChoice { get; }
    internal bool UseLegacy { get; }

    private bool HasLegacyData() =>
        File.Exists(Path.Combine(LegacyDirectory, "asura.db"))
        || File.Exists(Path.Combine(LegacyDirectory, "startup-protection.json"))
        || Directory.Exists(Path.Combine(LegacyDirectory, LocalVaultKey.DirectoryName))
        || Directory.Exists(Path.Combine(LegacyDirectory, "browser", "state"));

    private void ValidateLegacy()
    {
        if (!HasLegacyData() || new DirectoryInfo(LegacyDirectory).LinkTarget is not null)
        {
            throw new IOException("The old Linux profile is no longer available.");
        }
    }

    internal void Choose(bool legacy)
    {
        if (!RequiresChoice)
        {
            throw new IOException("The available Linux profiles changed.");
        }

        if (legacy)
        {
            ValidateLegacy();
        }

        PrivateContentPathGuard.EnsurePrivateDirectory(_selectionDirectory);
        var pending = Path.Combine(_selectionDirectory, Guid.NewGuid().ToString("N"));
        try
        {
            using (var stream = PrivateContentPathGuard.CreatePrivateFile(pending, FileShare.None))
            {
                stream.Write(Encoding.UTF8.GetBytes(legacy ? Legacy : Standard));
                stream.Flush(flushToDisk: true);
            }

            // A second chooser must not overwrite a decision already made.
            File.Move(pending, _marker);
        }
        finally
        {
            File.Delete(pending);
        }
    }
}
