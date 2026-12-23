namespace Asura.Application;

public enum SecretScopeKind
{
    Global,
    Connection,
    AiProvider,
    McpServer,
    BrowserProfile,
    FileProvider,
    DatabaseConnection,
    NetworkConnection,
    DatabaseRecovery,
    KubernetesConnection,
    WorkspaceChat,
    CredentialStore,
}
