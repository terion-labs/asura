using System.Text.Json.Nodes;
using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed class WorkspaceOwnedConnectionPersistenceTests
{
    private static readonly WorkspaceId Owner = new("workspace.client");

    [Fact]
    public async Task Every_kind_of_connection_and_a_route_keep_their_workspace_across_a_restart()
    {
        await using var temporary = TemporaryDatabase.Create();
        var terminal = Local("ssh.owned") with { OwnerWorkspaceId = Owner };
        var files = new FileProviderProfile(
            new FileProviderProfileId("files.owned"),
            FileProviderProfile.CurrentSchemaVersion,
            "Client files",
            new FileProviderConfiguration.Local("/tmp"))
        {
            OwnerWorkspaceId = Owner,
        };
        var database = new DatabaseConnectionProfile(
            new DatabaseConnectionProfileId("database.owned"),
            DatabaseConnectionProfile.CurrentSchemaVersion,
            "Client database",
            "sqlite",
            "Data Source=/data/app.db")
        {
            OwnerWorkspaceId = Owner,
        };
        var cluster = new KubernetesConnectionProfile(
            new KubernetesConnectionProfileId("cluster.owned"),
            KubernetesConnectionProfile.CurrentSchemaVersion,
            "Client cluster",
            "/tmp/config",
            "production")
        {
            OwnerWorkspaceId = Owner,
        };

        var route = new NetworkConnectionProfile(
            new NetworkConnectionId("network.owned"),
            NetworkConnectionProfile.CurrentSchemaVersion,
            "Client VPN",
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Socks5,
                "proxy.example.com",
                1080))
        {
            OwnerWorkspaceId = Owner,
        };

        await SaveAsync(temporary, terminal);
        await SaveAsync(temporary, route);
        await SaveAsync(temporary, files);
        await SaveAsync(temporary, database);
        await SaveAsync(temporary, cluster);
        await temporary.ReopenAsync();

        Assert.Equal(Owner, (await LoadAsync(temporary, terminal)).OwnerWorkspaceId);
        Assert.Equal(Owner, (await LoadAsync(temporary, route)).OwnerWorkspaceId);
        Assert.Equal(Owner, (await LoadAsync(temporary, files)).OwnerWorkspaceId);
        Assert.Equal(Owner, (await LoadAsync(temporary, database)).OwnerWorkspaceId);
        Assert.Equal(Owner, (await LoadAsync(temporary, cluster)).OwnerWorkspaceId);
    }

    [Fact]
    public void A_shared_connection_is_stored_as_it_was_before_connections_had_owners()
    {
        var shared = JsonNode.Parse(DefinitionJson.Serialize(Local("ssh.shared")))!.AsObject();
        var owned = JsonNode.Parse(DefinitionJson.Serialize(
            Local("ssh.owned") with { OwnerWorkspaceId = Owner }))!.AsObject();

        // An older build reads definitions strictly and would refuse a member
        // it doesn't know, so a shared connection must not carry one.
        Assert.False(shared.ContainsKey("ownerWorkspaceId"));
        Assert.True(owned.ContainsKey("ownerWorkspaceId"));

        var restored = Assert.IsType<ConnectionProfile>(DefinitionJson.Deserialize(
            ConnectionProfile.Kind,
            shared.ToJsonString()));
        Assert.Null(restored.OwnerWorkspaceId);
    }

    [Fact]
    public void A_shared_route_is_stored_as_it_was_before_routes_had_owners()
    {
        var route = new NetworkConnectionProfile(
            new NetworkConnectionId("network.shared"),
            NetworkConnectionProfile.CurrentSchemaVersion,
            "Office proxy",
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Socks5,
                "proxy.example.com",
                1080));
        var shared = JsonNode.Parse(DefinitionJson.Serialize(route))!.AsObject();
        var owned = JsonNode.Parse(DefinitionJson.Serialize(
            route with { OwnerWorkspaceId = Owner }))!.AsObject();

        Assert.False(shared.ContainsKey("ownerWorkspaceId"));
        Assert.True(owned.ContainsKey("ownerWorkspaceId"));
        var restored = Assert.IsType<NetworkConnectionProfile>(DefinitionJson.Deserialize(
            NetworkConnectionProfile.Kind,
            owned.ToJsonString()));
        Assert.Equal(Owner, restored.OwnerWorkspaceId);
    }

    private static ConnectionProfile Local(string id) =>
        new(
            new ConnectionId(id),
            ConnectionProfile.CurrentSchemaVersion,
            id,
            new ConnectionEndpoint.Local(),
            new ConnectionAuthentication.None(),
            ConnectionStartup.Default,
            ConnectionKeepAlive.Disabled,
            SshHostKeyPolicy.NotApplicable);

    private static async Task SaveAsync<TDefinition>(
        TemporaryDatabase temporary,
        TDefinition definition)
        where TDefinition : IDurableDefinition
    {
        var saved = await new SqliteDefinitionRepository<TDefinition>(
                temporary.Database,
                TimeProvider.System)
            .SaveAsync(definition, null, CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.Error?.Message);
    }

    private static async Task<TDefinition> LoadAsync<TDefinition>(
        TemporaryDatabase temporary,
        TDefinition definition)
        where TDefinition : IDurableDefinition
    {
        var loaded = await new SqliteDefinitionRepository<TDefinition>(
                temporary.Database,
                TimeProvider.System)
            .GetAsync(definition.Key, CancellationToken.None);
        Assert.True(loaded.IsSuccess, loaded.Error?.Message);
        return loaded.Value!.Value;
    }
}
