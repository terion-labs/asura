using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed class SqliteAgentAutoRouteStoreTests
{
    private static readonly AgentAutoRoute Route = new(
        new AgentModelSelection("openrouter", "typesafe/jev-1.14"),
        AgentDecisionProtocol.SystemOne,
        [
            new AgentRouteCandidate(
                new AgentModelSelection("anthropic", "claude-haiku-5-5"),
                AgentReasoningEffort.Low,
                "Quick questions and one-line edits"),
            new AgentRouteCandidate(
                new AgentModelSelection("anthropic", "claude-opus-5-5"),
                AgentReasoningEffort.High,
                "Hard debugging — \"subtle\" design"),
        ]);

    [Fact]
    public async Task RouteSurvivesDatabaseReopenAndCanBeRemoved()
    {
        await using var temporary = TemporaryDatabase.Create();
        var store = new SqliteAgentAutoRouteStore(temporary.Database);
        var changeCount = 0;
        store.Changed += (_, _) => changeCount++;

        Assert.Null(Success(await store.ReadAsync(CancellationToken.None)));
        Assert.True((await store.WriteAsync(Route, CancellationToken.None)).IsSuccess);
        Assert.Equal(1, changeCount);
        await temporary.ReopenAsync();
        store = new SqliteAgentAutoRouteStore(temporary.Database);
        store.Changed += (_, _) => changeCount++;

        Assert.Equal(Route, Success(await store.ReadAsync(CancellationToken.None)));

        var switchedOff = Route with { IsEnabled = false };
        Assert.True((await store.WriteAsync(switchedOff, CancellationToken.None)).IsSuccess);
        Assert.Equal(switchedOff, Success(await store.ReadAsync(CancellationToken.None)));
        Assert.NotEqual(Route, switchedOff);

        Assert.True((await store.WriteAsync(null, CancellationToken.None)).IsSuccess);
        Assert.Null(Success(await store.ReadAsync(CancellationToken.None)));
        Assert.Equal(3, changeCount);
    }

    [Theory]
    [InlineData("""{"schemaVersion":2}""")]
    [InlineData("""{"schemaVersion":1,"protocol":"SystemOne","decisionModel":{"provider":"a","model":"b"},"candidates":[{"provider":"a","model":"b","effort":"Low","useFor":"x"},{"provider":"a","model":"c","effort":"Low","useFor":"y"}]}""")]
    [InlineData("""{"schemaVersion":1,"enabled":true,"protocol":"0","decisionModel":{"provider":"a","model":"b"},"candidates":[]}""")]
    [InlineData("""{"schemaVersion":1,"enabled":true,"protocol":"SystemOne","decisionModel":{"provider":"","model":"b"},"candidates":[]}""")]
    [InlineData("""{"schemaVersion":1,"enabled":true,"protocol":"SystemOne","decisionModel":{"provider":"a","model":"b"},"candidates":[{"provider":"a","model":"b","effort":"Low","useFor":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"enabled":true,"protocol":"SystemOne","decisionModel":{"provider":"a","model":"b"},"candidates":[{"provider":"a","model":"b","effort":"Low, High","useFor":"x"},{"provider":"a","model":"c","effort":"Low","useFor":"y"}]}""")]
    [InlineData("[]")]
    public void A_payload_that_is_not_a_route_this_version_wrote_is_not_read(string json)
    {
        Assert.Null(SqliteAgentAutoRouteStore.Deserialize(json));
    }

    private static T? Success<T>(ApplicationRunResult<T?> result)
        where T : class
    {
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }
}
