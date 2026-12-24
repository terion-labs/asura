namespace Asura.Application;

/// <summary>Account and entry summaries returned only to the interactive credential picker.</summary>
public sealed record CredentialAccount(string Id, string Name)
{
    public override string ToString() => Name;
}

public sealed record CredentialCandidate(string Entry, string Label, string Username = "", string Origin = "")
{
    public bool HasPassword { get; init; } = true;
    public bool HasCode { get; init; }
    public WorkspaceCredential? SiteMatch { get; internal init; }
    public override string ToString() => Label;
}

public enum CredentialDiscoveryStatus
{
    Success,
    MissingTool,
    SignInRequired,
    CodeRequired,
    UnlockFailed,
    AccountChanged,
    Unavailable,
}

public sealed record CredentialDiscovery(CredentialDiscoveryStatus Status,
    IReadOnlyList<CredentialCandidate> Entries, string Source = "", SecretMaterial? Session = null) : IDisposable
{
    public void Dispose() => Session?.Dispose();
    public override string ToString() => Status.ToString();
}

public sealed record CredentialSearch(CredentialFieldProvider Provider, string Source, string Query,
    string Email = "", string Entry = "", bool ByUrl = false)
{
    // A blank query ordinarily only unlocks. Listing a whole vault requires a
    // separate, explicit request tied to a store in the current workspace.
    public bool Browse { get; init; }
    public bool Refresh { get; init; }
    public Func<CancellationToken, Task<SecretMaterial?>>? RequestCode { get; init; }
    public override string ToString() => Provider.ToString();
}

public interface ICredentialDirectory
{
    Task<bool> SignOutAsync(string source, CancellationToken token) => Task.FromResult(false);

    bool IsInstalled(CredentialFieldProvider provider);

    Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token);

    Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock,
        SecretMaterial? code, SecretMaterial? session, CancellationToken token);
}
