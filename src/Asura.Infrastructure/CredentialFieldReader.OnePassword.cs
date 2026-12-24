using System.Text.Json;
using Asura.Application;

namespace Asura.Infrastructure;

public sealed partial class CredentialFieldReader
{
    public async Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (_findExecutable(CredentialFieldProvider.OnePassword) is not { } executable)
            {
                return [];
            }

            var start = OnePasswordStartInfo(executable);
            foreach (var argument in new[] { "account", "list", "--format", "json" })
            {
                start.ArgumentList.Add(argument);
            }

            return await CredentialTool.ExecuteAsync(start, ReadOnlyMemory<byte>.Empty, _timeout,
                128 * 1024, OnePasswordAccounts, token).ConfigureAwait(false) ?? [];
        }
        catch (Exception error) when (IsToolFailure(error))
        {
            token.ThrowIfCancellationRequested();
            return [];
        }
    }

    private static IReadOnlyList<CredentialAccount> OnePasswordAccounts(ReadOnlyMemory<byte> output)
    {
        using var json = JsonDocument.Parse(output);
        var accounts = new Dictionary<string, CredentialAccount>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.EnumerateArray())
        {
            // --account accepts either UUID. A user UUID also distinguishes two
            // sign-ins to the same team and is available with desktop unlock.
            var user = SummaryText(row, "user_uuid", OnePasswordIdLength);
            var id = IsId(user) ? user : SummaryText(row, "account_uuid", OnePasswordIdLength);
            if (!IsId(id))
            {
                continue;
            }

            var email = SummaryText(row, "email", 256);
            var url = SummaryText(row, "url", 256);
            var name = email.Length > 0 && url.Length > 0 ? $"{email} ({url})" : email + url;
            accounts.TryAdd(id, new(id, name.Length == 0 ? id : name));
        }

        return [.. accounts.Values];
    }

    private async Task<CredentialDiscovery> DiscoverOnePasswordAsync(CredentialSearch search, CancellationToken token)
    {
        if (!IsId(search.Source) || search.ByUrl && !IsExactOrigin(search.Query))
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        if (_findExecutable(CredentialFieldProvider.OnePassword) is not { } executable)
        {
            return new(CredentialDiscoveryStatus.MissingTool, []);
        }

        // op item list exposes summaries. Do not pipe them to op item get,
        // request full item JSON or put a search term or visited URL on argv.
        var start = OnePasswordStartInfo(executable);
        foreach (var argument in new[] { "item", "list", "--categories", "Login", "--format", "json", "--account", search.Source })
        {
            start.ArgumentList.Add(argument);
        }

        return await CredentialTool.ExecuteAsync(start, ReadOnlyMemory<byte>.Empty, _timeout, MaximumListingBytes,
            output => OnePasswordEntries(output, search), token).ConfigureAwait(false)
            ?? new(CredentialDiscoveryStatus.SignInRequired, []);
    }

    private static CredentialDiscovery OnePasswordEntries(ReadOnlyMemory<byte> output, CredentialSearch search)
    {
        using var json = JsonDocument.Parse(output);
        var entries = new List<CredentialCandidate>();
        foreach (var row in json.RootElement.EnumerateArray())
        {
            if (!string.Equals(SummaryText(row, "category", 32), "LOGIN", StringComparison.OrdinalIgnoreCase)
                || !row.TryGetProperty("vault", out var vault))
            {
                continue;
            }

            var itemId = SummaryText(row, "id", OnePasswordIdLength);
            var vaultId = SummaryText(vault, "id", OnePasswordIdLength);
            var title = SummaryText(row, "title", 1024);
            var id = vaultId + "/" + itemId;
            if (!IsId(itemId) || !IsId(vaultId) || title.Length == 0
                || search.Entry.Length != 0 && !string.Equals(search.Entry, id, StringComparison.Ordinal))
            {
                continue;
            }

            var username = SummaryText(row, "additional_information", 512);
            var origin = SummaryOrigin(row, search);
            if (search.ByUrl ? origin.Length == 0 :
                !title.Contains(search.Query, StringComparison.OrdinalIgnoreCase)
                && !username.Contains(search.Query, StringComparison.OrdinalIgnoreCase)
                && !origin.Contains(search.Query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            entries.Add(new(id, title, username, origin));
            if (entries.Count > MaximumListingItems)
            {
                return new(CredentialDiscoveryStatus.Unavailable, []);
            }
        }

        return new(CredentialDiscoveryStatus.Success, entries, search.Source);
    }

    private static string SummaryOrigin(JsonElement row, CredentialSearch search)
    {
        var fallback = string.Empty;
        if (row.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Array)
        {
            foreach (var url in urls.EnumerateArray())
            {
                var origin = CredentialDestination.Website(SummaryText(url, "href", 4096))?.Authority;
                if (origin is null || search.ByUrl && !string.Equals(search.Query, origin, StringComparison.Ordinal))
                {
                    continue;
                }

                if (search.ByUrl || url.TryGetProperty("primary", out var primary) && primary.ValueKind == JsonValueKind.True)
                {
                    return origin;
                }

                if (fallback.Length == 0)
                {
                    fallback = origin;
                }
            }
        }

        return fallback;
    }

    private static string SummaryText(JsonElement row, string field, int limit) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(field, out var property)
        && property.ValueKind == JsonValueKind.String && property.GetString() is { } text && DirectoryText(text, limit)
            ? text : string.Empty;

    private static bool IsExactOrigin(string? value) =>
        value is { Length: > 0 and <= 512 }
        && string.Equals(CredentialDestination.Website(value)?.Authority, value, StringComparison.Ordinal);
}
