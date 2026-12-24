namespace Asura.Application;

/// <summary>Protects a provider session on this device. Only an approved context can open it.</summary>
public interface IBiometricSessionProtector
{
    bool CanProtectSessions { get; }
    byte[]? Seal(SecretMaterial session, string binding);
    Task<IBiometricApproval?> RequestApprovalAsync(string reason, CancellationToken token);
}

/// <summary>One fresh biometric approval, shared only within an explicit unlock operation.</summary>
public interface IBiometricApproval : IDisposable
{
    SecretMaterial? Open(byte[] envelope, string binding);
}
