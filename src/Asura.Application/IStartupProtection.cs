namespace Asura.Application;

/// <summary>
/// Gates the application window at startup, on demand, and after the idle timeout.
/// OS-backed profiles can opt into PIN protection. A local vault requires a
/// passphrase to release its encryption key at startup. Once the profile is
/// open, a supported biometric authenticator can unlock the window again.
/// </summary>
public interface IStartupProtection
{
    const int MinimumLocalVaultPassphraseLength = 8;

    bool IsEnabled { get; }

    bool RequiresPassphrase => false;

    bool NeedsEnrollment => false;

    string? UnlockError => null;

    /// <summary>Whether the window is locked right now.</summary>
    bool IsLocked { get; }

    /// <summary>Idle time after which the window locks; null means never.</summary>
    TimeSpan? LockTimeout { get; }

    /// <summary>Seconds a further unlock attempt must wait, zero when none.</summary>
    int RetryDelaySeconds { get; }

    event EventHandler? Changed;

    /// <summary>
    /// Turns protection on with this PIN. Null on success, else a sentence
    /// saying what refused.
    /// </summary>
    ValueTask<string?> EnableAsync(string pin, CancellationToken cancellationToken);

    /// <summary>Turns protection off; the current PIN authorizes it.</summary>
    ValueTask<string?> DisableAsync(string pin, CancellationToken cancellationToken);

    /// <summary>True and unlocked on the right PIN; false counts a miss.</summary>
    ValueTask<bool> TryUnlockAsync(string pin, CancellationToken cancellationToken);

    /// <summary>Locks now; a lock while disabled does nothing.</summary>
    void Lock();

    /// <summary>
    /// Unlocks without the PIN, for a caller that just verified the person by
    /// other means — the OS biometric prompt. In-process only by nature: the
    /// boundary this class defends is the keyboard, not the process.
    /// </summary>
    void UnlockAuthenticated();

    ValueTask SetLockTimeoutAsync(TimeSpan? timeout, CancellationToken cancellationToken);

    /// <summary>
    /// Seals the app-encryption keys under the PIN typed just now — the step
    /// after turning encryption on while protection already stands, so the
    /// keystore copies can be forgotten. Verifies the PIN itself; a no-op
    /// when protection is off or there is nothing to seal. Null on success.
    /// </summary>
    ValueTask<string?> SealEncryptionKeysAsync(string pin, CancellationToken cancellationToken);
}
