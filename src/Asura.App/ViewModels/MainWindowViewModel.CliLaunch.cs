using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    internal async Task<bool> LaunchCliAgentAsync(
        LauncherConnectionViewModel? target,
        string executable,
        string arguments,
        string directory,
        bool split,
        CliAgentProfile? profile = null,
        CancellationToken cancellationToken = default)
    {
        if (RuntimeWorkspace is not { ActiveTab: { } tab } workspace
            || target is not { CanOpen: true }
            || target.Family != SavedConnectionFamily.Terminal
            || !Connections.Contains(target)
            || FindConnection(target.Id) is not { } connection
            || WorkspaceRuntimeServicesFor(workspace.Id)?.Backends.CommandExecutor is not { } executor)
        {
            SetError(ShellText.MainConnectionUnavailableOnPlatform);
            return false;
        }

        if (HasOverlay || !TryAgentLaunchCommand(workspace, connection, executable, arguments, out var command)
            || directory.Any(char.IsControl))
        {
            SetError(ShellText.CliInvalid);
            return false;
        }

        if (profile is not null && (profile.Connection != target.Id
            || !string.Equals(profile.Executable, executable, StringComparison.Ordinal)
            || !string.Equals(profile.Arguments, arguments, StringComparison.Ordinal)
            || !string.Equals(profile.Directory, directory, StringComparison.Ordinal)
            || !CliRegistry.ForConnection(target.Id).Any(item => item.Profile == profile)))
        {
            return false;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _runtimeGraphLifetime.Token);
        var token = linked.Token;
        var windows = IsLocalWindowsShell(workspace, connection);
        // Ask the target runtime, including its isolation and connection
        // adapters. Never probe a remote executable against the host PATH.
        var probe = windows
            ? new ConnectionCommand(connection, "where.exe", [executable], TimeSpan.FromSeconds(10), 4096)
            : new ConnectionCommand(connection, "sh", ["-lc", "command -v \"$1\"", "sh", executable],
                TimeSpan.FromSeconds(10), 4096);
        var availability = await executor.ExecuteAsync(probe, token);
        token.ThrowIfCancellationRequested();
        if (availability is not { Outcome: ConnectionCommandOutcome.Exited, ExitCode: 0 })
        {
            SetError(ShellText.CliInvalid);
            return false;
        }

        if (!ReferenceEquals(workspace, RuntimeWorkspace) || !ReferenceEquals(tab, workspace.ActiveTab)
            || !Connections.Contains(target) || HasOverlay
            || (profile is not null && !CliRegistry.ForConnection(target.Id).Any(item => item.Profile == profile)))
        {
            return false;
        }

        var title = profile?.Name ?? CliRegistry.Recognize(executable, target.Id) ?? executable;
        var startup = new PanelStartupBehavior(directory, [command],
            StartupCommandDeliveryFailurePolicy.StopAfterFirstDeliveryFailure);
        TerminalRuntimePanelViewModel CreateAgent(TabInstanceId id)
        {
            var panel = CreateTerminalPanel(workspace.Id, id, connection, title, startup);
            panel.IncludeAgentOnLaunch(executable);
            return panel;
        }

        if (!split)
        {
            return await AppendRuntimeTabAsync(
                workspace,
                runtime =>
                {
                    var created = new RuntimeTabViewModel(
                        TabInstanceId.New(), title, CommonText.Connection, agentPolicy: runtime.AgentPolicy);
                    AddPanelOrDispose(created, CreateAgent(created.Id));
                    return created;
                },
                RuntimeGraphOperation.TabCreation,
                token);
        }

        var agent = CreateAgent(tab.Id);
        return await AddRuntimePanelUnderReceiptAsync(workspace, tab, agent, RuntimeGraphOperation.PanelSplit,
            () =>
            {
                tab.SplitActivePanel(agent, PanelSplitOrientation.LeftRight);
                StartTrackingRecovery(agent);
                TrackRecentSession(agent);
            }, token);
    }

    private bool TryAgentLaunchCommand(RuntimeWorkspaceViewModel workspace, ConnectionProfile connection,
        string executable, string arguments, out string command)
    {
        if (!TryCliCommand(executable, arguments, out command))
        {
            return false;
        }

        if (_cliChannel is null || workspace.IsolationBinding is not null || WorkspaceUsesIsolation(workspace.Id)
            || connection.Endpoint is not ConnectionEndpoint.Local local)
        {
            return true;
        }

        // The only expansions in this command are fixed references to
        // Asura's per-terminal configuration. Keep profile arguments literal.
        string Variable(string name) => !OperatingSystem.IsWindows() ? $"\"${name}\""
            : IsPowerShell(local.ShellPath) ? $"\"$env:{name}\"" : $"\"%{name}_CMD%\"";
        var flags = executable switch
        {
            "codex" => $" -c {Variable("ASURA_CODEX_MCP")}",
            "claude" => $" --mcp-config={Variable("ASURA_CLAUDE_MCP")}",
            _ => string.Empty,
        };
        command = command.Insert(executable.Length, flags);
        return true;
    }

    private static bool IsPowerShell(string? path) =>
        Path.GetFileNameWithoutExtension(path)?.ToUpperInvariant() is "PWSH" or "POWERSHELL";

    // Dispatch through the existing one-shot audited startup batch. Restrict
    // tokens to a portable shell-safe alphabet. The UI takes one argument per
    // line and quotes embedded spaces, never a shell expression.
    internal static bool TryCliCommand(string executable, string arguments, out string command)
    {
        command = string.Empty;
        if (executable.Length is 0 or > 128 || !char.IsAsciiLetterOrDigit(executable[0])
            || executable.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.'))
            || arguments.Length > 4096)
        {
            return false;
        }

        var tokens = new List<string> { executable };
        foreach (var argument in arguments.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (argument.Any(c => !char.IsLetterOrDigit(c) && !" -_./:=+,@".Contains(c, StringComparison.Ordinal)))
            {
                return false;
            }

            tokens.Add($"\"{argument}\"");
        }

        command = string.Join(' ', tokens);
        return true;
    }
}
