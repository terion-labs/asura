namespace Asura.Application;

public enum CredentialFieldProvider
{
    OnePassword,
    KeePassXc,
    Bitwarden,
    KeePassBrowser,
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
/// A connected Bitwarden login uses a hosted server and account UUID with a separate
/// item UUID. Earlier links contain only the origin and remain manual.
/// </summary>
public sealed record CredentialFieldRequest(
    CredentialFieldProvider Provider,
    CredentialFieldKind Field,
    string Source,
    string Entry)
{
    public string? Origin { get; init; }

    public override string ToString() => $"[{Provider} {Field}]";
}

/// <summary>
/// Reads a single field following user approval. The caller owns both the unlock
/// material (a KeePassXC passphrase or a temporary Bitwarden CLI session) and
/// the returned material. The reader does not retain either. A failed or unsupported read returns null.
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
