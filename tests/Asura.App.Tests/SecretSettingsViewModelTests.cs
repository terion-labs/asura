using System.Reflection;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.Tests;

public sealed class SecretSettingsViewModelTests
{
    [Fact]
    public async Task Draft_ai_provider_can_store_a_key_before_catalog_save_and_refreshes_projection()
    {
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty);
        using var viewModel = fixture.CreateViewModel();
        var profileId = AiProviderProfileId.New();
        var request = new CreateSecretRequest(SecretRef.New(), "Draft API key", SecretKind.ApiKey,
            new SecretScope(SecretScopeKind.AiProvider, profileId.Value),
            new SecretUsePurpose(SecretUseKind.UserManagement, profileId.Value));
        using var material = SecretMaterial.CopyFrom("synthetic-key"u8);

        var result = await viewModel.CreateAiProviderDraftAsync(request, material, CancellationToken.None);

        Assert.IsType<SecretVaultResult<SecretMetadata>.Success>(result);
        Assert.Equal(request, fixture.Vault.CreateRequest);
        Assert.Equal(request.Reference, Assert.Single(viewModel.Secrets).Reference);
    }

    /// <summary>
    /// Settings › Credentials writes its dates the way Files, Git and the
    /// agent do: local time in the reader's culture, not the invariant
    /// culture's month-first numbers.
    /// </summary>
    [Fact]
    public async Task Credential_dates_read_in_the_readers_culture()
    {
        using var culture = new CultureScope("de-DE", "en-US");
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty);
        using var viewModel = fixture.CreateViewModel();
        var profileId = AiProviderProfileId.New();
        var request = new CreateSecretRequest(SecretRef.New(), "Draft API key", SecretKind.ApiKey,
            new SecretScope(SecretScopeKind.AiProvider, profileId.Value),
            new SecretUsePurpose(SecretUseKind.UserManagement, profileId.Value));
        using var material = SecretMaterial.CopyFrom("synthetic-key"u8);

        await viewModel.CreateAiProviderDraftAsync(request, material, CancellationToken.None);

        var secret = Assert.Single(viewModel.Secrets);
        var german = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal(DateTimeOffset.UnixEpoch.ToLocalTime().ToString("g", german), secret.Updated);
        Assert.Equal(DateText.Format(DateTimeOffset.UnixEpoch), secret.Updated);
        Assert.Equal("Never", secret.LastUsed);
    }

    [Fact]
    public async Task Draft_ai_provider_rejects_other_credential_scopes_before_vault_mutation()
    {
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty);
        using var viewModel = fixture.CreateViewModel();
        var request = new CreateSecretRequest(SecretRef.New(), "Connection key", SecretKind.ApiKey,
            new SecretScope(SecretScopeKind.Connection, "connection"),
            new SecretUsePurpose(SecretUseKind.UserManagement, "connection"));
        using var material = SecretMaterial.CopyFrom("synthetic-key"u8);

        var result = await viewModel.CreateAiProviderDraftAsync(request, material, CancellationToken.None);

        Assert.IsType<SecretVaultResult<SecretMetadata>.Failure>(result);
        Assert.Null(fixture.Vault.CreateRequest);
        Assert.Empty(viewModel.Secrets);
    }

    [Fact]
    public async Task File_provider_credential_creation_mutates_vault_and_refreshes_projection()
    {
        var profile = LocalProfile("files.secret-owner", "Secret owner");
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty with
        {
            FileProviderProfiles = [Store(profile)],
        });
        using var viewModel = fixture.CreateViewModel();
        var projectionChanges = 0;
        viewModel.ProjectionChanged += (_, _) => projectionChanges++;

        var created = await viewModel.CreateFileProviderAsync(
            profile.Id,
            "Production password",
            SecretKind.Password,
            "not-exposed",
            CancellationToken.None);

        Assert.True(created);
        Assert.Equal(profile.Id.Value, fixture.Vault.CreateRequest?.Scope.OwnerId);
        Assert.Equal("Production password", Assert.Single(viewModel.Secrets).Label);
        Assert.False(viewModel.HasNoSecrets);
        Assert.Equal(1, projectionChanges);
    }

    [Fact]
    public async Task Referenced_credential_is_rejected_before_vault_deletion()
    {
        var reference = new SecretRef("secret.in-use");
        var profile = new FileProviderProfile(
            new FileProviderProfileId("files.ftp"),
            FileProviderProfile.CurrentSchemaVersion,
            "Production FTP",
            new FileProviderConfiguration.Ftp(
                "files.example.test",
                21,
                "operator",
                reference,
                FtpSecurityMode.ExplicitTls,
                FtpConnectionMode.AutoPassive));
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty with
        {
            FileProviderProfiles = [Store(profile)],
        });
        using var viewModel = fixture.CreateViewModel();
        var secret = Secret(reference, profile.Id);

        var deleted = await viewModel.DeleteAsync(secret, CancellationToken.None);

        Assert.False(deleted);
        Assert.Equal(0, fixture.Vault.DeleteCount);
        Assert.Contains("file provider Production FTP", fixture.Errors.Single(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A route, a database and a cluster name credentials as a connection
    /// does, so theirs are counted as used and cannot be deleted from under
    /// them either.
    /// </summary>
    [Fact]
    public async Task A_credential_a_route_database_or_cluster_uses_is_kept()
    {
        var routePassword = new SecretRef("secret.route");
        var databasePassword = new SecretRef("secret.database");
        var kubeconfig = new SecretRef("secret.kubeconfig");
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections =
            [
                Store(new NetworkConnectionProfile(
                    new NetworkConnectionId("network.office"),
                    NetworkConnectionProfile.CurrentSchemaVersion,
                    "Office proxy",
                    new NetworkConnectionConfiguration.Proxy(
                        NetworkProxyProtocol.Socks5,
                        "proxy.example.test",
                        1080,
                        "operator",
                        routePassword))),
            ],
            DatabaseConnections =
            [
                Store(new DatabaseConnectionProfile(
                    new DatabaseConnectionProfileId("database.warehouse"),
                    DatabaseConnectionProfile.CurrentSchemaVersion,
                    "Warehouse",
                    "postgres",
                    "Host=warehouse.example.test;Username=reader",
                    passwordSecret: databasePassword)),
            ],
            KubernetesConnections =
            [
                Store(new KubernetesConnectionProfile(
                    new KubernetesConnectionProfileId("cluster.production"),
                    KubernetesConnectionProfile.CurrentSchemaVersion,
                    "Production",
                    null,
                    "production",
                    managedKubeconfigSecret: kubeconfig)),
            ],
        });
        using var viewModel = fixture.CreateViewModel();
        var anyOwner = new FileProviderProfileId("files.any");

        Assert.False(await viewModel.DeleteAsync(Secret(routePassword, anyOwner), CancellationToken.None));
        Assert.False(await viewModel.DeleteAsync(Secret(databasePassword, anyOwner), CancellationToken.None));
        Assert.False(await viewModel.DeleteAsync(Secret(kubeconfig, anyOwner), CancellationToken.None));

        Assert.Equal(0, fixture.Vault.DeleteCount);
        Assert.Contains("route Office proxy", fixture.Errors[0], StringComparison.Ordinal);
        Assert.Contains("database Warehouse", fixture.Errors[1], StringComparison.Ordinal);
        Assert.Contains("Kubernetes connection Production", fixture.Errors[2], StringComparison.Ordinal);
    }

    /// <summary>
    /// A credential is shared or a workspace's own as the connection or
    /// route it was stored for is. Security &amp; Secrets lists the shared
    /// ones and names the workspaces that keep others; editors that look a
    /// credential up still see them all.
    /// </summary>
    [Fact]
    public async Task A_credential_belongs_to_the_workspace_its_connection_or_route_does()
    {
        var client = new WorkspaceId("workspace.client");
        var sharedFiles = LocalProfile("files.shared", "Shared files");
        var clientFiles = LocalProfile("files.client", "Client files") with { OwnerWorkspaceId = client };
        var clientRoute = new NetworkConnectionProfile(
            new NetworkConnectionId("network.client"),
            NetworkConnectionProfile.CurrentSchemaVersion,
            "Client VPN",
            new NetworkConnectionConfiguration.Proxy(NetworkProxyProtocol.Socks5, "vpn.example.test", 1080))
        {
            OwnerWorkspaceId = client,
        };
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty with
        {
            Workspaces =
            [
                Store(new WorkspaceDefinition(
                    client,
                    WorkspaceDefinition.CurrentSchemaVersion,
                    "Client",
                    null,
                    null,
                    [])),
            ],
            FileProviderProfiles = [Store(sharedFiles), Store(clientFiles)],
            NetworkConnections = [Store(clientRoute)],
        });
        fixture.Vault.Metadata =
        [
            Metadata("Shared password", SecretScopeKind.FileProvider, sharedFiles.Id.Value),
            Metadata("Client password", SecretScopeKind.FileProvider, clientFiles.Id.Value),
            Metadata("Client VPN password", SecretScopeKind.NetworkConnection, clientRoute.Id.Value),
            Metadata("Model key", SecretScopeKind.AiProvider, "provider.any"),
            Metadata("Left behind", SecretScopeKind.Connection, "ssh.deleted"),
            Metadata("Chat", SecretScopeKind.WorkspaceChat, client.Value),
        ];
        using var viewModel = fixture.CreateViewModel();
        var projectionChanges = 0;
        viewModel.ProjectionChanged += (_, _) => projectionChanges++;

        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.Equal(5, viewModel.Secrets.Count);
        Assert.Equal(
            ["Left behind", "Model key", "Shared password"],
            viewModel.SharedSecrets.Select(secret => secret.Label),
            StringComparer.Ordinal);
        Assert.False(viewModel.HasNoSharedSecrets);
        Assert.Equal(
            ["Client password", "Client VPN password"],
            viewModel.OwnedBy(client).Select(secret => secret.Label),
            StringComparer.Ordinal);
        Assert.Empty(viewModel.OwnedBy(new WorkspaceId("workspace.other")));
        var link = Assert.Single(viewModel.WorkspacesWithOwnSecrets);
        Assert.Equal("Client", link.Name);
        Assert.Equal(WorkspaceSettingsSection.Connections, link.Section);
        Assert.Equal(1, projectionChanges);

        // Sharing the connection and the route shares their credentials;
        // nothing is read from the vault again.
        fixture.SetSnapshot(fixture.Catalog.Snapshot with
        {
            FileProviderProfiles = [Store(sharedFiles), Store(clientFiles with { OwnerWorkspaceId = null })],
            NetworkConnections = [Store(clientRoute with { OwnerWorkspaceId = null })],
        });
        viewModel.ApplyCatalog();

        Assert.Equal(5, viewModel.SharedSecrets.Count);
        Assert.Empty(viewModel.OwnedBy(client));
        Assert.False(viewModel.HasWorkspacesWithOwnSecrets);
        Assert.Equal(2, projectionChanges);
        Assert.Equal(1, fixture.Vault.ListCount);

        // A catalog change that moves no credential republishes nothing.
        viewModel.ApplyCatalog();
        Assert.Equal(2, projectionChanges);
    }

    /// <summary>
    /// A workspace that was deleted leaves its connections shared, so their
    /// credentials are listed with the shared ones rather than nowhere.
    /// </summary>
    [Fact]
    public void A_credential_whose_workspace_is_gone_is_listed_as_shared()
    {
        var orphan = LocalProfile("files.orphan", "Orphan") with
        {
            OwnerWorkspaceId = new WorkspaceId("workspace.gone"),
        };
        var snapshot = DefinitionCatalogSnapshot.Empty with { FileProviderProfiles = [Store(orphan)] };

        Assert.Null(SecretSettingsViewModel.WorkspaceOf(
            new SecretScope(SecretScopeKind.FileProvider, orphan.Id.Value),
            snapshot));
        Assert.Null(SecretSettingsViewModel.WorkspaceOf(SecretScope.Global, snapshot));
    }

    [Fact]
    public void Dispose_rejects_future_vault_work()
    {
        var fixture = CreateFixture(DefinitionCatalogSnapshot.Empty);
        var viewModel = fixture.CreateViewModel();

        viewModel.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
            viewModel.ReportStatus("No longer available"));
    }

    private static Fixture CreateFixture(DefinitionCatalogSnapshot snapshot)
    {
        var catalog = DispatchProxy.Create<IDefinitionCatalog, CatalogProxy>();
        ((CatalogProxy)(object)catalog).Snapshot = snapshot;
        var vault = DispatchProxy.Create<ISecretVault, VaultProxy>();
        return new(catalog, (VaultProxy)(object)vault, []);
    }

    private static FileProviderProfile LocalProfile(string id, string name) => new(
        new FileProviderProfileId(id),
        FileProviderProfile.CurrentSchemaVersion,
        name,
        new FileProviderConfiguration.Local("/tmp/asura-secret-owner"));

    private static StoredDefinition<T> Store<T>(T definition)
        where T : IDurableDefinition =>
        new(definition, 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private static SecretMetadata Metadata(string label, SecretScopeKind kind, string ownerId) => new(
        SecretRef.New(),
        label,
        SecretKind.Password,
        new SecretScope(kind, ownerId),
        SecretVaultPersistenceKind.MemoryOnly,
        DateTimeOffset.UnixEpoch,
        DateTimeOffset.UnixEpoch);

    private static SecretMetadataViewModel Secret(
        SecretRef reference,
        FileProviderProfileId profileId) => new(
        reference,
        "FTP password",
        nameof(SecretKind.Password),
        "File provider",
        "Never",
        "Never",
        new SecretScope(SecretScopeKind.FileProvider, profileId.Value),
        "Used",
        1);

    private sealed record Fixture(
        IDefinitionCatalog Catalog,
        VaultProxy Vault,
        List<string> Errors)
    {
        public void SetSnapshot(DefinitionCatalogSnapshot snapshot) =>
            ((CatalogProxy)(object)Catalog).Snapshot = snapshot;

        public SecretSettingsViewModel CreateViewModel() => new(
            Catalog,
            (ISecretVault)(object)Vault,
            null,
            null,
            null,
            _ => { },
            () => { },
            Errors.Add);
    }

    public class CatalogProxy : DispatchProxy
    {
        public DefinitionCatalogSnapshot Snapshot { get; set; } =
            DefinitionCatalogSnapshot.Empty;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name switch
            {
                "get_Snapshot" => Snapshot,
                "add_Changed" or "remove_Changed" => null,
                _ => throw new NotSupportedException(targetMethod?.Name),
            };
    }

    public class VaultProxy : DispatchProxy
    {
        private IReadOnlyList<SecretMetadata> _metadata = [];

        /// <summary>What the vault already holds.</summary>
        public IReadOnlyList<SecretMetadata> Metadata
        {
            get => _metadata;
            set => _metadata = value;
        }

        public int ListCount { get; private set; }

        public CreateSecretRequest? CreateRequest { get; private set; }

        public int DeleteCount { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            args ??= [];
            if (targetMethod?.Name == nameof(ISecretVault.CreateAsync)
                && args is
                [
                    CreateSecretRequest request,
                    SecretMaterial,
                    CancellationToken,
                ])
            {
                CreateRequest = request;
                var metadata = new SecretMetadata(
                    request.Reference,
                    request.Label,
                    request.Kind,
                    request.Scope,
                    SecretVaultPersistenceKind.MemoryOnly,
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch);
                _metadata = [metadata];
                return ValueTask.FromResult(
                    SecretVaultResult<SecretMetadata>.Succeed(metadata));
            }

            if (targetMethod?.Name == nameof(ISecretVault.DeleteAsync))
            {
                DeleteCount++;
                return ValueTask.FromResult(
                    SecretVaultResult<Unit>.Succeed(Unit.Value));
            }

            if (targetMethod?.Name == nameof(ISecretVault.ListMetadataAsync))
            {
                ListCount++;
            }

            return targetMethod?.Name switch
            {
                "get_Availability" => new SecretVaultAvailability(
                    SecretVaultAvailabilityState.Available,
                    SecretVaultPersistenceKind.MemoryOnly,
                    SecretVaultCapabilities.All,
                    "test",
                    "test_available",
                    "Test vault is available."),
                nameof(ISecretVault.ListMetadataAsync) =>
                    ValueTask.FromResult(
                        SecretVaultResult<IReadOnlyList<SecretMetadata>>
                            .Succeed(_metadata)),
                nameof(IDisposable.Dispose) => null,
                _ => throw new NotSupportedException(targetMethod?.Name),
            };
        }
    }
}
