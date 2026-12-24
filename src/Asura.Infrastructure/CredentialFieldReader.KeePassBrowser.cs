using System.Security.Cryptography;
using System.Text.Json;
using Asura.Application;

namespace Asura.Infrastructure;

public sealed partial class CredentialFieldReader
{
    private static bool IsBrowserSource(string value) =>
        value.Length == 64 && value.All(char.IsAsciiHexDigitLower);

    private static bool IsBrowserEntry(string value) =>
        value.Length == 32 && Guid.TryParseExact(value, "N", out var id) && id != Guid.Empty;

    private async Task<CredentialDiscovery> DiscoverBrowserAsync(CredentialSearch search,
        SecretMaterial? session, CancellationToken token)
    {
        var pairing = search.Source.Length == 0 && search.Query.Length == 0 && session is null;
        if (!pairing && (session is null || !search.ByUrl || !IsExactOrigin(search.Query) || !IsBrowserSource(search.Source)))
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        if (_findExecutable(CredentialFieldProvider.KeePassBrowser) is not { } path
            || KeePassBrowserSodium.Instance is not { } sodium)
        {
            return new(CredentialDiscoveryStatus.MissingTool, []);
        }

        try
        {
            return await KeePassBrowserProtocol.RunAsync(CreateStartInfo(path), sodium, _timeout,
                (channel, ct) => BrowseBrowserAsync(channel, search, session, ct), token).ConfigureAwait(false);
        }
        catch (KeePassBrowserError error)
        {
            return error.Code switch
            {
                "1" or "6" => new(CredentialDiscoveryStatus.UnlockFailed, []),
                "8" => new(CredentialDiscoveryStatus.AccountChanged, []),
                "15" when !pairing => new(CredentialDiscoveryStatus.Success, [], search.Source),
                _ => new(CredentialDiscoveryStatus.Unavailable, []),
            };
        }
    }

    private async Task<SecretMaterial?> ReadBrowserAsync(CredentialFieldRequest request, SecretMaterial association,
        CancellationToken token)
    {
        if (_findExecutable(CredentialFieldProvider.KeePassBrowser) is not { } path
            || KeePassBrowserSodium.Instance is not { } sodium)
        {
            return null;
        }

        return await KeePassBrowserProtocol.RunAsync(CreateStartInfo(path), sodium, _timeout,
            (channel, ct) => BrowserFieldAsync(channel, request, association, ct), token).ConfigureAwait(false);
    }

