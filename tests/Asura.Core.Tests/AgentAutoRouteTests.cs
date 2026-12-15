using Asura.Core;

namespace Asura.Core.Tests;

public sealed class AgentAutoRouteTests
{
    private static readonly AgentModelSelection Decider = new("decider", "jev-latest");

    private static AgentRouteCandidate Candidate(string model, AgentReasoningEffort effort = AgentReasoningEffort.Automatic) =>
        new(new AgentModelSelection("provider", model), effort, "  Ordinary work  ");

    [Fact]
    public void The_first_candidate_is_the_default_and_descriptions_are_trimmed()
    {
        var route = new AgentAutoRoute(
            Decider,
            AgentDecisionProtocol.SystemOne,
            [Candidate("small"), Candidate("large")]);

        Assert.Equal("small", route.Default.Model.Model);
        Assert.Equal("Ordinary work", route.Default.UseFor);
        Assert.Equal(
            route,
            new AgentAutoRoute(Decider, AgentDecisionProtocol.SystemOne, [Candidate("small"), Candidate("large")]));
        Assert.NotEqual(
            route,
            new AgentAutoRoute(Decider, AgentDecisionProtocol.SystemOne, [Candidate("large"), Candidate("small")]));
    }

    [Fact]
    public void The_same_model_may_be_listed_at_two_efforts_but_not_twice_at_one()
    {
        _ = new AgentAutoRoute(
            Decider,
            AgentDecisionProtocol.ChatModel,
            [Candidate("model", AgentReasoningEffort.Low), Candidate("model", AgentReasoningEffort.High)]);

        Assert.Throws<ArgumentException>(() => new AgentAutoRoute(
            Decider,
            AgentDecisionProtocol.ChatModel,
            [Candidate("model"), Candidate("model")]));
    }

    [Fact]
    public void A_route_needs_two_to_eight_described_candidates()
    {
        Assert.Throws<ArgumentException>(() => new AgentAutoRoute(
            Decider,
            AgentDecisionProtocol.SystemOne,
            [Candidate("only")]));
        Assert.Throws<ArgumentException>(() => new AgentAutoRoute(
            Decider,
            AgentDecisionProtocol.SystemOne,
            [.. Enumerable.Range(0, AgentAutoRoute.MaximumCandidates + 1).Select(index => Candidate($"model-{index}"))]));
        Assert.Throws<ArgumentException>(() => new AgentRouteCandidate(
            new AgentModelSelection("provider", "model"),
            AgentReasoningEffort.Automatic,
            " "));
        Assert.Throws<ArgumentException>(() => new AgentRouteCandidate(
            new AgentModelSelection("provider", "model"),
            AgentReasoningEffort.Automatic,
            "two\nlines"));
    }
}
