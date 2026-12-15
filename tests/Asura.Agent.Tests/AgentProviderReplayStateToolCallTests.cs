using System.Collections.Immutable;
using System.Text.Json;
using Asura.Agent;
using Asura.Core;

namespace Asura.Agent.Tests;

public sealed class AgentProviderReplayStateToolCallTests
{
    [Fact]
    public void An_anthropic_tool_call_is_respelled_and_everything_else_is_kept()
    {
        var state = Anthropic(
        [
            new AgentProviderReplayItem(
                0,
                AgentProviderReplayItemKind.AnthropicText,
                """{"type":"text","text":"Sending."}"""),
            new AgentProviderReplayItem(
                1,
                AgentProviderReplayItemKind.AnthropicToolUse,
                """{"type":"tool_use","id":"call-1","name":"terminal_send","input":{"mode":"paste","text":"ls"}}""",
                toolIndex: 0),
        ]);

        var (name, arguments) = Assert.Single(state.ReadToolCalls())!.Value;
        Assert.Equal("terminal_send", name);
        Assert.Equal("paste", arguments.GetProperty("mode").GetString());

        var mapped = Assert.IsType<AgentProviderReplayState>(state.WithToolCalls(
            [(AgentToolDefinition.GetProviderName("terminal.paste"), Json("""{"text":"ls"}"""))]));

        Assert.Equal(state.Binding, mapped.Binding);
        Assert.Equal(state.Items[0], mapped.Items[0]);
        Assert.True(mapped.MatchesMessage(AgentMessage.Assistant(
            "Sending.",
            [new AgentToolProposal("proposal-1", 1, "call-1", "terminal.paste", Json("""{"text":"ls"}"""))],
            providerReplayState: mapped)));
        Assert.False(state.MatchesMessage(AgentMessage.Assistant(
            "Sending.",
            [new AgentToolProposal("proposal-1", 1, "call-1", "terminal.paste", Json("""{"text":"ls"}"""))],
            providerReplayState: state)));
    }

    [Fact]
    public void An_openai_function_call_keeps_its_arguments_as_text()
    {
        var state = OpenAi(
        [
            new AgentProviderReplayItem(
                0,
                AgentProviderReplayItemKind.OpenAiFunctionCall,
                """{"type":"function_call","id":"fc-1","call_id":"call-1","name":"terminal_send","arguments":"{\"mode\":\"paste\",\"text\":\"ls\"}","status":"completed"}""",
                toolIndex: 0),
        ]);

        var (name, arguments) = Assert.Single(state.ReadToolCalls())!.Value;
        Assert.Equal("terminal_send", name);
        Assert.Equal("ls", arguments.GetProperty("text").GetString());

        var mapped = Assert.IsType<AgentProviderReplayState>(state.WithToolCalls(
            [(AgentToolDefinition.GetProviderName("terminal.paste"), Json("""{"text":"ls"}"""))]));

        using var payload = JsonDocument.Parse(Assert.Single(mapped.Items).PayloadJson);
        Assert.Equal("""{"text":"ls"}""", payload.RootElement.GetProperty("arguments").GetString());
        Assert.Equal("completed", payload.RootElement.GetProperty("status").GetString());
        Assert.True(mapped.MatchesMessage(AgentMessage.Assistant(
            string.Empty,
            [new AgentToolProposal("proposal-1", 1, "call-1", "terminal.paste", Json("""{"text":"ls"}"""))],
            providerReplayState: mapped)));
    }

    [Fact]
    public void Arguments_a_provider_formatted_keep_their_formatting_when_only_the_name_changes()
    {
        // A Responses model may write its arguments over several lines, and
        // the adapter replays that text as it was. Respelling the tool name
        // must not reflow it.
        const string Formatted = "{\r\n\t\"path\": \"/tmp/a\"\r\n}";
        var state = OpenAi(
        [
            new AgentProviderReplayItem(
                0,
                AgentProviderReplayItemKind.OpenAiFunctionCall,
                JsonSerializer.Serialize(new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["type"] = "function_call",
                    ["call_id"] = "call-1",
                    ["name"] = "files_read",
                    ["arguments"] = Formatted,
                }),
                toolIndex: 0),
        ]);

