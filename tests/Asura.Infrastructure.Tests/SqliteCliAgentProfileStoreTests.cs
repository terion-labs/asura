using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed class SqliteCliAgentProfileStoreTests
{
    [Fact]
    public async Task ProfilesSurviveReopenAndCanBeEditedAndDeletedIndependently()
    {
        await using var temporary = TemporaryDatabase.Create();
        var store = new SqliteCliAgentProfileStore(temporary.Database);
        var profile = new CliAgentProfile(Guid.NewGuid(), new ConnectionId("local"), "Review",
            "review-cli", "--mode\nreview changes", "/work");
        var remote = profile with { Id = Guid.NewGuid(), Connection = new ConnectionId("remote") };
        await store.SaveAsync(profile, CancellationToken.None);
        await store.SaveAsync(remote, CancellationToken.None);
        await temporary.ReopenAsync();
        store = new SqliteCliAgentProfileStore(temporary.Database);
        Assert.Contains(profile, await store.LoadAsync(CancellationToken.None));
        var updated = profile with { Name = "Updated", Arguments = "--fast" };
        await store.SaveAsync(updated, CancellationToken.None);
        await store.DeleteAsync(remote.Id, CancellationToken.None);
        Assert.Equal(updated, Assert.Single(await store.LoadAsync(CancellationToken.None)));
    }
}
