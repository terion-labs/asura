using System.Text;
using Asura.Application;
using Asura.Core;
using Npgsql;

namespace Asura.Databases.Tests;

public sealed class PostgresCredentialTestTests
{
    private const string Direct = "Host=db.example.invalid;Database=orders;Username=reader";
    private const string Marker = "  synthetic;pwd=é漢字\n  ";

    [Theory]
    [InlineData(Direct + ";Password=embedded")]
    [InlineData(Direct + ";PWD=")]
    [InlineData(Direct + ";Passfile=other")]
    [InlineData(Direct + ";Server=db.example.invalid")]
    [InlineData(Direct + ";Host=other")]
    [InlineData(Direct + ";user id=reader")]
    [InlineData(Direct + ";SSL Mode=Require")]
    [InlineData(Direct + ";SSL Certificate=client")]
    [InlineData(Direct + ";Root Certificate=other")]
    [InlineData(Direct + ";RequireAuth=Password")]
    [InlineData(Direct + ";Options=-c search_path=test")]
    [InlineData(Direct + ";Pooling=true")]
    [InlineData(Direct + ";Port=65536")]
    [InlineData(Direct + ";Port=0")]
    [InlineData("Host=a,b;Database=app;Username=reader")]
    [InlineData("Host=db:5433;Database=app;Username=reader")]
    [InlineData("Host=/tmp;Database=app;Username=reader")]
    [InlineData("Host=127.1;Database=app;Username=reader")]
    [InlineData("Host=db;Database=app")]
    [InlineData("Host=db;Username=reader")]
    [InlineData("Host=db;Username=reader;Database=orders\0other")]
    [InlineData("postgresql://reader@db/orders")]
    public void Rejects_fallback_ambiguous_or_unsupported_settings(string text)
    {
        var test = new PostgresCredentialTest(NeverOpenAsync, () => false);
        Assert.Null(test.Describe(Profile(text), "panel", 1));
    }

    [Fact]
    public void Rejects_ambient_settings_stored_secrets_other_drivers_and_routes()
    {
        var test = new PostgresCredentialTest(NeverOpenAsync, () => false);
        Assert.Null(test.Describe(Profile(Direct, driver: "cockroach"), "panel", 1));
        Assert.Null(test.Describe(Profile(Direct, secret: SecretRef.New()), "panel", 1));
        Assert.Null(test.Describe(Profile(Direct, tunnel: new("via")), "panel", 1));
        Assert.Null(new PostgresCredentialTest(NeverOpenAsync, () => true).Describe(Profile(Direct), "panel", 1));
    }

    [Fact]
    public async Task Single_open_uses_the_approved_target_and_only_one_password_callback()
    {
        var opened = 0;
        var checks = 0;
        var test = new PostgresCredentialTest(async (settings, provide, token) =>
        {
            opened++;
            var actual = new NpgsqlConnectionStringBuilder(settings.ConnectionString);
            Assert.Equal("db.example.invalid", actual.Host);
            Assert.Equal(5543, actual.Port);
            Assert.Equal("orders", actual.Database);
            Assert.Equal("reader", actual.Username);
            Assert.Equal(SslMode.VerifyFull, actual.SslMode);
            Assert.Equal(GssEncryptionMode.Disable, actual.GssEncryptionMode);
            Assert.Equal("ScramSHA256", actual.RequireAuth);
            Assert.False(actual.Pooling);
            Assert.False(actual.Enlist);
            Assert.Null(actual.Password);
            Assert.Null(actual.Passfile);
            Assert.Null(actual.SslCertificate);
            Assert.Null(actual.RootCertificate);
            Assert.Equal(Marker, await provide(actual, token));
            Assert.DoesNotContain(Marker, settings.ConnectionString, StringComparison.Ordinal);
        }, () => false);
        var target = test.Describe(Profile(Direct + ";Port=5543;SSL Mode=VerifyFull"), "panel", 1);
        Assert.NotNull(target);
        using var material = SecretMaterial.CopyFrom(Encoding.UTF8.GetBytes(Marker));
        Assert.True(await test.TestAsync(target, material, _ =>
        {
            checks++;
            return ValueTask.FromResult(true);
        }, CancellationToken.None));
        Assert.Equal(1, opened);
        Assert.Equal(3, checks);
        Assert.False(material.IsDisposed);
        Assert.DoesNotContain("reader", target.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("no challenge")]
    [InlineData("second challenge")]
    [InlineData("permission withdrawn")]
    [InlineData("cancelled")]
    [InlineData("host")]
    [InlineData("user")]
    [InlineData("tls")]
    [InlineData("auth")]
    [InlineData("passfile")]
    [InlineData("exception")]
    public async Task Refuses_fallback_changed_settings_repeat_use_and_provider_failures(string scenario)
    {
        using var source = new CancellationTokenSource();
        var allowed = true;
        var releases = 0;
        var test = new PostgresCredentialTest(async (settings, provide, token) =>
        {
            switch (scenario)
            {
                case "no challenge": return;
                case "permission withdrawn": allowed = false; break;
                case "cancelled": await source.CancelAsync(); break;
                case "host": settings.Host = "other.invalid"; break;
                case "user": settings.Username = "other"; break;
                case "tls": settings.SslMode = SslMode.Disable; break;
                case "auth": settings.RequireAuth = "Password"; break;
                case "passfile": settings.Passfile = "other"; break;
                case "exception": throw new InvalidOperationException(Marker);
            }
            _ = await provide(settings, token);
            releases++;
            _ = await provide(settings, token);
            releases++;
        }, () => false);
        var target = test.Describe(Profile(Direct), "panel", 1);
        Assert.NotNull(target);
        Assert.Equal(5432, target.Port);
        using var material = SecretMaterial.CopyFrom("fixture"u8);
        Assert.False(await test.TestAsync(target, material, _ => ValueTask.FromResult(allowed), source.Token));
        Assert.Equal(scenario is "second challenge" ? 1 : 0, releases);
    }

    [Fact]
    public async Task A_forged_target_or_revoked_authorization_never_opens_a_socket()
    {
        var opened = false;
        var test = new PostgresCredentialTest((_, _, _) =>
        {
            opened = true;
            return Task.CompletedTask;
        }, () => false);
        var target = test.Describe(Profile(Direct), "panel", 1);
        Assert.NotNull(target);
        using var material = SecretMaterial.CopyFrom("fixture"u8);
        Assert.False(await test.TestAsync(target with { Host = "changed" }, material, _ => ValueTask.FromResult(true), CancellationToken.None));
        Assert.False(await test.TestAsync(target, material, _ => ValueTask.FromResult(false), CancellationToken.None));
        Assert.False(opened);
    }

    private static DatabaseConnectionProfile Profile(
        string text, string driver = "postgres", SecretRef? secret = null, ConnectionId? tunnel = null) =>
        new(DatabaseConnectionProfileId.New(), 1, "Synthetic", driver, text, secret, tunnel);

    private static Task NeverOpenAsync(
        NpgsqlConnectionStringBuilder settings,
        Func<NpgsqlConnectionStringBuilder, CancellationToken, ValueTask<string>> providePassword,
        CancellationToken cancellationToken) => throw new InvalidOperationException();
}
