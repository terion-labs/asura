using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

internal sealed record CliAgentChoice(CliAgentDefinition Agent, bool Installed, string Hint)
{
    internal static IReadOnlyList<CliAgentChoice> Filter(
        IEnumerable<CliAgentDefinition> definitions, IReadOnlySet<string>? available, string search)
    {
        var query = search.Trim();
        var result = new List<CliAgentChoice>();
        var missing = new List<CliAgentChoice>();
        foreach (var agent in definitions.Where(item => item.Contains(query)))
        {
            if (available?.Contains(agent.Executable) == true)
            {
                var hint = result.Count < 9 ? (result.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
                result.Add(new(agent, true, hint));
            }
            else if (agent.Profile is not null || (available is not null && (query.Length > 0 || missing.Count < 2)))
            {
                missing.Add(new(agent, false, available is null ? CommonText.Unknown : ShellText.CliMissing));
            }
        }

        result.AddRange(missing);
        return result;
    }
}

public sealed partial class MainWindowViewModel
{
    private readonly Dictionary<(WorkspaceInstanceId, ConnectionId, long), IReadOnlySet<string>> _cliAvailability = [];

    internal IReadOnlySet<string>? CachedCliAgents(LauncherConnectionViewModel target) =>
        RuntimeWorkspace is { } workspace ? _cliAvailability.GetValueOrDefault((workspace.Id, target.Id, target.Revision)) : null;

    internal async Task<IReadOnlySet<string>?> DiscoverCliAgentsAsync(
        LauncherConnectionViewModel target, CancellationToken cancellationToken)
    {
        if (RuntimeWorkspace is not { } workspace || !target.CanOpen || !Connections.Contains(target)
            || target.Family != SavedConnectionFamily.Terminal || FindConnection(target.Id) is not { } connection
            || WorkspaceRuntimeServicesFor(workspace.Id)?.Backends.CommandExecutor is not { } executor)
        {
            return null;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _runtimeGraphLifetime.Token);
        var names = CliRegistry.ForConnection(target.Id).Select(agent => agent.Executable)
            .Distinct(StringComparer.Ordinal).ToArray();
        var windows = IsLocalWindowsShell(workspace, connection);
        var probe = CliDiscoveryCommand(connection, names, windows);
        var result = await executor.ExecuteAsync(probe, linked.Token);
        linked.Token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(RuntimeWorkspace, workspace) || !Connections.Contains(target)
            || result.Outcome != ConnectionCommandOutcome.Exited || result.OutputTruncated
            || !(result.ExitCode == 0 || (windows && result.ExitCode == 1)))
        {
            return null;
        }

        var available = ParseCliDiscovery(names, result.StandardOutput, windows);
        if (_cliAvailability.Count >= 32)
        {
            _cliAvailability.Clear();
        }

        _cliAvailability[(workspace.Id, target.Id, target.Revision)] = available;
        return available;
    }

    private static bool IsLocalWindowsShell(RuntimeWorkspaceViewModel workspace, ConnectionProfile connection) =>
        OperatingSystem.IsWindows() && connection.ConnectionKind == ConnectionKind.Local && workspace.IsolationBinding is null;

    // One round trip. Only executable names cross the connection. A detected program
    // never runs during discovery, and no target output becomes a launch command.
    internal static ConnectionCommand CliDiscoveryCommand(ConnectionProfile connection, string[] names, bool windows)
    {
        const string check = "for name do if command -v \"$name\" >/dev/null 2>&1; then printf '%s\\n' \"$name\"; fi; done";
        return windows
            ? new ConnectionCommand(connection, "where.exe", names, TimeSpan.FromSeconds(10), 65536)
            : new ConnectionCommand(connection, "sh", ["-lc", check, "sh", .. names], TimeSpan.FromSeconds(10), 65536);
    }

    internal static IReadOnlySet<string> ParseCliDiscovery(string[] names, string output, bool windows)
    {
        var comparer = windows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var available = new HashSet<string>(comparer);
        foreach (var line in output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = windows ? line[(line.LastIndexOf('\\') + 1)..] : line;
            if (names.Contains(name, comparer))
            {
                available.Add(name);
            }

            if (windows && name.LastIndexOf('.') is > 0 and var dot && names.Contains(name[..dot], comparer))
            {
                available.Add(name[..dot]);
            }
        }

        return available;
    }
}
