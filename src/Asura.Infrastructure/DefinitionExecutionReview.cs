using System.Text;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Infrastructure;

/// <summary>Describes executable and connection authority before an import becomes trusted local state.</summary>
internal static class DefinitionExecutionReview
{
    public static IReadOnlyList<DefinitionExecutionReviewItem> Build(
        IEnumerable<object> imported,
        IReadOnlyDictionary<DefinitionKey, object> available)
    {
        var result = new List<DefinitionExecutionReviewItem>();
        var visited = new HashSet<DefinitionKey>();
        foreach (var definition in imported)
        {
            Visit(definition);
        }
        return result.AsReadOnly();

        void Reference(DefinitionKey key)
        {
            if (available.TryGetValue(key, out var definition))
            {
                Visit(definition);
            }
        }

        void Visit(object definition)
        {
            if (definition is not IDurableDefinition durable || !visited.Add(durable.Key))
            {
                return;
            }

            switch (definition)
            {
                case ConnectionProfile connection:
                    {
                        var details = new StringBuilder();
                        details.AppendLine(ShellText.DefinitionReviewConnectionLine(connection.Id.Value));
                        details.AppendLine(ShellText.DefinitionReviewEndpointLine(DescribeEndpoint(connection.Endpoint), DescribeAuthentication(connection.Authentication)));
                        if (connection.Startup.Command is { } command)
                        {
                            details.AppendLine(ShellText.DefinitionReviewRunsLine(command));
                        }
                        foreach (var variable in connection.Startup.Environment)
                        {
                            details.AppendLine(ShellText.DefinitionReviewEnvironmentLine(variable.Name, variable.Value.ToString()));
                        }
                        result.Add(new(ShellText.DefinitionReviewConnectionHeading(connection.Name), details.ToString()));
                        if (connection.HostConnectionId is { } host)
                        {
                            Reference(new(ConnectionProfile.Kind, host.Value));
                        }
                    }
                    break;
                case KubernetesConnectionProfile kubernetes:
                    result.Add(new(ShellText.DefinitionReviewKubernetesHeading(kubernetes.Name),
                        ShellText.DefinitionReviewKubernetesDetails(
                            kubernetes.ContextName,
                            kubernetes.KubeconfigPath ?? ShellText.DefinitionReviewKubernetesManagedConfiguration)));
                    if (kubernetes.TunnelConnectionId is { } kubernetesTunnel)
                    {
                        Reference(new(ConnectionProfile.Kind, kubernetesTunnel.Value));
                    }
                    break;
                case ScreenDefinition screen:
                    Panels(screen.Name, screen.Panels);
                    break;
                case WorkspaceDefinition workspace:
                    if (workspace.IsIsolated)
                    {
                        var details = new StringBuilder();
                        details.AppendLine(ShellText.DefinitionReviewGuestImageLine(workspace.IsolationImageReference ?? WorkspaceIsolationImages.Default));
                        details.AppendLine(ShellText.DefinitionReviewBootsImage);
                        foreach (var mount in workspace.IsolationMounts)
                        {
                            details.AppendLine(mount.IsReadOnly
                                ? ShellText.DefinitionReviewMountReadOnly(mount.HostPath, mount.GuestPath)
                                : ShellText.DefinitionReviewMountWritable(mount.HostPath, mount.GuestPath));
                        }
                        result.Add(new(ShellText.DefinitionReviewIsolatedHeading(workspace.Name), details.ToString()));
                    }
                    foreach (var entry in workspace.Entries)
                    {
                        switch (entry)
                        {
                            case WorkspaceEntry.Tab tab:
                                Panels($"{workspace.Name} / {tab.Name}", tab.Panels);
                                break;
                            case WorkspaceEntry.ConnectionReference connection:
                                Reference(new(ConnectionProfile.Kind, connection.ConnectionId.Value));
                                break;
                            case WorkspaceEntry.ScreenReference screen:
                                Reference(new(ScreenDefinition.Kind, screen.ScreenId.Value));
                                break;
                        }
                    }
                    break;
                case DatabaseConnectionProfile database:
                    var databaseDetails = new StringBuilder();
                    databaseDetails.AppendLine(ShellText.DefinitionReviewDriverLine(database.DriverId));
                    databaseDetails.AppendLine(ShellText.DefinitionReviewTargetLine(database.ConnectionString));
                    databaseDetails.AppendLine(ShellText.DefinitionReviewDatabaseConnects);
                    if (database.PasswordSecret is { } secret)
                    {
                        databaseDetails.AppendLine(ShellText.DefinitionReviewCredentialLine(secret.Value));
                    }
                    if (database.TunnelConnectionId is { } tunnel)
                    {
                        databaseDetails.AppendLine(ShellText.DefinitionReviewSshRouteLine(tunnel.Value));
                        if (available.GetValueOrDefault(new(ConnectionProfile.Kind, tunnel.Value)) is ConnectionProfile route)
                        {
                            databaseDetails.AppendLine(ShellText.DefinitionReviewSshEndpointLine(DescribeEndpoint(route.Endpoint), DescribeAuthentication(route.Authentication)));
                        }
                    }
                    if (database.InlineTunnel is { } inline)
                    {
                        databaseDetails.AppendLine(ShellText.DefinitionReviewInlineSshEndpointLine(DescribeEndpoint(inline.Endpoint), DescribeAuthentication(inline.Authentication)));
                    }
                    result.Add(new(ShellText.DefinitionReviewDatabaseHeading(database.Name), databaseDetails.ToString()));
                    break;
            }
        }

        void Panels(string owner, IReadOnlyList<ScreenPanelDefinition> panels)
        {
            foreach (var panel in panels)
            {
                if (panel.Startup.Commands.Count > 0)
                {
                    result.Add(new(ShellText.DefinitionReviewPanelStartupHeading(owner, panel.Title ?? string.Empty),
                        ShellText.DefinitionReviewPanelStartupDetails(
                            panel.Id.Value,
                            panel.ConnectionId?.Value ?? ShellText.DefinitionReviewLocalConnection,
                            string.Join('\n', panel.Startup.Commands))));
                }
                if (panel.KubernetesTarget is { } kubernetes)
                {
                    Reference(new(KubernetesConnectionProfile.Kind, kubernetes.ProfileId.Value));
                }
                if (panel.ConnectionId is { } connection)
                {
                    Reference(new(ConnectionProfile.Kind, connection.Value));
                }
                if (panel.Kind == ScreenPanelKind.Browser && panel.Startup.Location is { } address)
                {
                    result.Add(new(ShellText.DefinitionReviewBrowserStartupHeading(owner, panel.Title ?? string.Empty),
                        ShellText.DefinitionReviewBrowserStartupDetails(
                            panel.Id.Value,
                            panel.ConnectionId?.Value ?? ShellText.DefinitionReviewLocalConnection,
                            address)));
                }
                if (panel.Kind == ScreenPanelKind.DatabaseViewer && panel.Startup.Location is { } target)
                {
                    if (target.StartsWith("saved:", StringComparison.Ordinal))
                    {
                        Reference(new(DatabaseConnectionProfile.Kind, target["saved:".Length..]));
                    }
                    else if (string.Equals(target, DatabaseRecoveryToken.ReconnectTarget, StringComparison.Ordinal))
                    {
                        result.Add(new(ShellText.DefinitionReviewDatabaseReconnectHeading(owner, panel.Title ?? string.Empty),
                            ShellText.DefinitionReviewDatabaseReconnectDetails));
                    }
                    else
                    {
                        result.Add(new(ShellText.DefinitionReviewDatabaseAutoConnectHeading(owner, panel.Title ?? string.Empty),
                            ShellText.DefinitionReviewDatabaseAutoConnectDetails(target)));
                    }
                }
            }
        }
    }

