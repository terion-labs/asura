using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// A change to the runtime workspace graph, named twice: an English name for
/// diagnostics and a phrase from the vocabulary that the coordinator's error
/// sentences insert after "the".
/// </summary>
public sealed class RuntimeGraphOperation
{
    private readonly Func<string> _displayName;

    private RuntimeGraphOperation(string diagnosticName, Func<string> displayName)
    {
        DiagnosticName = diagnosticName;
        _displayName = displayName;
    }

    public string DiagnosticName { get; }

    public string DisplayName => _displayName();

    /// <summary>The same operation, checked again after its reply was lost.</summary>
    public RuntimeGraphOperation Reconciliation =>
        new(
            $"{DiagnosticName} reconciliation",
            () => WorkspacesText.GraphOperationReconciliation(DisplayName));

    public override string ToString() => DiagnosticName;

    public static RuntimeGraphOperation WorkspaceRegistration { get; } =
        new("workspace registration", () => WorkspacesText.GraphOperationWorkspaceRegistration);

    public static RuntimeGraphOperation WorkspaceRefresh { get; } =
        new("workspace refresh", () => WorkspacesText.GraphOperationWorkspaceRefresh);

    public static RuntimeGraphOperation WorkspaceEvent { get; } =
        new("workspace event", () => WorkspacesText.GraphOperationWorkspaceEvent);

    public static RuntimeGraphOperation WorkspaceResynchronization { get; } =
        new("workspace resynchronization", () => WorkspacesText.GraphOperationWorkspaceResynchronization);

    public static RuntimeGraphOperation TabActivation { get; } =
        new("tab activation", () => WorkspacesText.GraphOperationTabActivation);

    public static RuntimeGraphOperation PanelActivation { get; } =
        new("panel activation", () => WorkspacesText.GraphOperationPanelActivation);

    public static RuntimeGraphOperation TabTransfer { get; } =
        new("tab transfer", () => WorkspacesText.GraphOperationTabTransfer);

    public static RuntimeGraphOperation PanelTransfer { get; } =
        new("panel transfer", () => WorkspacesText.GraphOperationPanelTransfer);

    public static RuntimeGraphOperation TabCreation { get; } =
        new("tab creation", () => WorkspacesText.GraphOperationTabCreation);

    public static RuntimeGraphOperation TabRemoval { get; } =
        new("tab removal", () => WorkspacesText.GraphOperationTabRemoval);

    public static RuntimeGraphOperation LastTabRemoval { get; } =
        new("last tab removal", () => WorkspacesText.GraphOperationLastTabRemoval);

    public static RuntimeGraphOperation TabReorder { get; } =
        new("tab reorder", () => WorkspacesText.GraphOperationTabReorder);

    public static RuntimeGraphOperation TabIdentityUpdate { get; } =
        new("tab identity update", () => WorkspacesText.GraphOperationTabIdentityUpdate);

    public static RuntimeGraphOperation ClosedTabReopen { get; } =
        new("closed tab reopen", () => WorkspacesText.GraphOperationClosedTabReopen);

    public static RuntimeGraphOperation LauncherTabCreation { get; } =
        new("launcher tab creation", () => WorkspacesText.GraphOperationLauncherTabCreation);

    public static RuntimeGraphOperation ConnectionTabCreation { get; } =
        new("connection tab creation", () => WorkspacesText.GraphOperationConnectionTabCreation);

    public static RuntimeGraphOperation FileConnectionTabCreation { get; } =
        new("file connection tab creation", () => WorkspacesText.GraphOperationFileConnectionTabCreation);

    public static RuntimeGraphOperation FolderTabCreation { get; } =
        new("folder tab creation", () => WorkspacesText.GraphOperationFolderTabCreation);

    public static RuntimeGraphOperation DatabaseConnectionTabCreation { get; } =
        new("database connection tab creation", () => WorkspacesText.GraphOperationDatabaseConnectionTabCreation);

    public static RuntimeGraphOperation DatabaseViewerTabCreation { get; } =
        new("database viewer tab creation", () => WorkspacesText.GraphOperationDatabaseViewerTabCreation);

    public static RuntimeGraphOperation DatabaseObjectTabCreation { get; } =
        new("database object tab creation", () => WorkspacesText.GraphOperationDatabaseObjectTabCreation);

    public static RuntimeGraphOperation ContainerShellTabCreation { get; } =
        new("container shell tab creation", () => WorkspacesText.GraphOperationContainerShellTabCreation);

    public static RuntimeGraphOperation KubernetesConnectionTabCreation { get; } =
        new("Kubernetes connection tab creation", () => WorkspacesText.GraphOperationKubernetesConnectionTabCreation);

    public static RuntimeGraphOperation AgentTabCreation { get; } =
        new("agent tab creation", () => WorkspacesText.GraphOperationAgentTabCreation);

    public static RuntimeGraphOperation PanelCreation { get; } =
        new("panel creation", () => WorkspacesText.GraphOperationPanelCreation);

