using System.Text.Json.Nodes;
using Asura.Application;
using Asura.Core;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    internal sealed record WorkerOptions(string Profile, string? Name, string? Task, string? Split,
        bool Background, string? Connection)
    {
        internal static WorkerOptions? Parse(string[] args)
        {
            if (args.Length < 3 || string.IsNullOrWhiteSpace(args[2]))
            {
                return null;
            }

            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 3; i < args.Length; i++)
            {
                var key = args[i];
                if (key is "--background")
                {
                    if (!options.TryAdd(key, "right"))
                    {
                        return null;
                    }
                }
                else if (key is not ("--name" or "--task" or "--role" or "--split" or "--connection")
                    || ++i >= args.Length || !options.TryAdd(key, args[i]))
                {
                    return null;
                }
            }

            var name = options.GetValueOrDefault("--name");
            var task = options.GetValueOrDefault("--task");
            if (options.TryGetValue("--role", out var role))
            {
                task = task is null ? role : $"{role}\n{task}";
            }

            var split = options.GetValueOrDefault("--split");
            if ((name is not null && (name.Length is 0 or > 48
                    || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))))
                || (task is not null && !ValidMessage(task))
                || split is not (null or "right" or "down"))
            {
                return null;
            }

            var background = options.ContainsKey("--background");
            return new(args[2], name, task, split ?? (background ? "right" : null),
                background, options.GetValueOrDefault("--connection"));
        }
    }

    // A newly attached PTY can be stable and still blank. Prompt metadata
    // also supports shells configured with a deliberately empty prompt.
    private static bool HasShellOutput(JsonNode? screen) =>
        !string.IsNullOrWhiteSpace(screen?["text"]?.GetValue<string>())
        || (screen?["shell_integration_events"] is JsonArray events
            && events.Any(item => item?["kind"]?.GetValue<string>() is "prompt_started" or "command_input_started"));

    private async Task<CliResponse> StartWorkerAsync(RuntimeWorkspaceViewModel workspace,
        TerminalRuntimePanelViewModel caller, CliParticipant peer, ICliWorkspaceTools tools,
        string[] args, CancellationToken token)
    {
        if (WorkerOptions.Parse(args) is not { } options
            || !_agentWorkspaceLayoutPorts.TryGetValue(workspace.Id, out var port))
        {
            return CliResponse.Error("invalid_launch");
        }

        if (peer.Depth >= peer.Root.MaxDepth || peer.Root.PendingStarts != 0
            || Participants(workspace).Count(item => item.TerminalActivity.Participant?.Root == peer.Root) > peer.Root.MaxWorkers)
        {
            return CliResponse.Error("worker_limit");
        }

        if (options.Name is { } name && Participants(workspace)
            .Any(item => string.Equals(item.TerminalActivity.Participant?.Name, name, StringComparison.Ordinal)))
        {
            return CliResponse.Error("name_in_use");
        }

        var reference = options.Connection ?? port.ListConnections().FirstOrDefault(option =>
            port.TryResolve(option.Reference, out var candidate)
            && candidate.Selection is PanelConnectionOptionViewModel.Target.Connection local
            && local.Id == caller.ConnectionId)?.Reference;
        if (reference is null || !port.TryResolve(reference, out var destination)
            || destination.Selection is not PanelConnectionOptionViewModel.Target.Connection target
            || !destination.Supports(PanelKind.Terminal))
        {
            return CliResponse.Error("connection_unavailable");
        }

        var agent = CliRegistry.ForConnection(target.Id).FirstOrDefault(item =>
            string.Equals(item.Name, options.Profile, StringComparison.OrdinalIgnoreCase))
            ?? CliAgentRegistry.FindBuiltIn(options.Profile);
        if (agent is null || FindConnection(target.Id) is not { } connection
            || !TryAgentLaunchCommand(workspace, connection, agent.Executable, agent.LaunchArguments(target.Id), out var command))
        {
            return CliResponse.Error("unknown_profile");
        }

        if (agent.Profile?.Directory is { Length: > 0 } directory)
        {
            if (!directory.StartsWith('/') || directory.Any(c => !char.IsLetterOrDigit(c) && !" /._-".Contains(c, StringComparison.Ordinal))
                || (OperatingSystem.IsWindows() && target.Id == caller.ConnectionId))
            {
                return CliResponse.Error("unsupported_directory");
            }

            command = $"cd \"{directory}\" && {command}";
        }

        if (command.Length > 2048)
        {
            return CliResponse.Error("command_too_long");
        }

        peer.Root.PendingStarts++;
        try
        {
            var create = new JsonObject { ["kind"] = "terminal", ["connection_ref"] = reference };
            if (options.Split is not null)
            {
                create["panel_id"] = caller.Id.Value;
                create["orientation"] = options.Split is "down" ? "top_bottom" : "left_right";
            }

            var created = await InvokeCliToolAsync(tools,
                options.Split is null ? BuiltInAgentTools.TabCreate : BuiltInAgentTools.PanelSplit, create, token);
            if (!created.Success)
            {
                return created;
            }

            var receipt = JsonNode.Parse(created.Json);
            var panelId = receipt?["panel_id"]?.GetValue<string>();
            var worker = workspace.Tabs.SelectMany(tab => tab.Panels).OfType<TerminalRuntimePanelViewModel>()
                .SingleOrDefault(item => string.Equals(item.Id.Value, panelId, StringComparison.Ordinal));
            if (worker?.SessionRequest is not { } request || request.Owner != FindAcceptedPanelOwner(worker)
                || worker.ConnectionId != target.Id || !worker.HasObservedActiveSession
                || !IsParticipant(caller, peer) || workspace != RuntimeWorkspace
                || receipt?["panel_ready"]?.GetValue<bool>() != true)
            {
                return CliResponse.Error("panel_not_ready");
            }

            var activity = worker.TerminalActivity;
            // Status can arrive before the command receipt binds the child.
            activity.StopAutomaticAccess();
            var promptRevision = activity.Snapshot.PromptRevision;
            // The PTY may be attached before the shell has finished startup.
            // Let its first output settle before binding a one-use approval.
            var wait = TargetPanel(worker);
            wait["stable_for_ms"] = 1500;
            wait["timeout_ms"] = 10000;
            for (var attempt = 0; ; attempt++)
            {
                var ready = await InvokeCliToolAsync(tools, BuiltInAgentTools.TerminalWait, wait, token);
                if (!ready.Success)
                {
                    return ready;
                }

                var screen = JsonNode.Parse(ready.Json);
                if (screen?["wait_outcome"]?.GetValue<string>() is not "stable"
                    || worker.SessionRequest != request || activity.Snapshot.PromptRevision != promptRevision
                    || activity.Participant is not null || !IsParticipant(caller, peer) || RuntimeWorkspace != workspace)
                {
                    return CliResponse.Error("panel_not_ready");
                }

                if (HasShellOutput(screen))
                {
                    break;
                }

                if (attempt >= 3)
                {
                    return CliResponse.Error("panel_not_ready");
                }
            }

            var launched = await SubmitToTerminalAsync(tools, worker, command, shell: true, token);
            if (!launched.Success || worker.TerminalActivity != activity || !IsParticipant(caller, peer)
                || activity.Snapshot.PromptRevision != promptRevision || activity.Snapshot.IsExited
                || worker.SessionRequest != request || activity.Participant is not null)
            {
                return launched.Success ? CliResponse.Error("target_changed") : launched;
            }

            var label = options.Name ?? agent.Name;
            var child = new CliParticipant(workspace.Id, request.SessionId, label, peer);
            activity.SetParticipant(child);
            activity.Name = label;
            worker.IncludeAgentOnLaunch(agent.Executable);
            RefreshCliAgents();

            var background = false;
            if (options.Background && workspace == RuntimeWorkspace && ActivePanel == worker)
            {
                var focused = await InvokeCliToolAsync(tools, BuiltInAgentTools.PanelFocus, TargetPanel(caller), token);
                if (focused.Success && IsParticipant(worker, child) && ActivePanel == caller)
                {
                    background = workspace.Tabs.First(tab => tab.Panels.Contains(worker)).CollapsePanel(worker.Id);
                }
            }

            var task = options.Task;
            var result = new JsonObject
            {
                ["id"] = child.Session.Value,
                ["panel_id"] = worker.Id.Value,
                ["name"] = label,
                ["collapsed"] = background,
            };
            if (task is null)
            {
                return Answer(result);
            }

            var submitted = await DeliverAsync(tools, worker, child, peer, task, token);
            result["task_sent"] = submitted.Success;
            if (!submitted.Success)
            {
                result["failure"] = JsonNode.Parse(submitted.Json);
            }

            return new(submitted.Success, result.ToJsonString());
        }
        finally
        {
            peer.Root.PendingStarts--;
        }
    }

    private async Task<CliResponse> ActOnPeerAsync(RuntimeWorkspaceViewModel workspace,
        TerminalRuntimePanelViewModel caller, CliParticipant peer, ICliWorkspaceTools tools,
        string[] args, CancellationToken token)
    {
        if (ResolvePeer(workspace, args[2]) is not { } target || target == caller
            || target.TerminalActivity.Participant is not { } receiver)
        {
            return CliResponse.Error("unknown_target");
        }

        if (args[1] is "send")
        {
            return await DeliverAsync(tools, target, receiver, peer, args[3], token);
        }

        if (args[1] is "stop" && receiver.Parent != peer)
        {
            return CliResponse.Error("not_your_worker");
        }

        var tool = args[1] switch
        {
            "read" => BuiltInAgentTools.TerminalReadScreen,
            "stop" => BuiltInAgentTools.PanelClose,
            _ => BuiltInAgentTools.PanelFocus,
        };
        var answer = await InvokeCliToolAsync(tools, tool, TargetPanel(target), token);
        if (answer.Success && args[1] is "show" && IsParticipant(target, receiver) && target.IsCollapsed)
        {
            workspace.Tabs.First(tab => tab.Panels.Contains(target)).RestorePanel(target.Id);
        }

        return answer;
    }

    private async Task<CliResponse> DeliverAsync(ICliWorkspaceTools tools, TerminalRuntimePanelViewModel target,
        CliParticipant receiver, CliParticipant sender, string text, CancellationToken token)
    {
        if (!ValidMessage(text))
        {
            return CliResponse.Error("invalid_message");
        }

        var start = _timeProvider.GetTimestamp();
        while (IsParticipant(target, receiver))
        {
            token.ThrowIfCancellationRequested();
            var state = PeerStatus(target);
            if (state is "blocked" or "error" or "paused" or "pending")
            {
                return CliResponse.Error("agent_unavailable");
            }

            if (state is "idle" or "done")
            {
                var message = new JsonObject
                {
                    ["type"] = "asura.agent.message.v1",
                    ["from"] = sender.Session.Value,
                    ["message"] = text,
                };
                var prompt = message.ToJsonString().Replace("$", @"\u0024", StringComparison.Ordinal);
                if (prompt.Length > 2048)
                {
                    return CliResponse.Error("message_too_long");
                }

                var revision = target.TerminalActivity.Snapshot.Revision;
                var result = await SubmitToTerminalAsync(tools, target, prompt, shell: false, token);
                if (result.Success && IsParticipant(target, receiver))
                {
                    receiver.AwaitingTurn = target.TerminalActivity.Snapshot.Revision == revision;
                    receiver.Remember(sender, "prompt", text);
                }

                return result;
            }

            if (_timeProvider.GetElapsedTime(start) > TimeSpan.FromSeconds(30))
            {
                return CliResponse.Error("agent_not_ready");
            }

            await Task.Delay(150, token);
        }

        return CliResponse.Error("target_changed");
    }

    private static async Task<CliResponse> SubmitToTerminalAsync(ICliWorkspaceTools tools,
        TerminalRuntimePanelViewModel target, string text, bool shell, CancellationToken token)
    {
        if (target.SessionRequest is not { } request)
        {
            return CliResponse.Error("target_changed");
        }

        var dispatched = 0;
        var handoff = new CliTerminalDelivery(request.SessionId, () => Interlocked.Exchange(ref dispatched, 1));
        var session = target.TerminalActivity;
        var participant = session.Participant;
        var prompt = session.Snapshot.PromptRevision;
        using var delivery = CancellationTokenSource.CreateLinkedTokenSource(token);

        // An approval card can stay open while a program exits or opens a dialog.
        // Status may veto an already governed delivery, never grant one.
        void Guard()
        {
            // The first output from a successful submit may arrive before
            // the host returns its receipt. Only veto a pending submission.
            if (Volatile.Read(ref dispatched) != 0)
            {
                return;
            }

            var snapshot = session.Snapshot;
            if (target.TerminalActivity != session || snapshot.IsExited || session.Participant != participant
                || snapshot.PromptRevision != prompt || (shell
                    ? snapshot.Records.Any(item => item.IsLive && (item.Source == TerminalActivitySource.Program
                        || item.State is TerminalActivityState.Blocked or TerminalActivityState.Working))
                    : CliParticipant.Status(snapshot) is not ("idle" or "done")))
            {
                delivery.Cancel();
            }
        }

        session.Changed += Guard;
        try
        {
            Guard();
            var input = TargetPanel(target);
            input["text"] = text;
            return await InvokeCliToolAsync(tools, BuiltInAgentTools.TerminalSubmitText, input, delivery.Token, handoff);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return CliResponse.Error("delivery_unconfirmed");
        }
        finally
        {
            session.Changed -= Guard;
        }
    }
}
