using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Asura.Agent;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime.Tests;

public sealed class AgentModelRouterTests
{
    private static readonly AgentRouteCandidate Small = new(
        new AgentModelSelection("cheap", "small-model"),
        AgentReasoningEffort.Low,
        "Quick questions and one-line edits");

    private static readonly AgentRouteCandidate Large = new(
        new AgentModelSelection("strong", "large-model"),
        AgentReasoningEffort.High,
        "Hard debugging and design");

    private static readonly AgentAutoRoute Route = new(
        new AgentModelSelection("decider", "jev-latest"),
        AgentDecisionProtocol.SystemOne,
        [Small, Large]);

    [Fact]
    public async Task The_decision_models_choice_picks_the_candidate()
    {
        var providers = new Providers { Answer = Answer(("option_2", 0.8), ("option_1", 0.2)) };

        var decision = await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("why does this deadlock?"),
            CancellationToken.None);

        Assert.Equal(new AgentRouteDecision(Large, AgentRouteReason.Decided), decision);
        Assert.Equal(("jev-latest", AgentDecisionProtocol.SystemOne), providers.DecisionModel);
        var request = Assert.Single(providers.Requests);
        Assert.Equal("why does this deadlock?", request.State.Single(field => field.Key == "prompt").Value);
        Assert.Equal(
            Small.UseFor + "|" + Large.UseFor,
            string.Join('|', request.Options.Select(option => option.Description)));
        Assert.DoesNotContain(request.State, field => field.Key == "previous");
    }

    [Fact]
    public async Task An_unsure_answer_does_not_move_a_conversation_off_its_model()
    {
        var providers = new Providers { Answer = Answer(("option_2", 0.55), ("option_1", 0.45)) };

        var decision = await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("ok go ahead", previous: Small, earlier: ["rename foo to bar"]),
            CancellationToken.None);

        Assert.Equal(new AgentRouteDecision(Small, AgentRouteReason.KeptPrevious), decision);
        var request = Assert.Single(providers.Requests);
        Assert.Equal("option_1", request.State.Single(field => field.Key == "previous").Value);
        Assert.Equal("rename foo to bar", request.State.Single(field => field.Key == "earlier_user_messages").Value);
    }

    [Fact]
    public async Task A_confident_answer_moves_a_conversation_to_another_model()
    {
        var providers = new Providers { Answer = Answer(("option_2", 0.9), ("option_1", 0.1)) };

        var decision = await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("now redesign the scheduler", previous: Small),
            CancellationToken.None);

        Assert.Equal(new AgentRouteDecision(Large, AgentRouteReason.Decided), decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_decision_falls_back_to_the_previous_or_default_candidate(bool hasPrevious)
    {
        var providers = new Providers { Failure = new InvalidOperationException("unreachable") };

        var decision = await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("anything", previous: hasPrevious ? Large : null),
            CancellationToken.None);

        Assert.Equal(
            new AgentRouteDecision(hasPrevious ? Large : Small, AgentRouteReason.DecisionUnavailable),
            decision);
    }

    [Fact]
    public async Task The_callers_cancellation_is_not_mistaken_for_a_failed_decision()
    {
        using var cancellation = new CancellationTokenSource();
        var providers = new Providers { Cancel = cancellation };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new AgentModelRouter(providers).RouteAsync(Route, Context("anything"), cancellation.Token));
    }

    [Fact]
    public async Task Candidates_whose_provider_is_gone_are_not_offered()
    {
        var providers = new Providers { Missing = { "strong" } };

        var decision = await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("anything", previous: Large),
            CancellationToken.None);

        Assert.Equal(new AgentRouteDecision(Small, AgentRouteReason.OnlyCandidate), decision);
        Assert.Empty(providers.Requests);

        providers.Missing.Add("cheap");
        Assert.Null(await new AgentModelRouter(providers).RouteAsync(
            Route,
            Context("anything"),
            CancellationToken.None));
    }

    [Fact]
    public async Task Text_is_protected_and_clipped_before_it_leaves_for_the_decision_model()
    {
        var providers = new Providers { Answer = Answer(("option_1", 1)) };
        var prompt = "token=SECRET " + new string('a', 30_000) + " the actual question";

        await new AgentModelRouter(providers, new Redaction()).RouteAsync(
            Route,
            Context(prompt, earlier: ["one", "two", "three", "four SECRET"]),
            CancellationToken.None);

        var request = Assert.Single(providers.Requests);
        var sent = request.State.Single(field => field.Key == "prompt").Value;
        Assert.DoesNotContain("SECRET", sent);
        Assert.StartsWith("token=[hidden]", sent);
        Assert.EndsWith("the actual question", sent);
        Assert.True(sent.Length < 17_000);
        Assert.Equal(
            "two\n---\nthree\n---\nfour [hidden]",
            request.State.Single(field => field.Key == "earlier_user_messages").Value);
    }

    [Theory]
    [InlineData("option_2", true)]
    [InlineData("`option_2`.", true)]
    [InlineData("I pick option_2 because it is hard", true)]
    [InlineData("option_1 or option_2", false)]
    [InlineData("the second one", false)]
    public async Task A_chat_model_decides_only_when_it_names_exactly_one_option(string reply, bool decides)
    {
        var providers = new Providers { ChatReply = reply };
        var route = new AgentAutoRoute(
            new AgentModelSelection("decider", "chat-model"),
            AgentDecisionProtocol.ChatModel,
            [Small, Large]);

        var decision = await new AgentModelRouter(providers).RouteAsync(
            route,
            Context("why does this deadlock?"),
            CancellationToken.None);

        Assert.Equal(
            decides
                ? new AgentRouteDecision(Large, AgentRouteReason.Decided)
                : new AgentRouteDecision(Small, AgentRouteReason.DecisionUnavailable),
            decision);
        var asked = Assert.Single(providers.ChatRequests).Messages[^1].Content;
        Assert.Contains("why does this deadlock?", asked);
        Assert.Contains("option_2: Hard debugging and design", asked);
        Assert.Empty(providers.Requests);
    }

    private static AgentRouteContext Context(
        string prompt,
        AgentRouteCandidate? previous = null,
        ImmutableArray<string> earlier = default) =>
        new(prompt, earlier.IsDefault ? [] : earlier, previous);

    private static Dictionary<string, double> Answer(params (string Key, double Probability)[] entries) =>
        entries.ToDictionary(entry => entry.Key, entry => entry.Probability, StringComparer.Ordinal);

    private sealed class Redaction : IChatTextProtection
    {
        public ProtectedChatText Protect(string text) =>
            new(text.Replace("SECRET", "[hidden]", StringComparison.Ordinal), []);

        public ProtectedChatText Hide(string text) => Protect(text);
    }

    private sealed class Providers : IAgentProviderResolver, IAgentDecisionModel, IAgentProvider
    {
        public HashSet<string> Missing { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, double>? Answer { get; init; }

        public Exception? Failure { get; init; }

        public CancellationTokenSource? Cancel { get; init; }

        public string ChatReply { get; init; } = string.Empty;

        public List<AgentDecisionRequest> Requests { get; } = [];

        public List<AgentProviderRequest> ChatRequests { get; } = [];

        public (string Model, AgentDecisionProtocol Protocol)? DecisionModel { get; private set; }

        public IAgentProviderBinding PinProvider(AiProviderProfileId profileId) =>
            Missing.Contains(profileId.Value)
                ? throw new KeyNotFoundException("The profile is unavailable.")
                : new Binding(this, profileId);

        public async ValueTask<AgentDecision> DecideAsync(
            AgentDecisionRequest request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            await Task.Yield();
            if (Cancel is not null)
            {
                await Cancel.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            return Failure is null
                ? AgentDecision.FromReported(request, Answer!)!
                : throw Failure;
        }

        public async IAsyncEnumerable<AgentProviderEvent> StreamAsync(
            AgentProviderRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            ChatRequests.Add(request);
            cancellationToken.ThrowIfCancellationRequested();
            yield return new AgentProviderEvent.ResponseStarted();
            yield return new AgentProviderEvent.TextDelta(ChatReply);
            yield return new AgentProviderEvent.ResponseCompleted(AgentProviderStopReason.EndTurn);
            await Task.Yield();
        }

        private sealed class Binding(Providers owner, AiProviderProfileId profileId) : IAgentProviderBinding
        {
            public AiProviderProfileId ProfileId => profileId;

            public long Revision => 1;

            public string DefaultModel => "default-model";

            public bool IsCurrent => true;

            public IAgentProvider CreateProvider(string model) => owner;

            public IAgentDecisionModel CreateDecisionModel(string model, AgentDecisionProtocol protocol)
            {
                owner.DecisionModel = (model, protocol);
                return owner;
            }
        }
    }
}
