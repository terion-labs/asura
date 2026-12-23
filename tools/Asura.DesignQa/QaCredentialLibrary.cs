using Asura.Application;
using Asura.Core;

namespace Asura.DesignQa;

/// <summary>
/// An isolated fixture for the credential drawer. Models an available vault for
/// the setup controls, but retains only synthetic registration metadata in memory.
/// A capture must never resolve a real secret, launch a tool or contact a provider.
/// </summary>
internal sealed class QaCredentialLibrary : ISecretVault, ICredentialFieldReader
{
    private readonly Dictionary<SecretRef, (SecretMetadata Metadata, SecretMaterial Material)> _records = [];

    public static async Task PopulateAsync(WorkspaceCredentials credentials, WorkspaceId workspace)
    {
        var production = await credentials.AddStoreAsync(workspace, false, "Production", null, string.Empty, CancellationToken.None)
            ?? throw new InvalidOperationException("Could not prepare the Operations store.");
        var shared = await credentials.AddStoreAsync(workspace, true, "Shared", null, string.Empty, CancellationToken.None)
            ?? throw new InvalidOperationException("Could not prepare the shared store.");
        var team = await credentials.AddStoreAsync(workspace, true, "Engineering", CredentialFieldProvider.OnePassword,
            "demo-account", CancellationToken.None)
            ?? throw new InvalidOperationException("Could not prepare the team store.");

        await AddAsync(production, "Build console", new("https://build.example.test"), "alex@example.test",
            notes: "Release builds and deployment history.", favorite: true);
        await AddAsync(production, "Monitoring", new("https://metrics.example.test"), "on-call");
        await AddAsync(production, "Orders database", new("db.example.test:5432", "orders", "orders", "reporter"), "reporter");
        await AddAsync(production, "Status page", new("https://status.example.test"), "ops@example.test");
        await AddAsync(shared, "Support portal", new("https://support.example.test"), "support");
        await AddAsync(team, "Code review", new("https://review.example.test"), "alex");

        async Task AddAsync(CredentialStore store, string label, CredentialDestination target, string username,
            string notes = "", bool favorite = false)
        {
            var registration = new CredentialRegistration(label, target, store.Provider, store.Source,
                store.Provider is null ? string.Empty : "demo-vault/demo-entry", store.Id, username, notes, Favorite: favorite);
            using var password = store.Provider is null ? SecretMaterial.CopyFrom("synthetic"u8) : null;
            using var setup = favorite ? SecretMaterial.CopyFrom("JBSWY3DPEHPK3PXP"u8) : null;
            if (!await credentials.AddAsync(workspace, store.Owner is null, registration, password, setup, CancellationToken.None))
            {
                throw new InvalidOperationException("Could not prepare the sample login.");
            }
        }
    }

    public SecretVaultAvailability Availability { get; } = new(SecretVaultAvailabilityState.Available,
        SecretVaultPersistenceKind.OsProtectedPersistent, SecretVaultCapabilities.Create | SecretVaultCapabilities.ListMetadata
            | SecretVaultCapabilities.Resolve, "qa", "qa_credentials", "Synthetic credential library");

    public bool CanRead(CredentialFieldRequest request) => true;

    public bool IsAvailable(CredentialFieldProvider provider) => true;

    public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<SecretMetadata>> CreateAsync(CreateSecretRequest request, SecretMaterial material,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var metadata = new SecretMetadata(request.Reference, request.Label, request.Kind, request.Scope,
            SecretVaultPersistenceKind.MemoryOnly, QaData.Now, QaData.Now);
        if (request.Kind == SecretKind.Other)
        {
            _records.Add(request.Reference, (metadata, material.Clone()));
        }

        return ValueTask.FromResult(SecretVaultResult<SecretMetadata>.Succeed(metadata));
    }

    public ValueTask<SecretVaultResult<IReadOnlyList<SecretMetadata>>> ListMetadataAsync(
        ListSecretMetadataRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(SecretVaultResult<IReadOnlyList<SecretMetadata>>.Succeed(
            [.. _records.Values.Where(row => row.Metadata.Scope == request.Scope).Select(row => row.Metadata)]));

    public ValueTask<SecretVaultResult<SecretMaterial>> ResolveAsync(
        ResolveSecretRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var row = _records[request.Reference];
        if (row.Metadata.Scope != request.Scope || !SecretScopeAccessPolicy.Default.IsAllowed(
            SecretVaultOperation.Resolve, request.Scope, request.Purpose))
        {
            throw new InvalidOperationException("Unexpected credential scope in capture.");
        }

        return ValueTask.FromResult(SecretVaultResult<SecretMaterial>.Succeed(row.Material.Clone()));
    }

    public ValueTask<SecretVaultResult<SecretMetadata>> GetMetadataAsync(
        GetSecretMetadataRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<SecretMetadata>> ReplaceAsync(
        ReplaceSecretRequest request, SecretMaterial material, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<SecretMetadata>> RelabelAsync(
        RelabelSecretRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<Unit>> DeleteAsync(
        DeleteSecretRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public void Reset()
    {
        foreach (var row in _records.Values)
        {
            row.Material.Dispose();
        }

        _records.Clear();
    }

    public void Dispose() => Reset();
}
