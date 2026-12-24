using System.Security.Cryptography;
using System.Text.Json;
using Asura.Application;

namespace Asura.Infrastructure.Tests;

public sealed class KeePassBrowserTests
{
    private const string Origin = "https://login.example.test:8443";
    private const string Entry = "0123456789abcdef0123456789abcdef";
    private static readonly string Hash = new('a', 64);
    private static readonly CredentialFieldRequest Request = new(CredentialFieldProvider.KeePassBrowser,
        CredentialFieldKind.Password, Hash, Entry)
    { Origin = Origin };

    [Fact]
    public async Task Registration_allows_locator_only_but_field_use_requires_an_exact_origin_and_association()
    {
        var reader = new CredentialFieldReader(_ => throw new Xunit.Sdk.XunitException("unexpected launch"), TimeSpan.FromSeconds(1));
        Assert.True(reader.CanRead(Request));
        Assert.True(reader.CanRead(Request with { Origin = null }));
        Assert.False(reader.CanRead(Request with { Source = Hash[1..] }));
        Assert.False(reader.CanRead(Request with { Source = Hash[1..] + "g" }));
        Assert.False(reader.CanRead(Request with { Entry = Guid.Empty.ToString("N") }));
        Assert.False(reader.CanRead(Request with { Entry = Guid.NewGuid().ToString("D") }));
        using var pairing = SecretMaterial.CopyFrom("fake"u8);
        Assert.Null(await reader.ReadAsync(Request with { Origin = null }, pairing, CancellationToken.None));
        Assert.Null(await reader.ReadAsync(Request, null, CancellationToken.None));
        foreach (var value in new[] { "", "site", "http://login.example.test", Origin + "/", Origin + "?a", Origin + "#test", "https://user@example.test" })
        {
            Assert.False(reader.CanRead(Request with { Origin = value }));
            var search = new CredentialSearch(Request.Provider, Hash, value, ByUrl: true);
            using var result = await reader.DiscoverAsync(search, null, null, pairing, CancellationToken.None);
            Assert.Equal(CredentialDiscoveryStatus.Unavailable, result.Status);
            Assert.Null(await reader.ReadAsync(Request with { Origin = value }, pairing, CancellationToken.None));
        }
        using var bulk = await reader.DiscoverAsync(new(Request.Provider, Hash, Origin), null, null, pairing, CancellationToken.None);
        Assert.Empty(bulk.Entries);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, bulk.Status);
    }

    [Fact]
    public async Task Native_frames_are_little_endian_bounded_and_complete()
    {
        using var input = new MemoryStream();
        using var output = new MemoryStream([3, 0, 0, 0, 5, 6, 7]);
        Assert.Equal([5, 6, 7], await KeePassBrowserProtocol.ExchangeAsync(input, output, [8, 9], CancellationToken.None));
        Assert.Equal([2, 0, 0, 0, 8, 9], input.ToArray());
        using var oversized = new MemoryStream([1, 0, 16, 0]);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            KeePassBrowserProtocol.ExchangeAsync(input, oversized, [1], CancellationToken.None));
        using var truncated = new MemoryStream([3, 0, 0, 0, 7]);
        await Assert.ThrowsAsync<EndOfStreamException>(() =>
            KeePassBrowserProtocol.ExchangeAsync(input, truncated, [1], CancellationToken.None));
    }

    [Fact]
    public void Reply_only_extracts_the_selected_field_from_its_own_object_and_clears_the_buffer()
    {
        var bytes = """{"password":"wrong","entries":[{"password":"first"},{"nested":{"password":"wrong"},"password":"\u0061b\"c","totp":"001234"},{"password":"\n"}]}"""u8.ToArray();
        using (var reply = new KeePassBrowserReply(bytes))
        {
            using var password = reply.ReadField(Request, 1);
            Assert.NotNull(password);
            Assert.True(SecretVaultBuffers.Copy(password).AsSpan().SequenceEqual("ab\"c"u8));
            using var code = reply.ReadField(Request with { Field = CredentialFieldKind.OneTimeCode }, 1);
            Assert.NotNull(code);
            Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("001234"u8));
            Assert.Null(reply.ReadField(Request, 2));
            Assert.Null(reply.ReadField(Request, 3));
        }
        Assert.True(bytes.AsSpan().IndexOfAnyExcept((byte)0) < 0);
    }

    [Fact]
    public async Task Encrypted_pairing_lookup_and_per_field_review_are_bound_to_the_database_origin_and_entry()
    {
        if (KeePassBrowserSodium.Instance is not { } sodium) { return; }
        using var host = new FixtureHost(sodium);
        using var pair = await host.PairAsync();
        Assert.Equal(CredentialDiscoveryStatus.Success, pair.Status);
        Assert.Equal(Hash, pair.Source);
        Assert.Empty(pair.Entries);
        Assert.NotNull(pair.Session);
        Assert.Equal(["change-public-keys", "get-databasehash", "associate", "test-associate"], host.Actions);
        using var listed = await host.ListAsync(pair.Session);
        Assert.Equal(new CredentialCandidate(Entry, "Example", "alice", Origin), Assert.Single(listed.Entries));
        Assert.Null(listed.Session);
        using var found = await host.ReadAsync(Request, pair.Session);
        Assert.NotNull(found);
        Assert.True(SecretVaultBuffers.Copy(found).AsSpan().SequenceEqual("fixture password"u8));
        Assert.DoesNotContain("get-totp", host.Actions, StringComparer.Ordinal);
        using var code = await host.ReadAsync(Request with { Field = CredentialFieldKind.OneTimeCode }, pair.Session);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("012345"u8));
        Assert.Equal(["get-totp", "get-databasehash"], host.Actions.TakeLast(2), StringComparer.Ordinal);
        Assert.Null(await host.ReadAsync(Request with { Entry = new string('a', 32) }, pair.Session));
        host.Code = "999999";
        Assert.Null(await host.ReadAsync(Request with { Field = CredentialFieldKind.OneTimeCode }, pair.Session));
        host.Database = new string('b', 64);
        var error = await Assert.ThrowsAsync<KeePassBrowserError>(() => host.ListAsync(pair.Session));
        Assert.Equal("8", error.Code);
        Assert.Equal("get-databasehash", host.Actions[^1]);
    }

    [Fact]
    public async Task Rejects_unexpected_nonces_and_a_failed_authenticated_reply()
    {
        if (KeePassBrowserSodium.Instance is not { } sodium) { return; }
        using var host = new FixtureHost(sodium) { WrongNonce = true };
        await Assert.ThrowsAsync<InvalidDataException>(() => host.PairAsync());
        host.WrongNonce = false;
        host.BadEnvelope = true;
        await Assert.ThrowsAsync<CryptographicException>(() => host.PairAsync());
    }

    // This in-process peer uses the native libsodium implementation and a
    // disposable identity. It never launches a proxy or consults a user's vault.
    private sealed class FixtureHost : IDisposable
    {
        private readonly KeePassBrowserSodium _sodium;
        private readonly byte[] _secret = new byte[KeePassBrowserSodium.KeyLength];
        private readonly byte[] _public;
        private byte[] _client = [];
        private byte[] _association = [];
        internal List<string> Actions { get; } = [];
        internal string Database { get; set; } = Hash;
        internal string Code { get; set; } = "012345";
        internal bool WrongNonce { get; set; }
        internal bool BadEnvelope { get; set; }

        internal FixtureHost(KeePassBrowserSodium sodium)
        {
            _sodium = sodium;
            _public = sodium.Generate(_secret);
        }

        public void Dispose() => CryptographicOperations.ZeroMemory(_secret);

        internal Task<CredentialDiscovery> PairAsync() => ListAsync(null);

        internal async Task<CredentialDiscovery> ListAsync(SecretMaterial? association)
        {
            using var channel = new KeePassBrowserProtocol(_sodium, ExchangeAsync);
            var search = association is null ? new CredentialSearch(Request.Provider, "", "") :
                new CredentialSearch(Request.Provider, Hash, Origin, ByUrl: true);
            return await CredentialFieldReader.BrowseBrowserAsync(channel, search, association, CancellationToken.None);
        }

        internal async Task<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial association)
        {
            using var channel = new KeePassBrowserProtocol(_sodium, ExchangeAsync);
            return await CredentialFieldReader.BrowserFieldAsync(channel, request, association, CancellationToken.None);
        }

        private Task<byte[]> ExchangeAsync(byte[] data, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using var document = JsonDocument.Parse(data);
            var frame = document.RootElement;
            var nonce = frame.GetProperty("nonce").GetBytesFromBase64();
            var responseNonce = WrongNonce ? nonce : _sodium.NextNonce(nonce);
            var action = frame.GetProperty("action").GetString()!;
            Actions.Add(action);
            Assert.Equal(24, frame.GetProperty("clientID").GetBytesFromBase64().Length);
            if (string.Equals(action, "change-public-keys", StringComparison.Ordinal))
            {
                _client = frame.GetProperty("publicKey").GetBytesFromBase64();
                return Task.FromResult(KeePassBrowserProtocol.JsonBody(writer =>
                {
                    writer.WriteString("action", action);
                    writer.WriteString("success", "true");
                    writer.WriteBase64String("nonce", responseNonce);
                    writer.WriteBase64String("publicKey", _public);
                }));
            }

            var cipher = frame.GetProperty("message").GetBytesFromBase64();
            using var message = new KeePassBrowserReply(_sodium.Transform(false, cipher, nonce, _client, _secret));
            Assert.Equal(action, message.Root.GetProperty("action").GetString());
            var content = KeePassBrowserProtocol.JsonBody(writer =>
            {
                writer.WriteString("success", "true");
                writer.WriteBase64String("nonce", responseNonce);
                Respond(action, message.Root, writer);
            });
            var encrypted = _sodium.Transform(true, content, responseNonce, _client, _secret);
            if (BadEnvelope)
            {
                encrypted[0] ^= 1;
            }
            return Task.FromResult(KeePassBrowserProtocol.JsonBody(writer =>
            {
                writer.WriteString("action", action);
                writer.WriteBase64String("nonce", responseNonce);
                writer.WriteBase64String("message", encrypted);
            }));
        }

        private void Respond(string action, JsonElement message, Utf8JsonWriter writer)
        {
            if (string.Equals(action, "get-totp", StringComparison.Ordinal))
            {
                Assert.Equal(Entry, message.GetProperty("uuid").GetString());
                writer.WriteString("totp", Code);
                return;
            }
            writer.WriteString("hash", Database);
            writer.WriteString("id", "Fixture association");
            switch (action)
            {
                case "get-databasehash":
                    return;
                case "associate":
                    Assert.Equal(_client, message.GetProperty("key").GetBytesFromBase64());
                    _association = message.GetProperty("idKey").GetBytesFromBase64();
                    Assert.NotEqual(_client, _association);
                    return;
                case "test-associate":
                    Assert.Equal(_association, message.GetProperty("key").GetBytesFromBase64());
                    Assert.Equal("Fixture association", message.GetProperty("id").GetString());
                    return;
                case "get-logins":
                    Assert.Equal(Origin, message.GetProperty("url").GetString());
                    Assert.Equal(Origin, message.GetProperty("submitUrl").GetString());
                    var key = Assert.Single(message.GetProperty("keys").EnumerateArray());
                    Assert.Equal(_association, key.GetProperty("key").GetBytesFromBase64());
                    Assert.Equal("Fixture association", key.GetProperty("id").GetString());
                    writer.WriteStartArray("entries");
                    writer.WriteStartObject();
                    writer.WriteString("uuid", Entry);
                    writer.WriteString("name", "Example");
                    writer.WriteString("login", "alice");
                    writer.WriteString("password", "fixture password");
                    writer.WriteString("totp", "012345");
                    writer.WriteEndObject();
                    writer.WriteEndArray();
                    return;
                default:
                    throw new InvalidOperationException();
            }
        }
    }
}
