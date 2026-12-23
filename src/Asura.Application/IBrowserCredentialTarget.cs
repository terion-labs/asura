namespace Asura.Application;

/// <summary>
/// A local presentation capability. The caller must prepare the active field
/// before asking a vault for a secret, then recheck the panel and workspace
/// before use. Neither this capability nor the field travels over a session.
/// </summary>
public interface IBrowserCredentialTarget
{
    Task<IBrowserCredentialField?> PrepareCredentialAsync(
        Uri storedUri,
        CredentialFieldKind kind,
        CancellationToken cancellationToken);
}

/// <summary>
/// A single-use reference to one focused control in a particular document.
/// The caller owns the material and must dispose it after the call.
/// </summary>
public interface IBrowserCredentialField : IAsyncDisposable
{
    Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken);
}
