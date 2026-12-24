namespace Asura.Application;

/// <summary>
/// The actions for which the main document has an unambiguous target.
/// No field names, form contents or account details leave the page.
/// </summary>
public sealed record BrowserCredentialActions(bool Password, bool Username, bool OneTimeCode);

/// <summary>
/// A local presentation capability. The caller must prepare a target before
/// asking a vault for a secret, then recheck the panel and workspace before
/// use. Neither this capability nor its targets travel over a session.
/// </summary>
public interface IBrowserCredentialTarget
{
    /// <summary>
    /// Passive hint only. Null means inspection is unavailable. All false means
    /// no safe unambiguous target. Preparation always reexamines the form.
    /// </summary>
    Task<BrowserCredentialActions?> InspectCredentialFormAsync(
        Uri storedUri,
        CancellationToken cancellationToken) =>
        Task.FromResult<BrowserCredentialActions?>(null);

    Task<IBrowserCredentialField?> PrepareCredentialAsync(
        Uri storedUri,
        CredentialFieldKind kind,
        CancellationToken cancellationToken);
}

/// <summary>
/// A single-use reference to a login, username or verification code step in
/// a particular document. The caller owns and disposes the supplied material.
/// </summary>
public interface IBrowserCredentialField : IAsyncDisposable
{
    /// <summary>
    /// The last fill changed nothing because the page already holds another
    /// username. The page's own value never leaves the renderer.
    /// </summary>
    bool AccountMismatch => false;

    Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken);

    /// <summary>
    /// A known username can accompany a password. A target unable to verify
    /// the pairing must not silently drop the supplied identity.
    /// </summary>
    Task<bool> FillAsync(SecretMaterial secret, string? username, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(username)
            ? FillAsync(secret, cancellationToken)
            : Task.FromResult(false);
}
