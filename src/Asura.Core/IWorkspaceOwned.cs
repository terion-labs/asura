namespace Asura.Core;

/// <summary>
/// A saved connection of any kind, or a saved route. With no owner it is
/// shared: every workspace lists it. With an owner, only that workspace
/// lists it.
/// </summary>
/// <remarks>
/// The owner is stored on the connection, not listed on the workspace, so a
/// workspace's own connections are created, edited and deleted without
/// touching the workspace's definition or its revision. Ownership decides
/// where a connection is offered, not whether an id resolves: a tab that
/// already uses a connection keeps working wherever the tab ends up. A
/// connection whose owner no longer exists reads as shared (see
/// <c>DefinitionCatalogSnapshot.OwnerOf</c>), so deleting a workspace loses
/// no connection, and undoing the delete gives them back to it.
/// </remarks>
public interface IWorkspaceOwned
{
    /// <summary>The workspace this belongs to; null when it is shared.</summary>
    WorkspaceId? OwnerWorkspaceId { get; }
}
