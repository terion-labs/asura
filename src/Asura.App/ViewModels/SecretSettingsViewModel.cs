using System.Collections.ObjectModel;
using System.Text;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Owns credential-vault mutation, dependency validation, and metadata
/// projection. The shell supplies the runtime effects that cross feature
/// boundaries after a credential changes.
/// </summary>
/// <remarks>
/// A credential belongs to whatever it was stored for, so it is shared or a
/// workspace's own exactly as that connection or route is. Nothing about
/// the workspace is stored with the credential: move the connection and its
/// credentials follow.
/// </remarks>
public sealed class SecretSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IDefinitionCatalog _catalog;
    private readonly ISecretVault _vault;
    private readonly IFileProviderProfileRuntime? _fileProviderRuntime;
    private readonly IAiProviderProfileRuntime? _aiProviderRuntime;
    private readonly IMcpCredentialSessionInvalidator? _mcpSessionInvalidator;
    private readonly Action<SecretRef> _invalidateMcpTests;
    private readonly Action _clearError;
    private readonly Action<string> _setError;
    private string _status = ConnectionsText.CheckingSecretStore(PlatformTerms.SecretStore);
    private IReadOnlyList<SecretMetadata> _metadata = [];
    private bool _disposed;

    public SecretSettingsViewModel(
        IDefinitionCatalog catalog,
        ISecretVault vault,
        IFileProviderProfileRuntime? fileProviderRuntime,
        IAiProviderProfileRuntime? aiProviderRuntime,
        IMcpCredentialSessionInvalidator? mcpSessionInvalidator,
        Action<SecretRef> invalidateMcpTests,
        Action clearError,
        Action<string> setError)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        _fileProviderRuntime = fileProviderRuntime;
        _aiProviderRuntime = aiProviderRuntime;
        _mcpSessionInvalidator = mcpSessionInvalidator;
        _invalidateMcpTests = invalidateMcpTests
            ?? throw new ArgumentNullException(nameof(invalidateMcpTests));
        _clearError = clearError ?? throw new ArgumentNullException(nameof(clearError));
        _setError = setError ?? throw new ArgumentNullException(nameof(setError));
    }

    public event EventHandler? ProjectionChanged;

    /// <summary>
    /// Every stored credential, whoever it belongs to. Editors that look one
    /// up by what it is for read this; the lists people manage credentials
    /// in read <see cref="SharedSecrets"/> or <see cref="OwnedBy"/>.
    /// </summary>
    public ObservableCollection<SecretMetadataViewModel> Secrets { get; } = [];

    public bool HasNoSecrets => Secrets.Count == 0;

    /// <summary>
    /// The credentials for what every workspace shares: what Security &amp;
    /// Secrets lists.
    /// </summary>
    public ObservableCollection<SecretMetadataViewModel> SharedSecrets { get; } = [];

    public bool HasNoSharedSecrets => SharedSecrets.Count == 0;

    /// <summary>
    /// The workspaces that have credentials of their own, which the shared
    /// list leaves out. Each leads to that workspace's Connections tab.
    /// </summary>
    public IReadOnlyList<WorkspaceSettingsLink> WorkspacesWithOwnSecrets { get; private set; } = [];

    public bool HasWorkspacesWithOwnSecrets => WorkspacesWithOwnSecrets.Count > 0;

    /// <summary>The credentials for one workspace's own connections and routes.</summary>
    public IReadOnlyList<SecretMetadataViewModel> OwnedBy(WorkspaceId workspace) =>
        [.. Secrets.Where(secret => secret.Workspace == workspace)];

    /// <summary>
    /// Sorts the credentials already listed again after the catalog changed,
    /// without asking the vault: a connection that moved takes its
    /// credentials with it.
    /// </summary>
    public void ApplyCatalog()
    {
        ThrowIfDisposed();
        Publish(onlyIfChanged: true);
    }

    public IReadOnlyList<SecretKind> Kinds { get; } = Enum.GetValues<SecretKind>();

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public async ValueTask<bool> CreateConnectionAsync(
        ConnectionId connectionId,
        string label,
        SecretKind kind,
        string value,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _clearError();
        if (_catalog.Snapshot.Connections.All(item => item.Value.Id != connectionId))
        {
            return Fail(ConnectionsText.ChooseExistingConnectionForCredential);
        }

        return await CreateAsync(
            SecretRef.New(),
            label,
            kind,
            value,
            new SecretScope(SecretScopeKind.Connection, connectionId.Value),
            cancellationToken);
    }

    public async ValueTask<bool> CreateFileProviderAsync(
        FileProviderProfileId profileId,
        string label,
        SecretKind kind,
        string value,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _clearError();
        if (_catalog.Snapshot.FileProviderProfiles.All(item => item.Value.Id != profileId))
        {
            return Fail(ConnectionsText.ChooseExistingFileProviderForCredential);
        }

        return await CreateAsync(
            SecretRef.New(),
            label,
            kind,
            value,
            new SecretScope(SecretScopeKind.FileProvider, profileId.Value),
            cancellationToken);
    }

    public async ValueTask<SecretVaultResult<SecretMetadata>> CreateAiProviderDraftAsync(
        CreateSecretRequest request,
        SecretMaterial material,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(material);
        if (request.Scope.Kind != SecretScopeKind.AiProvider || request.Kind != SecretKind.ApiKey)
        {
            return SecretVaultResult<SecretMetadata>.Fail(SecretVaultError.Create(SecretVaultErrorCode.InvalidRequest));
        }

        // Drafts already have a stable provider ID but are not in the catalog yet.
        var result = await _vault.CreateAsync(request, material, cancellationToken);
        if (result is SecretVaultResult<SecretMetadata>.Success)
        {
            await RefreshAsync(cancellationToken);
        }

        return result;
    }

    public async ValueTask<bool> CreateAiProviderAsync(
        AiProviderProfileId profileId,
        string label,
        string value,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _clearError();
        var profile = _catalog.Snapshot.AiProviderProfiles
            .Select(item => item.Value)
            .SingleOrDefault(item => item.Id == profileId);
        if (profile is null)
        {
            return Fail(ConnectionsText.ChooseExistingAiProviderForCredential);
        }

        if (profile.Authentication is not AiProviderAuthentication.ApiKey apiKey)
        {
            return Fail(ConnectionsText.AiProviderUnauthenticated);
        }

        var created = await CreateAsync(
            apiKey.Secret,
            label,
            SecretKind.ApiKey,
            value,
            new SecretScope(SecretScopeKind.AiProvider, profileId.Value),
            cancellationToken);
        if (created && _aiProviderRuntime is not null)
        {
            await _aiProviderRuntime.ReloadAsync(cancellationToken);
        }

        return created;
    }

    public async ValueTask<bool> CreateMcpServerAsync(
        McpServerSecretTargetViewModel target,
        string label,
        SecretKind kind,
        string value,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(target);
        _clearError();
        var profile = _catalog.Snapshot.McpServerProfiles
            .Select(item => item.Value)
            .SingleOrDefault(item => item.Id == target.ProfileId);
        var bindingStillExists = profile is not null
            && SecretDefinitionReferences
                .EnumerateMcpServerCredentialBindings(profile)
                .Any(binding =>
                    binding.Kind == target.BindingKind
                    && string.Equals(
                        binding.Name,
                        target.BindingName,
                        StringComparison.Ordinal)
                    && binding.Reference == target.Reference);
        if (!bindingStillExists)
        {
            return Fail(ConnectionsText.McpCredentialBindingChanged);
        }

        return await CreateAsync(
            target.Reference,
            label,
            kind,
            value,
            new SecretScope(SecretScopeKind.McpServer, target.ProfileId.Value),
            cancellationToken);
    }

    public async ValueTask<bool> DeleteAsync(
        SecretMetadataViewModel secret,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(secret);
        _clearError();
        var dependents = Dependencies(_catalog.Snapshot, secret.Reference);
        if (dependents.Length > 0)
        {
            return Fail(ConnectionsText.CredentialStillReferenced(ListText.Join(dependents)));
        }

        var result = await _vault.DeleteAsync(
            new DeleteSecretRequest(
                secret.Reference,
                secret.SecretScope,
                ManagementPurpose(secret)),
            cancellationToken);
        if (result is SecretVaultResult<Unit>.Failure failure)
        {
            return Fail(failure.Error.Message);
        }

        await CompleteMcpMutationAsync(secret);
        await RefreshAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Why a new label was refused: the request accepts a label that isn't
    /// empty and is at most 256 characters long, and throws
    /// <see cref="ArgumentOutOfRangeException"/> only for the length.
    /// </summary>
    internal static string RelabelRefusal(ArgumentException exception) => exception is ArgumentOutOfRangeException
        ? ConnectionsText.CredentialLabelTooLong
        : ConnectionsText.CredentialLabelRequiredTryAgain;

    public async ValueTask<bool> RelabelAsync(
        SecretMetadataViewModel secret,
        string label,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(secret);
        _clearError();
        SecretVaultResult<SecretMetadata> result;
        try
        {
            result = await _vault.RelabelAsync(
                new RelabelSecretRequest(
                    secret.Reference,
                    secret.SecretScope,
                    label,
                    ManagementPurpose(secret)),
                cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return Fail(FailureReason.Refusal(
                "secret.relabel.refused",
                exception,
                RelabelRefusal(exception)));
        }

        if (result is SecretVaultResult<SecretMetadata>.Failure failure)
        {
            return Fail(failure.Error.Message);
        }

        await RefreshAsync(cancellationToken);
        return true;
    }

    public async ValueTask<bool> ReplaceAsync(
        SecretMetadataViewModel secret,
        SecretMaterial replacement,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(replacement);
        _clearError();
        var result = await _vault.ReplaceAsync(
            new ReplaceSecretRequest(
                secret.Reference,
                secret.SecretScope,
                ManagementPurpose(secret)),
            replacement,
            cancellationToken);
        if (result is SecretVaultResult<SecretMetadata>.Failure failure)
        {
            return Fail(failure.Error.Message);
        }

        await CompleteMcpMutationAsync(secret);
        await RefreshAsync(cancellationToken);
        if (secret.SecretScope.Kind == SecretScopeKind.FileProvider
            && _fileProviderRuntime is not null)
        {
            await _fileProviderRuntime.ReloadAsync(cancellationToken);
        }
        else if (secret.SecretScope.Kind == SecretScopeKind.AiProvider
            && _aiProviderRuntime is not null)
        {
            await _aiProviderRuntime.ReloadAsync(cancellationToken);
        }

        return true;
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        try
        {
            Status = _vault.Availability.Message;
            var result = await _vault.ListMetadataAsync(
                new ListSecretMetadataRequest(null, SecretUsePurpose.ManageAll()),
                cancellationToken);
            if (result is SecretVaultResult<IReadOnlyList<SecretMetadata>>.Failure failure)
            {
                Status = failure.Error.Message;
                return;
            }

            _metadata = ((SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success)result).Value;
            Publish(onlyIfChanged: false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception) when (!_disposed)
        {
            Status = ConnectionsText.SecretStoreReadFailed(PlatformTerms.SecretStore);
            OnPropertyChanged(nameof(HasNoSecrets));
        }
    }

    public void ReportStatus(string message)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Status = message.Trim();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ProjectionChanged = null;
    }

    private async ValueTask<bool> CreateAsync(
        SecretRef reference,
        string label,
        SecretKind kind,
        string value,
        SecretScope scope,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(label) || string.IsNullOrEmpty(value))
        {
            return Fail(ConnectionsText.CredentialLabelAndValueRequiredShort);
        }

        var bytes = Encoding.UTF8.GetBytes(value);
        using var material = SecretMaterial.TakeOwnership(bytes);
        var result = await _vault.CreateAsync(
            new CreateSecretRequest(
                reference,
                label.Trim(),
                kind,
                scope,
                new SecretUsePurpose(
                    SecretUseKind.UserManagement,
                    scope.OwnerId ?? SecretUsePurpose.GlobalTargetId)),
            material,
            cancellationToken);
        if (result is SecretVaultResult<SecretMetadata>.Failure failure)
        {
            return Fail(failure.Error.Message);
        }

        await RefreshAsync(cancellationToken);
        return true;
    }

    private async Task CompleteMcpMutationAsync(SecretMetadataViewModel secret)
    {
        if (secret.SecretScope.Kind != SecretScopeKind.McpServer)
        {
            return;
        }

        _invalidateMcpTests(secret.Reference);
        if (_mcpSessionInvalidator is not null)
        {
            await _mcpSessionInvalidator.InvalidateAsync(secret.Reference);
        }
    }

    /// <param name="onlyIfChanged">
    /// A catalog change happens far more often than one that moves a
    /// credential, so it publishes only a list that differs. A read of the
    /// vault always publishes: what a credential holds can change with
    /// nothing in its row changing.
    /// </param>
    private void Publish(bool onlyIfChanged)
    {
        var snapshot = _catalog.Snapshot;
        SecretMetadataViewModel[] values = [.. _metadata
            .Where(item => item.Scope.Kind != SecretScopeKind.WorkspaceChat)
            .OrderBy(item => item.Label, DisplayOrder.Instance)
            .Select(item => Project(item, snapshot))];
        if (onlyIfChanged && Secrets.SequenceEqual(values))
        {
            return;
        }

        Secrets.Clear();
        SharedSecrets.Clear();
        foreach (var value in values)
        {
            Secrets.Add(value);
            if (value.Workspace is null)
            {
                SharedSecrets.Add(value);
            }
        }

        var owners = values.Select(value => value.Workspace).OfType<WorkspaceId>().ToHashSet();
        WorkspacesWithOwnSecrets = WorkspaceSettingsLink.For(
            snapshot.Workspaces.Select(item => item.Value),
            WorkspaceSettingsSection.Connections,
            workspace => owners.Contains(workspace.Id));
        OnPropertyChanged(nameof(Secrets));
        OnPropertyChanged(nameof(HasNoSecrets));
        OnPropertyChanged(nameof(SharedSecrets));
        OnPropertyChanged(nameof(HasNoSharedSecrets));
        OnPropertyChanged(nameof(WorkspacesWithOwnSecrets));
        OnPropertyChanged(nameof(HasWorkspacesWithOwnSecrets));
        ProjectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The workspace a credential belongs to: the owner of the connection or
    /// route it was stored for. Null when that is shared, when it no longer
    /// exists, or when the credential is for something no workspace owns
    /// (an AI provider, an MCP server, a browser profile, an unsaved
    /// database tab's recovery).
    /// </summary>
    internal static WorkspaceId? WorkspaceOf(SecretScope scope, DefinitionCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(snapshot);
        return scope.Kind switch
        {
            SecretScopeKind.Connection => Owner(snapshot.Connections),
            SecretScopeKind.FileProvider => Owner(snapshot.FileProviderProfiles),
            SecretScopeKind.DatabaseConnection => Owner(snapshot.DatabaseConnections),
            SecretScopeKind.KubernetesConnection => Owner(snapshot.KubernetesConnections),
            SecretScopeKind.NetworkConnection => Owner(snapshot.NetworkConnections),
            _ => null,
        };

        WorkspaceId? Owner<TDefinition>(IReadOnlyList<StoredDefinition<TDefinition>> definitions)
            where TDefinition : IDurableDefinition, IWorkspaceOwned =>
            definitions.FirstOrDefault(item =>
                    string.Equals(item.Value.Key.Value, scope.OwnerId, StringComparison.Ordinal))
                is { } stored
                ? snapshot.OwnerOf(stored.Value)
                : null;
    }

    private static SecretMetadataViewModel Project(
        SecretMetadata metadata,
        DefinitionCatalogSnapshot snapshot)
    {
        var dependencies = Dependencies(snapshot, metadata.Reference);
        return new SecretMetadataViewModel(
            metadata.Reference,
            metadata.Label,
            KindLabel(metadata.Kind),
            ScopeLabel(metadata.Scope.Kind),
            // In the reader's own date style, as Files, Git and the agent
            // write a moment.
            DateText.Format(metadata.UpdatedAt),
            DateText.Format(metadata.LastUsedAt, ConnectionsText.CredentialNeverUsed),
            metadata.Scope,
            dependencies.Length == 0
                ? ConnectionsText.CredentialNotUsedBySavedItem
                : ConnectionsText.CredentialUsedBy(ListText.Join(dependencies)),
            dependencies.Length,
            WorkspaceOf(metadata.Scope, snapshot));
    }

    /// <summary>A credential's kind in words, not the enum value ("ApiKey").</summary>
    internal static string KindLabel(SecretKind kind) => kind switch
    {
        SecretKind.Password => CommonText.Password,
        SecretKind.PrivateKey => ConnectionsText.CredentialKindPrivateKey,
        SecretKind.Passphrase => ConnectionsText.CredentialKindPassphrase,
        SecretKind.Token => ConnectionsText.CredentialKindToken,
        SecretKind.ApiKey => ConnectionsText.CredentialKindApiKey,
        SecretKind.Certificate => ConnectionsText.CredentialKindCertificate,
        _ => ConnectionsText.CredentialKindOther,
    };

    /// <summary>
    /// What a credential belongs to, in words. The owner's identifier used to
    /// follow the enum value ("AiProvider · 01a0df93…"); the list's "Used by"
    /// line names the owner people recognize.
    /// </summary>
    internal static string ScopeLabel(SecretScopeKind kind) => kind switch
    {
        SecretScopeKind.Global => ConnectionsText.CredentialScopeGlobal,
        SecretScopeKind.Connection => ConnectionsText.CredentialScopeConnection,
        SecretScopeKind.AiProvider => ConnectionsText.CredentialScopeAiProvider,
        SecretScopeKind.McpServer => ConnectionsText.CredentialScopeMcpServer,
        SecretScopeKind.BrowserProfile => ConnectionsText.CredentialScopeBrowserProfile,
        SecretScopeKind.FileProvider => ConnectionsText.CredentialScopeFileProvider,
        SecretScopeKind.DatabaseConnection => ConnectionsText.CredentialScopeDatabaseConnection,
        SecretScopeKind.NetworkConnection => ConnectionsText.CredentialScopeNetworkConnection,
        SecretScopeKind.DatabaseRecovery => ConnectionsText.CredentialScopeDatabaseRecovery,
        SecretScopeKind.KubernetesConnection => ConnectionsText.CredentialScopeKubernetesConnection,
        SecretScopeKind.WorkspaceChat => ConnectionsText.CredentialScopeWorkspaceChat,
        _ => ConnectionsText.CredentialScopeOther,
    };

    private static string[] Dependencies(
        DefinitionCatalogSnapshot snapshot,
        SecretRef reference)
    {
        var connections = snapshot.Connections
            .Select(item => item.Value)
            .Where(connection => SecretDefinitionReferences.Uses(connection, reference))
            .Select(connection => ConnectionsText.CredentialDependentConnection(connection.Name));
        var fileProviders = snapshot.FileProviderProfiles
            .Select(item => item.Value)
            .Where(profile => SecretDefinitionReferences.Uses(profile, reference))
            .Select(profile => ConnectionsText.CredentialDependentFileProvider(profile.Name));
        var aiProviders = snapshot.AiProviderProfiles
            .Select(item => item.Value)
            .Where(profile => SecretDefinitionReferences.Uses(profile, reference))
            .Select(profile => ConnectionsText.CredentialDependentAiProvider(profile.Name));
        var mcpServers = snapshot.McpServerProfiles
            .Select(item => item.Value)
            .Where(profile => SecretDefinitionReferences.Uses(profile, reference))
            .Select(profile => ConnectionsText.CredentialDependentMcpServer(profile.Name));
        var browserProfiles = snapshot.BrowserProfiles
            .Select(item => item.Value)
            .Where(profile => SecretDefinitionReferences.Uses(profile, reference))
            .Select(profile => ConnectionsText.CredentialDependentBrowserProfile(profile.Name));
        var routes = snapshot.NetworkConnections
            .Select(item => item.Value)
            .Where(route => SecretDefinitionReferences.Uses(route, reference))
            .Select(route => ConnectionsText.CredentialDependentRoute(route.Name));
        var databases = snapshot.DatabaseConnections
            .Select(item => item.Value)
            .Where(connection => SecretDefinitionReferences.Uses(connection, reference))
            .Select(connection => ConnectionsText.CredentialDependentDatabase(connection.Name));
        var clusters = snapshot.KubernetesConnections
            .Select(item => item.Value)
            .Where(connection => SecretDefinitionReferences.Uses(connection, reference))
            .Select(connection => ConnectionsText.CredentialDependentKubernetesConnection(connection.Name));
        return [.. connections
            .Concat(fileProviders)
            .Concat(aiProviders)
            .Concat(mcpServers)
            .Concat(browserProfiles)
            .Concat(routes)
            .Concat(databases)
            .Concat(clusters)
            .Order(DisplayOrder.Instance)];
    }

    private static SecretUsePurpose ManagementPurpose(
        SecretMetadataViewModel secret) =>
        new(
            SecretUseKind.UserManagement,
            secret.SecretScope.Kind == SecretScopeKind.Global
                ? SecretUsePurpose.GlobalTargetId
                : secret.SecretScope.OwnerId!);

    private bool Fail(string message)
    {
        _setError(message);
        return false;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
