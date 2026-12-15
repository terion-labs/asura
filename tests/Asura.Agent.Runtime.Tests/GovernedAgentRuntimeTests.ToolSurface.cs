using System.Text.Json;
using Asura.Agent;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime.Tests;

public sealed partial class GovernedAgentRuntimeTests
{
    [Fact]
    public async Task A_provider_is_shown_readable_tools_and_a_prompt_that_names_them()
    {
        var provider = ProviderRound.ReadThenAnswer();
        await using var fixture = new RuntimeFixture(provider);
        fixture.Terminal.Results.Enqueue(
            new AgentTerminalActionResult.Screen(
                fixture.Context.Screen("ready", contentRevision: 7)));

        Assert.True((await fixture.Runtime.SendAsync(
            fixture.Prompt("Inspect the terminal."),
            CancellationToken.None)).IsSuccess);

        var first = provider.Requests.First();
        Assert.NotEmpty(first.Tools);
        Assert.All(
            first.Tools,
            tool =>
            {
                Assert.Equal(tool.Name, tool.ProviderName);
                Assert.DoesNotContain('.', tool.Name);
                Assert.False(tool.Name.StartsWith("tool_", StringComparison.Ordinal));
            });
        Assert.Contains(first.Tools, tool => tool.Name == "terminal_read_screen");
        Assert.Contains(first.InternalTools(), tool => tool.Name == BuiltInAgentTools.TerminalReadScreen);

        var systemPrompt = Assert.Single(
            first.Messages,
            message => message.Role == AgentMessageRole.System).Content;
        Assert.Contains("agent_run_sequence", systemPrompt, StringComparison.Ordinal);
        Assert.All(
            BuiltInAgentTools.Catalog.Tools
                .Select(tool => tool.Name)
                .Append(IntrinsicAgentTools.RunSequence)
                .Append(IntrinsicAgentTools.AskUser)
                .Append(IntrinsicAgentTools.RequestCapability),
            internalName => Assert.DoesNotContain(
                internalName,
                systemPrompt,
                StringComparison.Ordinal));

        // The call the model made is replayed to it under the name it used,
        // while the run recorded and executed the internal tool.
        var replayed = Assert.Single(
            provider.Requests.Last().Messages,
            message => message.ToolCalls.Length > 0);
        Assert.Equal("terminal_read_screen", Assert.Single(replayed.ToolCalls).ToolName);
        Assert.IsType<AgentTerminalRequest.ReadScreen>(
            Assert.Single(fixture.Terminal.Actions).Request);
    }

    [Theory]
    [InlineData("""{"text":"printf ready"}""")]
    [InlineData("""{"mode":"submit","text":"printf ready"}""")]
    public async Task A_folded_tool_runs_and_is_authorized_as_the_internal_tool_it_selects(
        string arguments)
    {
        var provider = ModelCallThenAnswer("terminal_send", arguments);
        await using var fixture = new RuntimeFixture(provider);
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Completed());

        var sending = fixture.Runtime.SendAsync(
            fixture.Prompt("Run the command."),
            CancellationToken.None).AsTask();
        await WaitUntilAsync(
            () => fixture.Runtime.Snapshot.State == GovernedAgentState.AwaitingApproval);

        // Approval, policy and audit see the internal tool, never the folded name.
        var pending = Assert.IsType<GovernedAgentApproval>(
            fixture.Runtime.Snapshot.PendingApproval);
        Assert.Equal(BuiltInAgentTools.TerminalSubmitText, pending.ToolName);
        Assert.True((await fixture.Runtime.DecideAsync(
            pending.Id,
            approved: true,
            CancellationToken.None)).IsAccepted);
        Assert.True((await sending).IsSuccess);

        var request = Assert.IsType<AgentTerminalRequest.SubmitText>(
            Assert.Single(fixture.Terminal.Actions).Request);
        Assert.Equal("printf ready", request.Text);

