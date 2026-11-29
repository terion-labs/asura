using Asura.Infrastructure;
using Tmds.DBus.Protocol;

namespace Asura.Desktop;

internal static class DesktopVaultSelection
{
    internal static async Task<bool> RequiresLocalVaultAsync(DesktopProfileConfiguration profile)
    {
        var directory = profile.Data.DataDirectory;
        if (Directory.Exists(Path.Combine(directory, LocalVaultKey.DirectoryName)))
        {
            return true;
        }

        using var vault = PlatformSecretVaultFactory.Create(new SecretVaultFactoryOptions
        {
            DataDirectory = directory,
            ServiceName = profile.SecretServiceName,
        }).Vault;
        if (!vault.Availability.CanPersist || !OperatingSystem.IsLinux())
        {
            return !vault.Availability.CanPersist;
        }

        // A locked (or activatable) keyring is still the user's keyring.
        const string service = "org.freedesktop.secrets";
        try
        {
            if (string.IsNullOrEmpty(DBusAddress.Session))
            {
                return true;
            }
            var bus = DBusConnection.Session;
            var activatable = await bus.ListActivatableServicesAsync().WaitAsync(TimeSpan.FromSeconds(5));
            return !activatable.Contains(service, StringComparer.Ordinal)
                && !(await bus.ListServicesAsync().WaitAsync(TimeSpan.FromSeconds(5))).Contains(service, StringComparer.Ordinal);
        }
        catch (Exception error) when (error is DBusConnectFailedException or DBusConnectionClosedException or TimeoutException)
        {
            // A desktop session can have no usable user bus. Existing OS-backed
            // profiles still require their original keys before any write.
            return true;
        }
    }

    internal static bool CanOpenLocalVault(string directory, string databasePath)
    {
        if (File.Exists(Path.Combine(directory, LocalVaultKey.DirectoryName, "startup-protection.json")))
        {
            return true;
        }

        // Never take over keys belonging to an existing OS-backed profile.
        return (!File.Exists(databasePath) || new FileInfo(databasePath).Length == 0)
            && !File.Exists(Path.Combine(directory, "startup-protection.json"))
            && !Directory.Exists(Path.Combine(directory, "backups"))
            && (!Directory.Exists(directory) || (!Directory.EnumerateFiles(directory, "*.gsmeta").Any()
                && !Directory.EnumerateFiles(directory, "*.gsvault").Any()));
    }
}
