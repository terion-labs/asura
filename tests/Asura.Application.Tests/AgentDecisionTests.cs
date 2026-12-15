using Asura.Application;

namespace Asura.Application.Tests;

public sealed class AgentDecisionTests
{
    private static readonly AgentDecisionRequest Request = new(
        [new("prompt", "anything")],
        "Which option fits?",
        [
            new AgentDecisionOption("first", "One"),
            new AgentDecisionOption("second", "Two"),
            new AgentDecisionOption("third", "Three"),
        ]);

    [Fact]
    public void Reported_probabilities_are_rescaled_and_missing_options_count_as_zero()
    {
        var decision = AgentDecision.FromReported(
            Request,
            new Dictionary<string, double>(StringComparer.Ordinal) { ["second"] = 3, ["third"] = 1 });

        Assert.NotNull(decision);
        Assert.Equal("second", decision.Choice);
        Assert.Equal(0.75, decision.Confidence, 6);
        Assert.Equal(0, decision.Probabilities["first"]);
        Assert.Equal(1, decision.Probabilities.Values.Sum(), 6);
    }

    [Fact]
    public void The_earliest_option_wins_a_tie()
    {
        var decision = AgentDecision.FromReported(
            Request,
            new Dictionary<string, double>(StringComparer.Ordinal) { ["third"] = 0.5, ["first"] = 0.5 });

        Assert.Equal("first", decision!.Choice);
    }

    [Theory]
    [InlineData("unknown", 1d)]
    [InlineData("first", -0.1)]
    [InlineData("first", double.NaN)]
    [InlineData("first", double.PositiveInfinity)]
    [InlineData("first", 0d)]
    public void A_report_that_is_not_a_distribution_over_the_options_is_no_answer(string key, double value)
    {
        Assert.Null(AgentDecision.FromReported(
            Request,
            new Dictionary<string, double>(StringComparer.Ordinal) { [key] = value }));
    }

    [Fact]
    public void A_request_needs_distinct_keys_a_named_state_and_at_least_two_options()
    {
        Assert.Throws<ArgumentException>(() => new AgentDecisionOption("has space", "One"));
        Assert.Throws<ArgumentException>(() => new AgentDecisionRequest(
            [new("prompt", "a")],
            "Which?",
            [new AgentDecisionOption("same", "One"), new AgentDecisionOption("same", "Two")]));
        Assert.Throws<ArgumentException>(() => new AgentDecisionRequest(
            [new("prompt", "a")],
            "Which?",
            [new AgentDecisionOption("only", "One")]));
        Assert.Throws<ArgumentException>(() => new AgentDecisionRequest(
            [new("prompt", "a"), new("prompt", "b")],
            "Which?",
            Request.Options));
        Assert.Throws<ArgumentException>(() => new AgentDecisionRequest(
            [new("prompt", new string('a', AgentDecisionRequest.MaximumStateCharacters))],
            "Which?",
            Request.Options));
    }
}