    private static string DescribeAuthentication(ConnectionAuthentication authentication) => authentication switch
    {
        ConnectionAuthentication.None => ShellText.DefinitionReviewAuthenticationNone,
        ConnectionAuthentication.SshAgent => ShellText.DefinitionReviewAuthenticationAgent,
        ConnectionAuthentication.Password password => ShellText.DefinitionReviewAuthenticationPassword(password.PasswordSecret.Value),
        ConnectionAuthentication.PrivateKey key => ShellText.DefinitionReviewAuthenticationKey(key.PrivateKeySecret.Value),
        _ => ShellText.DefinitionReviewAuthenticationUnknown,
    };

    private static string DescribeEndpoint(ConnectionEndpoint endpoint) => endpoint switch
    {
        ConnectionEndpoint.Local local => ShellText.DefinitionReviewEndpointLocal(local.ShellPath ?? ShellText.DefinitionReviewSystemDefaultShell),
        ConnectionEndpoint.Ssh ssh => $"SSH {ssh.Username}@{ssh.Host}:{ssh.Port}",
        ConnectionEndpoint.Docker docker => $"Docker {docker.Context}/{docker.Container}",
        ConnectionEndpoint.Wsl wsl => $"WSL {wsl.Distribution}/{wsl.Username}",
        _ => endpoint.Kind.ToString(),
    };
}