        var (_, arguments) = Assert.Single(state.ReadToolCalls())!.Value;
        var mapped = Assert.IsType<AgentProviderReplayState>(
            state.WithToolCalls([(AgentToolDefinition.GetProviderName("files.read"), arguments)]));

        using var payload = JsonDocument.Parse(Assert.Single(mapped.Items).PayloadJson);
        Assert.Equal(Formatted, payload.RootElement.GetProperty("arguments").GetString());
    }

    [Fact]
    public void A_call_with_no_entry_or_unreadable_arguments_is_left_as_it_was()
    {
        var state = OpenAi(
        [
            new AgentProviderReplayItem(
                0,
                AgentProviderReplayItemKind.OpenAiFunctionCall,
                """{"type":"function_call","id":"fc-1","call_id":"call-1","name":"first","arguments":"{}"}""",
                toolIndex: 0),
            new AgentProviderReplayItem(
                1,
                AgentProviderReplayItemKind.OpenAiFunctionCall,
                """{"type":"function_call","id":"fc-2","call_id":"call-2","name":"second","arguments":"not json"}""",
                toolIndex: 1),
        ]);

        // The second call's arguments are not JSON, so there is nothing to
        // respell it from, and a slot with no entry is not touched.
        var read = state.ReadToolCalls();
        Assert.Equal(2, read.Length);
        Assert.Equal("first", read[0]!.Value.ProviderName);
        Assert.Null(read[1]);

        var mapped = Assert.IsType<AgentProviderReplayState>(state.WithToolCalls([null, null]));
        var shorter = Assert.IsType<AgentProviderReplayState>(state.WithToolCalls([]));

        Assert.Same(state.Items[0], mapped.Items[0]);
        Assert.Same(state.Items[1], mapped.Items[1]);
        Assert.Same(state.Items[1], shorter.Items[1]);
    }

    [Fact]
    public void Respelled_arguments_keep_their_text_and_a_state_that_outgrows_its_limits_is_none()
    {
        var state = OpenAi(
        [
            new AgentProviderReplayItem(
                0,
                AgentProviderReplayItemKind.OpenAiFunctionCall,
                """{"type":"function_call","id":"fc-1","call_id":"call-1","name":"terminal_send","arguments":"{}"}""",
                toolIndex: 0),
        ]);

        // Quotes and non-ASCII text are written as the adapters write them,
        // so a call does not grow several times over each time it is replayed.
        var text = Json("""{"text":"echo \"日本語\""}""");
        var mapped = Assert.IsType<AgentProviderReplayState>(state.WithToolCalls([("tool", text)]));
        var payload = Assert.Single(mapped.Items).PayloadJson;
        Assert.Contains("日本語", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u", payload, StringComparison.Ordinal);

        var tooLarge = Json(
            $$"""{"text":"{{new string('x', AgentProviderReplayState.MaximumItemBytes)}}"}""");
        Assert.Null(state.WithToolCalls([("tool", tooLarge)]));
    }

    private static AgentProviderReplayState Anthropic(ImmutableArray<AgentProviderReplayItem> items) =>
        new(
            Binding(AiProviderKind.Anthropic, AiProviderProtocol.AnthropicMessages),
            AgentProviderReplayFormat.AnthropicContentBlocks,
            items);

    private static AgentProviderReplayState OpenAi(ImmutableArray<AgentProviderReplayItem> items) =>
        new(
            Binding(AiProviderKind.OpenAi, AiProviderProtocol.OpenAiResponses),
            AgentProviderReplayFormat.OpenAiResponseItems,
            items);

    private static AgentProviderReplayBinding Binding(
        AiProviderKind kind,
        AiProviderProtocol protocol) =>
        new(
            new AiProviderProfileId("fixture-provider"),
            kind,
            protocol,
            "model",
            new Uri("https://provider.example/v1/"),
            "fixture-route");

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