    public static RuntimeGraphOperation PanelSplit { get; } =
        new("panel split", () => WorkspacesText.GraphOperationPanelSplit);

    public static RuntimeGraphOperation PanelPlacement { get; } =
        new("panel placement", () => WorkspacesText.GraphOperationPanelPlacement);

    public static RuntimeGraphOperation PanelRemoval { get; } =
        new("panel removal", () => WorkspacesText.GraphOperationPanelRemoval);

    public static RuntimeGraphOperation PanelAddition { get; } =
        new("panel addition", () => WorkspacesText.GraphOperationPanelAddition);

    public static RuntimeGraphOperation AgentPanelCreation { get; } =
        new("agent panel creation", () => WorkspacesText.GraphOperationAgentPanelCreation);

    public static RuntimeGraphOperation AgentPanelSplit { get; } =
        new("agent panel split", () => WorkspacesText.GraphOperationAgentPanelSplit);

    public static RuntimeGraphOperation AgentPanelReadiness { get; } =
        new("agent panel readiness", () => WorkspacesText.GraphOperationAgentPanelReadiness);

    public static RuntimeGraphOperation BrowserCreation { get; } =
        new("browser creation", () => WorkspacesText.GraphOperationBrowserCreation);

    public static RuntimeGraphOperation BrowserLinkPanelSplit { get; } =
        new("browser link panel split", () => WorkspacesText.GraphOperationBrowserLinkPanelSplit);

    public static RuntimeGraphOperation FilesPanelCreation { get; } =
        new("Files panel creation", () => WorkspacesText.GraphOperationFilesPanelCreation);

    public static RuntimeGraphOperation DatabasePanelCreation { get; } =
        new("Database panel creation", () => WorkspacesText.GraphOperationDatabasePanelCreation);

    public static RuntimeGraphOperation DockerPanelCreation { get; } =
        new("Docker panel creation", () => WorkspacesText.GraphOperationDockerPanelCreation);

    public static RuntimeGraphOperation GitPanelCreation { get; } =
        new("Git panel creation", () => WorkspacesText.GraphOperationGitPanelCreation);

    public static RuntimeGraphOperation KubernetesPodTerminal { get; } =
        new("Kubernetes pod terminal", () => WorkspacesText.GraphOperationKubernetesPodTerminal);

    public static RuntimeGraphOperation BrowserNewTabCreation { get; } =
        new("browser new-tab creation", () => WorkspacesText.GraphOperationBrowserNewTabCreation);

    public static RuntimeGraphOperation SavedScreenTabCreation { get; } =
        new("saved-screen tab creation", () => WorkspacesText.GraphOperationSavedScreenTabCreation);

    public static RuntimeGraphOperation RepositoryTerminalCreation { get; } =
        new("repository terminal creation", () => WorkspacesText.GraphOperationRepositoryTerminalCreation);

    public static RuntimeGraphOperation RepositoryFilesCreation { get; } =
        new("repository files creation", () => WorkspacesText.GraphOperationRepositoryFilesCreation);

    public static RuntimeGraphOperation KubernetesContainerFiles { get; } =
        new("Kubernetes container files", () => WorkspacesText.GraphOperationKubernetesContainerFiles);

    public static RuntimeGraphOperation KubernetesForwardDatabase { get; } =
        new("Kubernetes forward database", () => WorkspacesText.GraphOperationKubernetesForwardDatabase);

    public static RuntimeGraphOperation KubernetesForwardBrowser { get; } =
        new("Kubernetes forward browser", () => WorkspacesText.GraphOperationKubernetesForwardBrowser);

    public static RuntimeGraphOperation KubernetesPanelCreation { get; } =
        new("Kubernetes panel creation", () => WorkspacesText.GraphOperationKubernetesPanelCreation);

    /// <summary>"Statistics panel creation": adding a panel of a type.</summary>
    public static RuntimeGraphOperation NamedPanelCreation(Enum kind, string panelName) =>
        new(
            $"{kind} panel creation",
            () => WorkspacesText.GraphOperationNamedPanelCreation(panelName));

    /// <summary>"Statistics creation": adding a monitor panel.</summary>
    public static RuntimeGraphOperation PanelTypeCreation(Enum kind, string panelName) =>
        new(
            $"{kind} creation",
            () => WorkspacesText.GraphOperationPanelTypeCreation(panelName));

    /// <summary>"Docker connection tab creation": a tab opened on a connection.</summary>
    public static RuntimeGraphOperation ConnectionPanelTabCreation(Enum kind, string panelName) =>
        new(
            $"{kind} connection tab creation",
            () => WorkspacesText.GraphOperationConnectionPanelTabCreation(panelName));

    /// <summary>"Browser tab creation": a tab holding one panel.</summary>
    public static RuntimeGraphOperation SinglePanelTabCreation(Enum kind, string panelName) =>
        new(
            $"{kind} tab creation",
            () => WorkspacesText.GraphOperationSinglePanelTabCreation(panelName));
}
