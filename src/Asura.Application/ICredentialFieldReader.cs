namespace Asura.Application;

public enum CredentialFieldProvider
{
    OnePassword,
    KeePassXc,
    Bitwarden,
}

public enum CredentialFieldKind
{
    Password,
    OneTimeCode,
    Username,
}

/// <summary>
/// One explicitly selected field. For 1Password, Source is the account ID and Entry
/// is vaultID/itemID. For KeePassXC they are a local KDBX file and a group/entry
/// path. A path is only a lookup for this unlock, never a durable item identity.
/// Bitwarden stores the web vault origin and item UUID for a browser handoff only.
/// </summary>
public sealed record CredentialFieldRequest(
    CredentialFieldProvider Provider,
    CredentialFieldKind Field,
    string Source,
    string Entry)
{
    public override string ToString() => $"[{Provider} {Field}]";
}

/// <summary>
/// Reads a single field following user approval. The caller owns both the unlock
/// material (required only for KeePassXC) and the returned material. No session
/// survives the call. A failed or unsupported read returns null.
/// </summary>
public interface ICredentialFieldReader
{
    /// <summary>Checks locator syntax without consulting the provider or file system.</summary>
    bool CanRead(CredentialFieldRequest request);

    /// <summary>Checks for a local tool or browser handoff without opening a store.</summary>
    bool IsAvailable(CredentialFieldProvider provider);

    ValueTask<SecretMaterial?> ReadAsync(
        CredentialFieldRequest request,
        SecretMaterial? unlock,
        CancellationToken cancellationToken);
}
