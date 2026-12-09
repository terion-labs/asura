using Asura.Core;

namespace Asura.Application;

public sealed record DefinitionCatalogSnapshot(
    IReadOnlyList<StoredDefinition<ConnectionProfile>> Connections,
    IReadOnlyList<StoredDefinition<LayoutDefinition>> Layouts,
    IReadOnlyList<StoredDefinition<ScreenDefinition>> Screens,
    IReadOnlyList<StoredDefinition<WorkspaceDefinition>> Workspaces,
    IReadOnlyList<StoredDefinition<ThemePreference>> Themes,
    IReadOnlyList<StoredDefinition<TerminalProfile>> TerminalProfiles,
    IReadOnlyList<StoredDefinition<KeymapProfile>> Keymaps,
    IReadOnlyList<StoredDefinition<FileProviderProfile>> FileProviderProfiles,
    IReadOnlyList<StoredDefinition<QuickTerminalSettings>> QuickTerminalSettings)
{
    public static DefinitionCatalogSnapshot Empty { get; } = new([], [], [], [], [], [], [], [], []);

    public IReadOnlyList<StoredDefinition<AiProviderProfile>> AiProviderProfiles { get; init; } = [];

    public IReadOnlyList<StoredDefinition<McpServerProfile>> McpServerProfiles { get; init; } = [];

    public IReadOnlyList<StoredDefinition<KubernetesConnectionProfile>> KubernetesConnections { get; init; } = [];

    public IReadOnlyList<StoredDefinition<DatabaseConnectionProfile>> DatabaseConnections { get; init; } = [];

    public IReadOnlyList<StoredDefinition<BrowserProfileDefinition>> BrowserProfiles { get; init; } = [];

    public IReadOnlyList<StoredDefinition<NetworkConnectionProfile>> NetworkConnections { get; init; } = [];

    public IReadOnlyList<StoredDefinition<ApplicationNetworkSettings>> ApplicationNetworkSettings { get; init; } = [];

    /// <summary>
    /// The workspace a connection or route belongs to, or null when every
    /// workspace shares it. One whose workspace is gone reads as shared, so
    /// deleting a workspace never strands what it owned, and undoing the
    /// delete hands them back.
    /// </summary>
    public WorkspaceId? OwnerOf(IWorkspaceOwned connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        return connection.OwnerWorkspaceId is { } owner
            && Workspaces.Any(workspace => workspace.Value.Id == owner)
            ? owner
            : null;
    }

    /// <summary>
    /// This catalog as one workspace lists it: the shared connections and
    /// routes plus the ones that workspace owns. Null lists the shared ones
    /// only. Listing code reads this; looking one up by id reads the whole
    /// catalog, so a tab that already uses another workspace's connection
    /// keeps working.
    /// </summary>
    public DefinitionCatalogSnapshot VisibleIn(WorkspaceId? workspace) => this with
    {
        Connections = Visible(Connections, workspace),
        FileProviderProfiles = Visible(FileProviderProfiles, workspace),
        DatabaseConnections = Visible(DatabaseConnections, workspace),
        KubernetesConnections = Visible(KubernetesConnections, workspace),
        NetworkConnections = Visible(NetworkConnections, workspace),
    };

    /// <summary>
    /// The routes a workspace can be offered: the shared ones plus its own.
    /// Null gives the shared routes, which is what the default every
    /// workspace follows chooses from.
    /// </summary>
    public IReadOnlyList<NetworkConnectionProfile> RoutesIn(WorkspaceId? workspace) =>
        [.. Visible(NetworkConnections, workspace).Select(item => item.Value)];

    /// <summary>
    /// What an editor offers for a set of panels: what <see cref="VisibleIn"/>
    /// lists, plus the connections those panels already use. A tab moved in
    /// from another workspace keeps its connection, so its editor has to be
    /// able to name it.
    /// </summary>
    public DefinitionCatalogSnapshot OfferedIn(
        WorkspaceId? workspace,
        IEnumerable<ScreenPanelDefinition> panels,
        IEnumerable<ConnectionId>? connections = null)
    {
        ArgumentNullException.ThrowIfNull(panels);
        var used = panels.ToArray();
        var usedConnections = used
            .Select(panel => panel.ConnectionId)
            .OfType<ConnectionId>()
            .Concat(connections ?? [])
            .ToHashSet();
        var usedFiles = used
            .Select(panel => panel.FileProviderProfileId)
            .OfType<FileProviderProfileId>()
            .ToHashSet();
        var usedClusters = used
            .Select(panel => panel.KubernetesTarget?.ProfileId)
            .OfType<KubernetesConnectionProfileId>()
            .ToHashSet();
        return this with
        {
            Connections = [.. Connections.Where(item =>
                IsVisibleIn(item.Value, workspace) || usedConnections.Contains(item.Value.Id))],
            FileProviderProfiles = [.. FileProviderProfiles.Where(item =>
                IsVisibleIn(item.Value, workspace) || usedFiles.Contains(item.Value.Id))],
            DatabaseConnections = Visible(DatabaseConnections, workspace),
            KubernetesConnections = [.. KubernetesConnections.Where(item =>
                IsVisibleIn(item.Value, workspace) || usedClusters.Contains(item.Value.Id))],
        };
    }

    /// <summary>Whether <see cref="VisibleIn"/> for that workspace lists this connection.</summary>
    public bool IsVisibleIn(IWorkspaceOwned connection, WorkspaceId? workspace) =>
        OwnerOf(connection) is not { } owner || owner == workspace;

    private IReadOnlyList<StoredDefinition<TDefinition>> Visible<TDefinition>(
        IReadOnlyList<StoredDefinition<TDefinition>> definitions,
        WorkspaceId? workspace)
        where TDefinition : IDurableDefinition, IWorkspaceOwned =>
        definitions.All(item => item.Value.OwnerWorkspaceId is null)
            ? definitions
            : [.. definitions.Where(item => IsVisibleIn(item.Value, workspace))];
}