    internal static async Task<CredentialDiscovery> BrowseBrowserAsync(KeePassBrowserProtocol channel,
        CredentialSearch search, SecretMaterial? association, CancellationToken token)
    {
        await channel.ConnectAsync(token).ConfigureAwait(false);
        if (association is null)
        {
            return await PairBrowserAsync(channel, token).ConfigureAwait(false);
        }

        using var reply = await BrowserLoginsAsync(channel, search.Source, search.Query, association, token).ConfigureAwait(false);
        var result = new List<CredentialCandidate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in reply.Root.GetProperty("entries").EnumerateArray())
        {
            var id = SummaryText(entry, "uuid", 32);
            var title = SummaryText(entry, "name", 1024);
            if (title.Length == 0 || !IsBrowserEntry(id) || BrowserExpired(entry))
            {
                continue;
            }
            if (!seen.Add(id))
            {
                return new(CredentialDiscoveryStatus.Unavailable, []);
            }

            // KeePassXC decides which suggestions to return for the supplied
            // origin. It does not disclose the saved URL with those suggestions.
            result.Add(new(id, title, SummaryText(entry, "login", 512), search.Query));
        }
        return new(CredentialDiscoveryStatus.Success, result, search.Source);
    }

    private static bool BrowserExpired(JsonElement entry) =>
        entry.TryGetProperty("expired", out var value) && (value.ValueKind == JsonValueKind.True
            || value.ValueKind == JsonValueKind.String && value.ValueEquals("true"));

    internal static async Task<SecretMaterial?> BrowserFieldAsync(KeePassBrowserProtocol channel,
        CredentialFieldRequest request, SecretMaterial association, CancellationToken token)
    {
        await channel.ConnectAsync(token).ConfigureAwait(false);
        using var reply = await BrowserLoginsAsync(channel, request.Source, request.Origin!, association, token).ConfigureAwait(false);
        var entries = reply.Root.GetProperty("entries");
        var match = -1;
        for (var i = 0; i < entries.GetArrayLength(); i++)
        {
            if (!entries[i].GetProperty("uuid").ValueEquals(request.Entry))
            {
                continue;
            }
            if (match != -1 || BrowserExpired(entries[i]))
            {
                return null;
            }
            match = i;
        }
        if (match == -1)
        {
            return null;
        }
        if (request.Field == CredentialFieldKind.Password)
        {
            return reply.ReadField(request, match);
        }

        // get-totp is UUID-only and can search other open databases. Require
        // agreement with the code in this origin's authenticated login result.
        using var expectedCode = reply.ReadField(request, match);
        if (expectedCode is null)
        {
            return null;
        }
        using var code = await channel.RequestAsync("get-totp", writer =>
            writer.WriteString("uuid", request.Entry), token).ConfigureAwait(false);
        using var actualCode = code.ReadField(request);
        if (actualCode is null || !SameCode(expectedCode, actualCode)
            || !string.Equals(await DatabaseHashAsync(channel, token).ConfigureAwait(false), request.Source, StringComparison.Ordinal))
        {
            return null;
        }
        return actualCode.Clone();
    }

    private static bool SameCode(SecretMaterial expected, SecretMaterial actual)
    {
        Span<byte> first = stackalloc byte[8];
        Span<byte> second = stackalloc byte[8];
        try
        {
            expected.CopyTo(first);
            actual.CopyTo(second);
            return CryptographicOperations.FixedTimeEquals(first[..expected.Length], second[..actual.Length]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(first);
            CryptographicOperations.ZeroMemory(second);
        }
    }

    private static async Task<string> DatabaseHashAsync(KeePassBrowserProtocol channel, CancellationToken token)
    {
        using var reply = await channel.RequestAsync("get-databasehash", null, token).ConfigureAwait(false);
        var hash = SummaryText(reply.Root, "hash", 64);
        return IsBrowserSource(hash) ? hash : throw new InvalidDataException();
    }

    private static async Task<CredentialDiscovery> PairBrowserAsync(KeePassBrowserProtocol channel, CancellationToken token)
    {
        var hash = await DatabaseHashAsync(channel, token).ConfigureAwait(false);
        var key = channel.CreateIdentificationKey();
        try
        {
            using var reply = await channel.RequestAsync("associate", writer =>
            {
                writer.WriteBase64String("key", channel.PublicKey);
                writer.WriteBase64String("idKey", key);
            }, token).ConfigureAwait(false);

            var id = SummaryText(reply.Root, "id", 512);
            if (id.Length == 0 || !reply.Root.GetProperty("hash").ValueEquals(hash))
            {
                return new(CredentialDiscoveryStatus.AccountChanged, []);
            }
            await TestAssociationAsync(channel, hash, id, key, token).ConfigureAwait(false);
            var opaque = SecretMaterial.TakeOwnership(KeePassBrowserProtocol.JsonBody(writer =>
            {
                writer.WriteString("hash", hash);
                writer.WriteString("id", id);
                writer.WriteBase64String("key", key);
            }));
            return new(CredentialDiscoveryStatus.Success, [], hash, opaque);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static async Task TestAssociationAsync(KeePassBrowserProtocol channel, string hash, string id, byte[] key,
        CancellationToken token)
    {
        using var reply = await channel.RequestAsync("test-associate", writer =>
        {
            writer.WriteString("id", id);
            writer.WriteBase64String("key", key);
        }, token).ConfigureAwait(false);
        VerifyAssociation(reply.Root, hash, id);
    }

    private static void VerifyAssociation(JsonElement root, string hash, string id)
    {
        if (!root.GetProperty("hash").ValueEquals(hash) || !root.GetProperty("id").ValueEquals(id))
        {
            throw new KeePassBrowserError("8");
        }
    }

    private static async Task<KeePassBrowserReply> BrowserLoginsAsync(KeePassBrowserProtocol channel,
        string hash, string origin, SecretMaterial association, CancellationToken token)
    {
        using var material = new KeePassBrowserReply(SecretVaultBuffers.Copy(association));
        var id = SummaryText(material.Root, "id", 512);
        if (!IsExactOrigin(origin) || id.Length == 0 || !material.Root.GetProperty("hash").ValueEquals(hash)
            || !string.Equals(await DatabaseHashAsync(channel, token).ConfigureAwait(false), hash, StringComparison.Ordinal))
        {
            throw new KeePassBrowserError("8");
        }

        var key = material.Root.GetProperty("key").GetBytesFromBase64();
        try
        {
            if (key.Length != KeePassBrowserSodium.KeyLength)
            {
                throw new InvalidDataException();
            }
            await TestAssociationAsync(channel, hash, id, key, token).ConfigureAwait(false);
            var reply = await channel.RequestAsync("get-logins", writer =>
            {
                writer.WriteString("id", id);
                writer.WriteString("url", origin);
                writer.WriteString("submitUrl", origin);
                writer.WriteStartArray("keys");
                writer.WriteStartObject();
                writer.WriteString("id", id);
                writer.WriteBase64String("key", key);
                writer.WriteEndObject();
                writer.WriteEndArray();
            }, token).ConfigureAwait(false);
            try
            {
                VerifyAssociation(reply.Root, hash, id);
                return reply;
            }
            catch
            {
                reply.Dispose();
                throw;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