        var replayed = Assert.Single(
            Assert.Single(
                provider.Requests.Last().Messages,
                message => message.ToolCalls.Length > 0).ToolCalls);
        Assert.Equal("terminal_send", replayed.ToolName);
        Assert.Equal("printf ready", replayed.Arguments.GetProperty("text").GetString());
        Assert.Equal(
            "tool_succeeded",
            Assert.Single(
                provider.Requests.Last().Messages,
                message => message.Role == AgentMessageRole.Tool).ToolResult!.StableCode);
    }

    [Theory]
    [InlineData("""{"mode":"paste","text":"first"}""", typeof(AgentTerminalRequest.Paste))]
    [InlineData("""{"mode":"type","text":"first"}""", typeof(AgentTerminalRequest.SendText))]
    public async Task A_folded_tool_reaches_each_internal_tool_by_its_mode(
        string arguments,
        Type expectedRequest)
    {
        var provider = ModelCallThenAnswer("terminal_send", arguments);
        await using var fixture = new RuntimeFixture(provider);
        fixture.Context.Capabilities = new CapabilitySet(
        [
            .. fixture.Context.Capabilities.Values,
            SessionCapabilities.TerminalPaste,
            SessionCapabilities.TerminalAgentInputBarrier,
        ]);
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Completed());

        var sending = fixture.Runtime.SendAsync(
            fixture.Prompt("Send it."),
            CancellationToken.None).AsTask();
        var approval = await WaitForNewApprovalAsync(fixture.Runtime, previousApproval: null);
        Assert.True((await fixture.Runtime.DecideAsync(
            approval.Id,
            approved: true,
            CancellationToken.None)).IsAccepted);
        Assert.True((await sending.WaitAsync(TimeSpan.FromSeconds(5))).IsSuccess);

        Assert.IsType(expectedRequest, Assert.Single(fixture.Terminal.Actions).Request);
    }

    [Theory]
    [InlineData("""{"mode":"shout","text":"printf ready"}""")]
    [InlineData("""{"mode":"submit","pod":true,"text":"printf ready"}""")]
    public async Task A_call_that_selects_no_offered_tool_is_refused_before_authorization(
        string arguments)
    {
        var provider = ModelCallThenAnswer("terminal_send", arguments);
        await using var fixture = new RuntimeFixture(provider);

        Assert.True((await fixture.Runtime.SendAsync(
            fixture.Prompt("Run the command."),
            CancellationToken.None)).IsSuccess);

        Assert.Empty(fixture.Terminal.Actions);
        Assert.Null(fixture.Runtime.Snapshot.PendingApproval);
        Assert.Equal(
            "invalid_tool_arguments",
            Assert.Single(
                provider.Requests.Last().Messages,
                message => message.Role == AgentMessageRole.Tool).ToolResult!.StableCode);
    }

    [Theory]
    [InlineData("""{"mode":"shout","text":"printf ready"}""")]
    [InlineData("""{"pod":true,"text":"printf ready"}""")]
    public async Task A_call_that_selects_no_offered_tool_never_asks_the_user_to_turn_a_capability_on(
        string arguments)
    {
        var provider = ModelCallThenAnswer("terminal_send", arguments);
        await using var fixture = new RuntimeFixture(
            provider,
            CapabilityPolicy(
                (AgentCapability.RunCommands, AgentPermission.Off)));

        // The call cannot run whatever the user answers, so the question is
        // never put and the one capability decision a turn allows is kept.
        Assert.True((await fixture.Runtime.SendAsync(
                fixture.Prompt("Run the command."),
                CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5))).IsSuccess);

        Assert.Null(fixture.Runtime.Snapshot.PendingCapabilityRequest);
        Assert.Empty(fixture.Audit.Events);
        Assert.Empty(fixture.Terminal.Actions);
        Assert.Equal(
            AgentPermission.Off,
            fixture.Runtime.Snapshot.EffectivePolicy!.GetPermission(AgentCapability.RunCommands));
        Assert.Equal(
            "invalid_tool_arguments",
            Assert.Single(
                provider.Requests.Last().Messages,
                message => message.Role == AgentMessageRole.Tool).ToolResult!.StableCode);
    }

    [Fact]
    public async Task A_repeated_field_fails_the_turn_instead_of_letting_the_last_one_choose_the_tool()
    {
        var provider = ModelCallThenAnswer(
            "terminal_send",
            """{"mode":"submit","text":"printf ready","mode":"paste"}""");
        await using var fixture = new RuntimeFixture(provider);

        var result = await fixture.Runtime.SendAsync(
                fixture.Prompt("Run the command."),
                CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.IsSuccess);
        Assert.Null(fixture.Runtime.Snapshot.PendingApproval);
        Assert.Empty(fixture.Terminal.Actions);
    }

    [Fact]
    public async Task A_call_that_changes_after_it_completed_fails_the_turn()
    {
        var provider = new ProviderRound((_, _) =>
        [
            new AgentProviderEvent.ResponseStarted(),
            new AgentProviderEvent.ToolCallStarted(0, "call-first", "terminal_read_screen"),
            new AgentProviderEvent.ToolCallStarted(1, "call-second", "terminal_read_screen"),
            new AgentProviderEvent.ToolCallArgumentsDelta(1, "{}"),
            new AgentProviderEvent.ToolCallCompleted(1),
            new AgentProviderEvent.ToolCallArgumentsDelta(1, " "),
            new AgentProviderEvent.ToolCallArgumentsDelta(0, "{}"),
            new AgentProviderEvent.ToolCallCompleted(0),
            new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.ToolUse),
        ]);
        await using var fixture = new RuntimeFixture(provider);

        var result = await fixture.Runtime.SendAsync(
                fixture.Prompt("Read twice."),
                CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.IsSuccess);
        Assert.Empty(fixture.Terminal.Actions);
    }

    [Fact]
    public async Task A_folded_internal_tool_called_by_its_own_name_runs_as_that_tool()
    {
        var provider = ModelCallThenAnswer("terminal_submit_text", """{"text":"printf ready"}""");
        await using var fixture = new RuntimeFixture(provider);
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Completed());

        var sending = fixture.Runtime.SendAsync(
            fixture.Prompt("Run the command."),
            CancellationToken.None).AsTask();
        var approval = await WaitForNewApprovalAsync(fixture.Runtime, previousApproval: null);
        Assert.Equal(BuiltInAgentTools.TerminalSubmitText, approval.ToolName);
        Assert.True((await fixture.Runtime.DecideAsync(
            approval.Id,
            approved: true,
            CancellationToken.None)).IsAccepted);
        Assert.True((await sending.WaitAsync(TimeSpan.FromSeconds(5))).IsSuccess);

        Assert.IsType<AgentTerminalRequest.SubmitText>(
            Assert.Single(fixture.Terminal.Actions).Request);
    }

    [Fact]
    public async Task Calls_that_finish_out_of_order_still_run_in_the_order_the_model_made_them()
    {
        var provider = new ProviderRound((call, _) => call == 1
            ?
            [
                new AgentProviderEvent.ResponseStarted(),
                new AgentProviderEvent.ToolCallStarted(0, "call-first", "terminal_read_screen"),
                new AgentProviderEvent.ToolCallStarted(1, "call-second", "terminal_find"),
                new AgentProviderEvent.ToolCallArgumentsDelta(
                    1,
                    """{"scope":"screen","text":"rea"""),
                new AgentProviderEvent.ToolCallArgumentsDelta(0, "{}"),
                new AgentProviderEvent.ToolCallArgumentsDelta(1, """dy","max_matches":1}"""),
                new AgentProviderEvent.ToolCallCompleted(1),
                new AgentProviderEvent.ToolCallCompleted(0),
                new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.ToolUse),
            ]
            : ProviderRound.Answer("Both ran."));
        await using var fixture = new RuntimeFixture(provider);
        fixture.Terminal.Results.Enqueue(
            new AgentTerminalActionResult.Screen(
                fixture.Context.Screen("ready", contentRevision: 7)));
        fixture.Terminal.Results.Enqueue(
            new AgentTerminalActionResult.Screen(
                fixture.Context.Screen("ready", contentRevision: 7)));

        Assert.True((await fixture.Runtime.SendAsync(
            fixture.Prompt("Read, then find."),
            CancellationToken.None)).IsSuccess);

        Assert.Equal(
            [typeof(AgentTerminalRequest.ReadScreen), typeof(AgentTerminalRequest.FindOnScreen)],
            fixture.Terminal.Actions.Select(action => action.Request.GetType()));
        Assert.Equal(
            ["terminal_read_screen", "terminal_find"],
            Assert.Single(
                    provider.Requests.Last().Messages,
                    message => message.ToolCalls.Length > 0)
                .ToolCalls.Select(toolCall => toolCall.ToolName),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task A_sequence_takes_and_reports_steps_under_the_names_a_model_sees()
    {
        var provider = ModelCallThenAnswer(
            "agent_run_sequence",
            """{"steps":[{"tool":"terminal_read_screen","arguments":{}},{"tool":"terminal_read_screen","arguments":{},"delay_ms":1}]}""");
        await using var fixture = new RuntimeFixture(provider);
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Screen(fixture.Context.Screen("first", contentRevision: 1)));
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Screen(fixture.Context.Screen("second", contentRevision: 2)));

        Assert.True((await fixture.Runtime.SendAsync(
            fixture.Prompt("Read twice."),
            CancellationToken.None)).IsSuccess);

        Assert.Equal(2, fixture.Terminal.Actions.Count);
        var result = Assert.Single(
            provider.Requests.Last().Messages,
            message => message.Role == AgentMessageRole.Tool);
        using var json = JsonDocument.Parse(result.ToolResult!.Value.Content);
        Assert.Equal(2, json.RootElement.GetProperty("executed_steps").GetInt32());
        Assert.All(
            json.RootElement.GetProperty("results").EnumerateArray(),
            step => Assert.Equal("terminal_read_screen", step.GetProperty("tool").GetString()));
        var replayed = Assert.Single(
            Assert.Single(
                provider.Requests.Last().Messages,
                message => message.ToolCalls.Length > 0).ToolCalls);
        Assert.Equal("agent_run_sequence", replayed.ToolName);
        Assert.Equal(
            "terminal_read_screen",
            replayed.Arguments.GetProperty("steps")[0].GetProperty("tool").GetString());
    }

    [Fact]
    public async Task Arguments_that_are_not_json_fail_the_turn_as_they_always_did()
    {
        var provider = new ProviderRound((_, _) =>
        [
            new AgentProviderEvent.ResponseStarted(),
            new AgentProviderEvent.ToolCallStarted(0, "call-broken", "terminal_send"),
            new AgentProviderEvent.ToolCallArgumentsDelta(0, """{"text":"""),
            new AgentProviderEvent.ToolCallCompleted(0),
            new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.ToolUse),
        ]);
        await using var fixture = new RuntimeFixture(provider);

        var result = await fixture.Runtime.SendAsync(
                fixture.Prompt("Run the command."),
                CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.IsSuccess);
        Assert.Empty(fixture.Terminal.Actions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_provider_replays_its_own_record_of_a_folded_call_on_both_sides_of_the_surface(
        bool anthropic)
    {
        var format = anthropic
            ? AgentProviderReplayFormat.AnthropicContentBlocks
            : AgentProviderReplayFormat.OpenAiResponseItems;
        var binding = new AgentProviderReplayBinding(
            new AiProviderProfileId("provider-1"),
            anthropic ? AiProviderKind.Anthropic : AiProviderKind.OpenAi,
            anthropic ? AiProviderProtocol.AnthropicMessages : AiProviderProtocol.OpenAiResponses,
            "provider-default-model",
            new Uri("https://provider.example/v1/"),
            "fixture-route");
        var modelWrote = new AgentProviderReplayState(
            binding,
            format,
            [
                anthropic
                    ? new AgentProviderReplayItem(
                        0,
                        AgentProviderReplayItemKind.AnthropicToolUse,
                        """{"type":"tool_use","id":"model-call-1","name":"terminal_send","input":{"mode":"paste","text":"printf ready"}}""",
                        toolIndex: 0)
                    : new AgentProviderReplayItem(
                        0,
                        AgentProviderReplayItemKind.OpenAiFunctionCall,
                        """{"type":"function_call","id":"fc-1","call_id":"model-call-1","name":"terminal_send","arguments":"{\"mode\":\"paste\",\"text\":\"printf ready\"}"}""",
                        toolIndex: 0),
            ]);
        var provider = new ProviderRound((call, _) => call == 1
            ?
            [
                new AgentProviderEvent.ResponseStarted(),
                new AgentProviderEvent.ToolCallStarted(0, "model-call-1", "terminal_send"),
                new AgentProviderEvent.ToolCallArgumentsDelta(
                    0,
                    """{"mode":"paste","text":"printf ready"}"""),
                new AgentProviderEvent.ToolCallCompleted(0),
                new AgentProviderEvent.ReplayStateFinalized(modelWrote),
                new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.ToolUse),
            ]
            : ProviderRound.Answer("Done."))
        {
            ReplayBinding = binding,
        };
        await using var fixture = new RuntimeFixture(provider);
        fixture.Context.Capabilities = new CapabilitySet(
        [
            .. fixture.Context.Capabilities.Values,
            SessionCapabilities.TerminalPaste,
            SessionCapabilities.TerminalAgentInputBarrier,
        ]);
        fixture.Terminal.Results.Enqueue(new AgentTerminalActionResult.Completed());

        var sending = fixture.Runtime.SendAsync(
            fixture.Prompt("Paste it."),
            CancellationToken.None).AsTask();
        var approval = await WaitForNewApprovalAsync(fixture.Runtime, previousApproval: null);
        Assert.Equal(BuiltInAgentTools.TerminalPaste, approval.ToolName);
        Assert.True((await fixture.Runtime.DecideAsync(
            approval.Id,
            approved: true,
            CancellationToken.None)).IsAccepted);

        // The kernel keeps the provider's record only when it names exactly
        // the internal call it committed, so the turn succeeding at all means
        // the record was respelled on the way in.
        Assert.True((await sending.WaitAsync(TimeSpan.FromSeconds(5))).IsSuccess);
        Assert.IsType<AgentTerminalRequest.Paste>(
            Assert.Single(fixture.Terminal.Actions).Request);

        // And it goes back to the provider naming the call the model made.
        var replayed = Assert.Single(
            provider.Requests.Last().Messages,
            message => message.ToolCalls.Length > 0);
        var state = Assert.IsType<AgentProviderReplayState>(replayed.ProviderReplayState);
        Assert.True(state.MatchesMessage(replayed));
        using var payload = JsonDocument.Parse(Assert.Single(state.Items).PayloadJson);
        Assert.Equal("terminal_send", payload.RootElement.GetProperty("name").GetString());
        var replayedArguments = anthropic
            ? payload.RootElement.GetProperty("input").GetRawText()
            : payload.RootElement.GetProperty("arguments").GetString()!;
        using var arguments = JsonDocument.Parse(replayedArguments);
        Assert.Equal("paste", arguments.RootElement.GetProperty("mode").GetString());
        Assert.Equal("printf ready", arguments.RootElement.GetProperty("text").GetString());
    }

    private sealed partial class ProviderRound
    {
        public AgentProviderReplayBinding? ReplayBinding { get; init; }

        AgentProviderReplayBinding? IAgentProvider.ReplayBinding => ReplayBinding;
    }

    private static ProviderRound ModelCallThenAnswer(string providerToolName, string arguments) =>
        new((call, _) => call == 1
            ?
            [
                new AgentProviderEvent.ResponseStarted(),
                new AgentProviderEvent.ToolCallStarted(0, "model-call-1", providerToolName),
                new AgentProviderEvent.ToolCallArgumentsDelta(0, arguments),
                new AgentProviderEvent.ToolCallCompleted(0),
                new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.ToolUse),
            ]
            : ProviderRound.Answer("Done."));
}
