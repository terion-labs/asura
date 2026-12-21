using System.Text;
using Asura.Application;
using Asura.Core;

namespace Asura.Application.Tests;

public sealed class SshConfigDiscoveryTests
{
    [Fact]
    public async Task ResolvesLiteralAliasesWithOrderedDefaultsAndExplicitExclusions()
    {
        var preview = await DiscoverAsync("""
            # Defaults are applied in the order they appear
            Host * !backup
                Port = 2222
            Host denied !denied
                HostName unexpected.test
            Host "prod" staging
                HostName="api.example.test"  # endpoint
                User deploy
                Port 2200
            Host PROD
                User other
            Host backup
                HostName 2001:db8::5
            Host sta?ing
                User ignored
            """);

        Assert.Equal(["backup", "prod", "staging"], preview.Aliases.Select(alias => alias.Name), StringComparer.Ordinal);
        Assert.Equal(new ConnectionEndpoint.Ssh("2001:db8::5", 22, "local"), preview.Aliases[0].Endpoint);
        Assert.All(preview.Aliases.Skip(1), alias => Assert.Equal(
            new ConnectionEndpoint.Ssh("api.example.test", 2222, "deploy"), alias.Endpoint));
        Assert.False(preview.HasSkippedSettings);
    }

    [Fact]
    public async Task DiscardsSensitiveOptionsAndBlocksProxyCommandsAndSecondaryRemaps()
    {
        var preview = await DiscoverAsync("""
            Host direct
                HostName direct.test
                IdentityFile /private/key
                StrictHostKeyChecking no
                SetEnv TOKEN=secret
            Host jump
                ProxyJump private@bastion
            Host tunnel
                ProxyCommand run-a-command %h %p
            Host tunnel-alias
                HostName tunnel
            Host shell
                RemoteCommand echo private
            Host outer
                HostName inner
            Host inner
                HostName elsewhere.test
            """);

        Assert.Equal(["direct", "inner"], preview.Aliases.Select(alias => alias.Name), StringComparer.Ordinal);
        Assert.Equal(["IdentityFile", "ProxyCommand", "ProxyJump", "RemoteCommand", "StrictHostKeyChecking"],
            preview.SkippedDirectives, StringComparer.Ordinal);
        Assert.True(preview.HasSkippedSettings);
    }

    [Theory]
    [InlineData("Match exec \"echo should-not-run\"", "Match")]
    [InlineData("Include ~/.ssh/conf.d/*", "Include")]
    public async Task DoesNotExpandOrGuessAtConditionalRoutes(string directive, string keyword)
    {
        var preview = await DiscoverAsync($"Host alias\n User admin\n{directive}\n HostName private.test");
        Assert.Empty(preview.Aliases);
        Assert.Equal(keyword, Assert.Single(preview.SkippedDirectives));
        Assert.True(preview.HasSkippedSettings);
    }

    [Theory]
    [InlineData("HostName %h.example.test")]
    [InlineData("HostName ssh://root@other.test")]
    [InlineData("Port 0")]
    [InlineData("Port 65536")]
    [InlineData("User ${USER}")]
    [InlineData("HostName -oProxyCommand=run")]
    [InlineData("HostName [::1]:8022")]
    [InlineData("HostName \"prod.test\" another")]
    public async Task RejectsUnrepresentableOrInvalidValuesWithoutFallingBackToAlias(string directive)
    {
        var preview = await DiscoverAsync($"Host broken\n {directive}\nHost usable");
        var alias = Assert.Single(preview.Aliases);
        Assert.Equal("usable", alias.Name);
        Assert.Equal("usable", alias.Endpoint.Host);
        Assert.True(preview.HasSkippedSettings);
    }

    [Fact]
    public async Task RejectsOversizedAndInvalidFilesAndHonorsCancellation()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => DiscoverAsync(
            "Host valid\n#" + new string('x', SshConfigDiscovery.MaximumBytes)));
        await using var invalid = new MemoryStream([0xFF]);
        await Assert.ThrowsAsync<DecoderFallbackException>(() =>
            SshConfigDiscovery.ReadAsync(invalid, "local", CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            SshConfigDiscovery.ReadAsync(invalid, "local", new CancellationToken(canceled: true)));
    }

    private static async Task<SshConfigPreview> DiscoverAsync(string text)
    {
        await using var input = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return await SshConfigDiscovery.ReadAsync(input, "local", CancellationToken.None);
    }
}
