using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Asura.Application;

namespace Asura.Infrastructure;

/// <summary>
/// Stores one current-user DPAPI ciphertext per secret reference. Files contain metadata and ciphertext only.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsDpapiSecretVault : FileSecretVault
{
    private readonly byte[] _optionalEntropy;

    public WindowsDpapiSecretVault(
        string directory,
        string serviceName = ApplicationStorageIdentity.SecretServiceName,
        ISecretAccessPolicy? accessPolicy = null) : base(directory, accessPolicy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        _optionalEntropy = SHA256.HashData(Encoding.UTF8.GetBytes(serviceName));

        Availability = OperatingSystem.IsWindows()
            ? new SecretVaultAvailability(
                SecretVaultAvailabilityState.Available,
                SecretVaultPersistenceKind.OsProtectedPersistent,
                SecretVaultCapabilities.All,
                "windows-dpapi",
                "windows_dpapi_current_user",
                "Credentials are encrypted for your Windows user account.")
            : new SecretVaultAvailability(
                SecretVaultAvailabilityState.Unavailable,
                SecretVaultPersistenceKind.None,
                SecretVaultCapabilities.None,
                "windows-dpapi",
                "windows_dpapi_wrong_platform",
                "The Windows DPAPI vault is available only on Windows.");
    }

    public override SecretVaultAvailability Availability { get; }

    private protected override byte[] ProtectValue(byte[] value) =>
        ProtectedData.Protect(value, _optionalEntropy, DataProtectionScope.CurrentUser);

    private protected override byte[] UnprotectValue(byte[] value) =>
        ProtectedData.Unprotect(value, _optionalEntropy, DataProtectionScope.CurrentUser);

    private protected override void DisposeProtection() =>
        CryptographicOperations.ZeroMemory(_optionalEntropy);
}
