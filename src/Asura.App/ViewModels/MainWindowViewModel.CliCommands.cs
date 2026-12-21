using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Asura.Application;
using Asura.Core;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly ICliAgentChannel? _cliChannel;

    // The channel and UI dispatcher are shared by desktop windows. Resolve the
    // handler only on the UI thread, after any queued tab transfer has committed.
    private static Func<TerminalRuntimePanelViewModel, SessionId, CancellationToken, IReadOnlyDictionary<string, string>>
        CreateCliRegistration(ICliAgentChannel channel, IUiThreadDispatcher dispatcher) =>
        (panel, session, lifetime) => channel.Register(async (args, token) =>
        {
            Task<CliResponse>? operation = null;
            await dispatcher.InvokeAsync(() =>
            {
                operation = panel.CliCommandHandler?.Invoke(panel, session, args, token);
            }, token);
            return operation is null ? CliResponse.Error("invalid_session") : await operation;
        }, lifetime);

    internal void SetCliAccess(CliAgentRow row, bool enabled)
    {
        if (IsCurrentAgent(row) && row.Panel.HasCliChannel && row.Panel.SessionRequest is { } request
            && row.Panel.HasObservedActiveSession && !row.Session.Snapshot.IsExited)
        {
            if (!enabled)
            {
                row.Session.StopAutomaticAccess();
            }

            row.Session.SetParticipant(enabled
                ? new CliParticipant(request.Owner.WorkspaceId, request.SessionId, row.Label)
                : null);
            RefreshCliAgents();
        }
    }

    // A local CLI participant can use the initial capability defaults without
    // a model profile. Never persist a provider or override a configured policy.
    private AgentPolicy? CliPolicy(WorkspaceInstanceId workspaceId) =>
        DefaultAgentPolicySettings.Policy
        ?? (OpenWorkspaces.FirstOrDefault(item => item.Id == workspaceId) is { } workspace
            && Participants(workspace).Any() ? AgentPolicy.Default : null);

    private static CliResponse Answer(JsonNode result) => new(true, result.ToJsonString());

    private static JsonObject TargetPanel(TerminalRuntimePanelViewModel panel) =>
        new() { ["panel_id"] = panel.Id.Value };

    private bool IsParticipant(TerminalRuntimePanelViewModel panel, CliParticipant peer) =>
        !peer.Lifetime.IsCancellationRequested && panel.TerminalActivity.Participant == peer
        && panel.SessionRequest is { } request && request.SessionId == peer.Session
        && request.Owner.WorkspaceId == peer.Workspace && FindAcceptedPanelOwner(panel) == request.Owner
        && panel.HasObservedActiveSession && !panel.TerminalActivity.Snapshot.IsExited;

    private IEnumerable<TerminalRuntimePanelViewModel> Participants(RuntimeWorkspaceViewModel workspace) =>
        workspace.Tabs.SelectMany(tab => tab.Panels).OfType<TerminalRuntimePanelViewModel>()
            .Where(panel => panel.TerminalActivity.Participant is { } peer && IsParticipant(panel, peer));

    private static string PeerStatus(TerminalRuntimePanelViewModel panel) =>
        panel.TerminalActivity.Participant is { AwaitingTurn: true } ? "pending"
            : CliParticipant.Status(panel.TerminalActivity.Snapshot);

    private static JsonObject DescribePeer(TerminalRuntimePanelViewModel panel)
    {
        var peer = panel.TerminalActivity.Participant!;
        return new JsonObject
        {
            ["id"] = peer.Session.Value,
            ["panel_id"] = panel.Id.Value,
            ["name"] = peer.Name,
            ["parent"] = peer.Parent?.Session.Value,
            ["state"] = PeerStatus(panel),
            ["collapsed"] = panel.IsCollapsed,
        };
    }

    internal async Task<CliResponse> HandleCliCommandAsync(TerminalRuntimePanelViewModel panel,
        SessionId session, string[] args, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_shutdownStarted || panel.SessionRequest is not { } request || request.SessionId != session
            || request.Owner != FindAcceptedPanelOwner(panel)
            || OpenWorkspaces.FirstOrDefault(item => item.Id == request.Owner.WorkspaceId) is not { } workspace
            || workspace.IsolationBinding is not null || panel.Connection.ConnectionKind != ConnectionKind.Local)
        {
            return CliResponse.Error("invalid_session");
        }

        var peer = panel.TerminalActivity.Participant;
        if (args is ["whoami"])
        {
            return Answer(new JsonObject
            {
                ["workspace_id"] = workspace.Id.Value,
                ["tab_id"] = request.Owner.TabId.Value,
                ["panel_id"] = panel.Id.Value,
                ["id"] = session.Value,
                ["enabled"] = peer is not null && IsParticipant(panel, peer),
                ["parent"] = peer?.Parent?.Session.Value,
            });
        }

        if (peer is null || !IsParticipant(panel, peer))
        {
            return CliResponse.Error("access_disabled");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _runtimeGraphLifetime.Token, peer.Lifetime);
        var token = linked.Token;
        if (args is ["agent", "inbox"] or ["agent", "history"])
        {
            return Answer(peer.Messages(args[1] is "history"));
        }

        if (args is ["agent", "limits", var workers, var depth])
        {
            if (!int.TryParse(workers, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                || !int.TryParse(depth, NumberStyles.None, CultureInfo.InvariantCulture, out var levels)
                || !peer.Limit(count, levels))
            {
                return CliResponse.Error("invalid_limits");
            }

            return Answer(new JsonObject { ["workers"] = count, ["depth"] = levels });
        }

        if (args is ["agent", "post", var target, var message])
        {
            return ValidMessage(message) && ResolvePeer(workspace, target) is { HasCliChannel: true } recipient
                && recipient != panel && recipient.TerminalActivity.Participant!.Post(peer, "message", message)
                ? Answer(new JsonObject { ["queued"] = true }) : CliResponse.Error("post_unavailable");
        }

        if (args is ["agent", "reply", var reply])
        {
            return peer.Parent is { } parent && ValidMessage(reply)
                && Participants(workspace).Any(item => item.TerminalActivity.Participant == parent)
                && parent.Post(peer, "reply", reply)
                ? Answer(new JsonObject { ["queued"] = true }) : CliResponse.Error("reply_unavailable");
        }

        if (args is ["agents", "list"] or ["agent", "list"])
        {
            var agents = new JsonArray();
            foreach (var item in Participants(workspace))
            {
                agents.Add((JsonNode)DescribePeer(item));
            }

            return Answer(agents);
        }

        if (args is ["agent", "profiles"] or ["agent", "run", ..])
        {
            await CliRegistry.LoadAsync(token);
            token.ThrowIfCancellationRequested();
        }

        if (args is ["agent", "profiles"])
        {
            var profiles = new JsonArray();
            foreach (var agent in CliRegistry.ForConnection(panel.ConnectionId))
            {
                profiles.Add((JsonNode)new JsonObject { ["name"] = agent.Name, ["executable"] = agent.Executable });
            }

            return Answer(profiles);
        }

        if (args is ["agent", "wait", ..])
        {
            return await WaitForAgentsAsync(workspace, panel, peer, args, token);
        }

        if (workspace == RuntimeWorkspace && !HasOverlay && AgentChat is null)
        {
            ActivateWorkspaceAgentChat(workspace.Id);
        }

        if (workspace != RuntimeWorkspace || HasOverlay || !_workspaceAgentChats.TryGetValue(workspace.Id, out var chat)
            || chat.Tools is not { } tools)
        {
            return CliResponse.Error("workspace_unavailable");
        }

        switch (args)
        {
            case ["tools", "list"]:
                return await tools.DescribeAsync(null, token);
            case ["tools", "describe", var name]:
                return await tools.DescribeAsync(name, token);
            case ["tools", "call", var tool, var json]:
                try
                {
                    using var input = JsonDocument.Parse(json);
                    return await tools.InvokeAsync(tool, input.RootElement, token);
                }
                catch (JsonException)
                {
                    return CliResponse.Error("invalid_arguments");
                }
            case ["panels", "check", var phase, .. var selectors]:
                return await CliPanelCheck.RunAsync(tools, phase, selectors,
                    () => workspace == RuntimeWorkspace && !HasOverlay && IsParticipant(panel, peer)
                        && _workspaceAgentChats.TryGetValue(workspace.Id, out var live) && live.Tools == tools,
                    _timeProvider, token);
            case ["panels", "list"]:
                return await InvokeCliToolAsync(tools, BuiltInAgentTools.PanelList, [], token);
            case ["agent", "run", ..]:
                return await StartWorkerAsync(workspace, panel, peer, tools, args, token);
            case ["agent", "send", _, _]:
            case ["agent", "show" or "stop" or "read", _]:
                return await ActOnPeerAsync(workspace, panel, peer, tools, args, token);
            default:
                return CliResponse.Error("invalid_command");
        }
    }

    private static bool ValidMessage(string text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 1600
        && !text.Any(c => char.IsControl(c) && c is not ('\n' or '\t' or '\r'));

    private static async Task<CliResponse> InvokeCliToolAsync(
        ICliWorkspaceTools tools, string name, JsonObject arguments, CancellationToken token, CliTerminalDelivery? delivery = null)
    {
        token.ThrowIfCancellationRequested();
        using var document = JsonDocument.Parse(arguments.ToJsonString());
        return await tools.InvokeAsync(name, document.RootElement, token, delivery);
    }

    private TerminalRuntimePanelViewModel? ResolvePeer(RuntimeWorkspaceViewModel workspace, string address)
    {
        var candidates = Participants(workspace).Where(item =>
            string.Equals(item.SessionRequest?.SessionId.Value, address, StringComparison.Ordinal)
            || string.Equals(item.TerminalActivity.Participant?.Name, address, StringComparison.Ordinal)).Take(2).ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }

    private async Task<CliResponse> WaitForAgentsAsync(RuntimeWorkspaceViewModel workspace,
        TerminalRuntimePanelViewModel caller, CliParticipant peer, string[] args, CancellationToken token)
    {
        var children = args is ["agent", "wait", "--children", "any" or "all"];
        var target = args is ["agent", "wait", var address] ? ResolvePeer(workspace, address) : null;
        if (!children && (target is null || target == caller))
        {
            return CliResponse.Error("unknown_target");
        }

        var original = target?.TerminalActivity.Participant;
        var start = _timeProvider.GetTimestamp();
        while (IsParticipant(caller, peer))
        {
            token.ThrowIfCancellationRequested();
            if (peer.HasMessages(original) && !(children && args[^1] is "all"))
            {
                return Answer(new JsonObject { ["messages"] = peer.Messages(false, original) });
            }

            if (target is not null && !IsParticipant(target, original!))
            {
                return CliResponse.Error("target_changed");
            }

            var workers = target is null
                ? Participants(workspace).Where(item => item.TerminalActivity.Participant?.Parent == peer).ToArray()
                : [target];
            var states = workers.Select(PeerStatus).ToArray();
            if (!states.Any(state => state is "working" or "unknown" or "pending")
                || states.Contains("blocked", StringComparer.Ordinal)
                || (children && args[^1] is "any" && states.Any(state => state is "done" or "error" or "idle")))
            {
                var agents = new JsonArray();
                foreach (var worker in workers)
                {
                    agents.Add((JsonNode)DescribePeer(worker));
                }

                return Answer(new JsonObject { ["agents"] = agents, ["messages"] = peer.Messages(false, original) });
            }

            if (_timeProvider.GetElapsedTime(start) > TimeSpan.FromSeconds(90))
            {
                return CliResponse.Error("wait_timeout");
            }

            await Task.WhenAny(peer.Changed, Task.Delay(200, token));
        }

        return CliResponse.Error("invalid_session");
    }
}
