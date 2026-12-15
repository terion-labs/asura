using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using Asura.Application;
using Asura.Core;
using Asura.Infrastructure;

namespace Asura.Agent.Providers.Tests;

public sealed class HttpAgentDecisionModelTests
{
    private static readonly AgentDecisionRequest Request = new(
        [new("prompt", "rename this variable"), new("previous", "option_2")],
        "Which option fits?",
        [
            new AgentDecisionOption("option_1", "Small edits"),
            new AgentDecisionOption("option_2", "Hard debugging"),
        ]);

    [Fact]
    public async Task System_one_sends_the_state_and_criteria_and_reads_the_probabilities()
    {
        var (decision, uri, body) = await DecideAsync(
            AgentDecisionProtocol.SystemOne,
            """
            {"answers":{"route":{"type":"choice","choice":"option_1",
              "probabilities":{"option_1":0.9,"option_2":0.1},"confidence":0.8}}}
            """);

        Assert.Equal("/v1/systemone", uri.AbsolutePath);
        Assert.Equal("jev-latest", body.GetProperty("model").GetString());
        Assert.Equal("rename this variable", body.GetProperty("state").GetProperty("prompt").GetString());
        var question = body.GetProperty("questions").GetProperty("route");
        Assert.Equal("choice", question.GetProperty("type").GetString());
        Assert.Equal("Which option fits?", question.GetProperty("instructions").GetString());
        Assert.Equal("Hard debugging", question.GetProperty("criteria").GetProperty("option_2").GetString());
        Assert.Equal("option_1", decision.Choice);
        Assert.Equal(0.9, decision.Confidence, 6);
    }

    [Fact]
    public async Task Openai_decisions_sends_the_state_as_text_and_reads_the_listed_probabilities()
    {
        var (decision, uri, body) = await DecideAsync(
            AgentDecisionProtocol.OpenAiDecisions,
            """
            {"answers":[{"name":"other","type":"choice","probabilities":[]},
              {"name":"route","type":"choice","choice":"option_2","confidence":0.5,
               "probabilities":[{"value":"option_1","probability":0.25},{"value":"option_2","probability":0.75}]}]}
            """);

        Assert.Equal("/v1/decisions", uri.AbsolutePath);
        using var state = JsonDocument.Parse(body.GetProperty("input").GetString()!);
        Assert.Equal("option_2", state.RootElement.GetProperty("previous").GetString());
        var question = Assert.Single(body.GetProperty("questions").EnumerateArray());
        Assert.Equal("route", question.GetProperty("name").GetString());
        Assert.Equal(
            "option_1,option_2",
            string.Join(',', question.GetProperty("choices").EnumerateArray()
                .Select(choice => choice.GetProperty("value").GetString())));
        Assert.Equal("option_2", decision.Choice);
        Assert.Equal(0.75, decision.Confidence, 6);
    }

    [Theory]
    [InlineData(AgentDecisionProtocol.SystemOne, """{"answers":{}}""")]
    [InlineData(AgentDecisionProtocol.SystemOne, """{"answers":{"route":{"probabilities":{"option_9":1}}}}""")]
    [InlineData(AgentDecisionProtocol.SystemOne, """{"answers":{"route":{"probabilities":{"option_1":"high"}}}}""")]
    [InlineData(AgentDecisionProtocol.SystemOne, """{"answers":{"route":{"probabilities":{"option_1":0,"option_2":0}}}}""")]
    [InlineData(AgentDecisionProtocol.SystemOne, "[]")]
    [InlineData(AgentDecisionProtocol.OpenAiDecisions, """{"answers":[{"name":"route","type":"refusal"}]}""")]
    [InlineData(AgentDecisionProtocol.OpenAiDecisions, """{"answers":[]}""")]
    [InlineData(AgentDecisionProtocol.OpenAiDecisions, "not json")]
    public async Task An_answer_that_is_not_a_choice_among_the_options_is_a_protocol_error(
        AgentDecisionProtocol protocol,
        string payload)
    {
        var exception = await Assert.ThrowsAsync<AiProviderClientException>(
            async () => await DecideAsync(protocol, payload));

        Assert.Equal(AiProviderRuntimeErrorCode.ProtocolError, exception.Code);
    }

    [Fact]
    public async Task A_provider_failure_is_reported_as_the_provider_error()
    {
        var exception = await Assert.ThrowsAsync<AiProviderClientException>(
            async () => await DecideAsync(
                AgentDecisionProtocol.SystemOne,
                """{"error":{"message":"no such model"}}""",
                HttpStatusCode.NotFound));

        Assert.NotEqual(AiProviderRuntimeErrorCode.ProtocolError, exception.Code);
    }

    [Fact]
    public void A_chat_model_is_not_requested_as_a_hosted_decision_model()
    {
        using var vault = new InMemorySecretVault();
        using var factory = new AiProviderFactory(vault);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            factory.CreateDecisionModel(Profile(), "any-model", AgentDecisionProtocol.ChatModel));
    }

    private static async Task<(AgentDecision Decision, Uri Uri, JsonElement Body)> DecideAsync(
        AgentDecisionProtocol protocol,
        string payload,
        HttpStatusCode status = HttpStatusCode.OK)
    {
        Uri? uri = null;
        string? body = null;
        using var vault = new InMemorySecretVault();
        using var handler = new Handler(async (request, cancellationToken) =>
        {
            uri = request.RequestUri;
            body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            };
        });
        using var factory = new AiProviderFactory(vault, handler);

        var decision = await factory
            .CreateDecisionModel(Profile(), "jev-latest", protocol)
            .DecideAsync(Request, CancellationToken.None);

        using var document = JsonDocument.Parse(body!);
        return (decision, uri!, document.RootElement.Clone());
    }

    private static AiProviderProfile Profile() =>
        new(
            new AiProviderProfileId("decisions"),
            AiProviderProfile.CurrentSchemaVersion,
            "Decisions",
            AiProviderKind.OpenAiCompatible,
            AiProviderProfile.DefaultEndpoint(AiProviderKind.OpenAiCompatible),
            new AiProviderAuthentication.None(),
            "local-model",
            0);

    private sealed class Handler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = await respond(request, cancellationToken).ConfigureAwait(false);
            response.RequestMessage ??= request;
            return response;
        }
    }
}
