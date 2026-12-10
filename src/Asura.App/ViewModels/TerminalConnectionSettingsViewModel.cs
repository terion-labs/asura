using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Asura.Git;

namespace Asura.App.ViewModels;

/// <summary>
/// Owns terminal-connection definition authoring and optimistic persistence.
/// Opening connections and projecting them into the running shell remain root concerns.
/// </summary>
public sealed class TerminalConnectionSettingsViewModel : IDisposable
{
    private readonly IDefinitionCatalog _catalog;
    private readonly IConnectionRuntime _connectionRuntime;
    private readonly IConnectionSecurityRuntime? _connectionSecurityRuntime;
    private readonly IGitRepositoryClient? _gitRepositoryClient;
    private readonly Func<IReadOnlyList<SecretMetadataViewModel>> _secretMetadata;
    private bool _disposed;

    public TerminalConnectionSettingsViewModel(
        IDefinitionCatalog catalog,
        IConnectionRuntime connectionRuntime,
        IConnectionSecurityRuntime? connectionSecurityRuntime = null,
        IGitRepositoryClient? gitRepositoryClient = null,
        Func<IReadOnlyList<SecretMetadataViewModel>>? secretMetadata = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _connectionRuntime = connectionRuntime
            ?? throw new ArgumentNullException(nameof(connectionRuntime));
        _connectionSecurityRuntime = connectionSecurityRuntime;
        _gitRepositoryClient = gitRepositoryClient;
        _secretMetadata = secretMetadata ?? (() => []);
    }

    /// <param name="connectionId">The connection to edit, or null for a new one.</param>
    /// <param name="newOwner">
    /// The workspace a new connection is being added to. An existing one
    /// keeps its own. Either way the editor offers only the connections this
    /// one can go through: the shared ones and its workspace's.
    /// </param>
    public ConnectionEditorViewModel CreateEditor(
        ConnectionId? connectionId = null,
        WorkspaceId? newOwner = null)
    {
        ThrowIfDisposed();
        var catalog = _catalog.Snapshot;
        var existing = connectionId is { } id
            ? catalog.Connections.SingleOrDefault(item => item.Value.Id == id)
            : null;
        var savedConnections = catalog
            .VisibleIn(existing is null ? newOwner : catalog.OwnerOf(existing.Value))
            .Connections
            .Select(item => item.Value)
            .ToArray();
        if (connectionId is null)
        {
            return new ConnectionEditorViewModel(
                _connectionRuntime,
                securityRuntime: _connectionSecurityRuntime,
                gitClient: _gitRepositoryClient,
                savedConnections: savedConnections,
                secrets: _secretMetadata());
        }

        var stored = existing
            ?? throw FailureReason.Readable(new InvalidOperationException(
                ConnectionsText.ConnectionNoLongerExists));
        return new ConnectionEditorViewModel(
            _connectionRuntime,
            stored.Value,
            stored.Revision,
            _connectionSecurityRuntime,
            _gitRepositoryClient,
            savedConnections,
            _secretMetadata());
    }

    public ValueTask<DefinitionStoreResult<StoredDefinition<ConnectionProfile>>> SaveAsync(
        ConnectionEditorSaveRequest request,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(request);
        return _catalog.SaveConnectionAsync(
            request.Profile,
            request.ExpectedRevision,
            cancellationToken);
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
