using System.Text.Json;
using Asura.Application;

namespace Asura.Infrastructure;

internal sealed partial class BitwardenCli
{
    private sealed record Status(string State, string? Server, string? Account, string? Email)
    {
        public override string ToString() => State;
    }

    private static readonly JsonDocumentOptions Json = new() { AllowDuplicateProperties = false, MaxDepth = 16 };

    private static Status? ReadStatus(ReadOnlyMemory<byte> bytes)
    {
        using var document = JsonDocument.Parse(bytes, Json);
        var value = document.RootElement;
        if (Text(value, "status") is not ("unauthenticated" or "locked" or "unlocked") ||
            !value.TryGetProperty("serverUrl", out var server) || server.ValueKind is not (JsonValueKind.Null or JsonValueKind.String))
        {
            return null;
        }

        var state = Text(value, "status")!;
        var id = Text(value, "userId");
        var email = Text(value, "userEmail");
        if (state is "unauthenticated")
        {
            return id is null && email is null ? new(state, server.GetString(), null, null) : null;
        }

        return server.GetString() is { } url && id is not null && BitwardenAccount.Create(url, id) is { } account
            ? new(state, url, account, email)
            : null;
    }

    // bw returns expanded items, including secrets, even for a search. Parse
    // the zeroed-on-return UTF-8 buffer in place. Never turn secret fields
    // into strings, log them or return the JSON document to the UI.
    private static List<CredentialCandidate>? ReadCandidates(ReadOnlyMemory<byte> bytes, string? exactOrigin, bool browse)
    {
        using var document = JsonDocument.Parse(bytes, Json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var entries = new List<CredentialCandidate>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (TryLogin(item, out var login, out var id)
                && (HasField(login, "password") || HasField(login, "totp"))
                && Text(item, "name") is { Length: > 0 and <= 120 } title
                && !string.IsNullOrWhiteSpace(title) && !title.Any(char.IsControl))
            {
                var username = Text(login, "username") ?? string.Empty;
                var origin = GetOrigin(login, exactOrigin);
                if (username.Length > 512 || username.Any(char.IsControl) || (exactOrigin is not null && origin.Length == 0))
                {
                    continue;
                }

                var candidate = new CredentialCandidate(id, title, username, origin);
                entries.Add(browse ? candidate with
                {
                    HasPassword = HasField(login, "password"),
                    HasCode = HasField(login, "totp"),
                } : candidate);
                if (!browse && entries.Count == 100)
                {
                    break;
                }
            }
        }

        return entries;
    }

    private static string? VerifyItem(ReadOnlyMemory<byte> bytes, CredentialFieldRequest request)
    {
        using var document = JsonDocument.Parse(bytes, Json);
        return TryLogin(document.RootElement, out var login, out var id)
            && string.Equals(id, request.Entry, StringComparison.Ordinal)
            && (request.Origin is null || GetOrigin(login, request.Origin).Length != 0)
            && HasField(login, request.Field == CredentialFieldKind.Password ? "password" : "totp")
            ? id : null;
    }

    private static bool TryLogin(JsonElement item, out JsonElement login, out string id)
    {
        login = default;
        id = Text(item, "id") ?? string.Empty;
        return IsItemId(id)
            && Number(item, "type") == 1 && Number(item, "reprompt") == 0
            && (!item.TryGetProperty("viewPassword", out var view) || view.ValueKind == JsonValueKind.True)
            && (!item.TryGetProperty("deletedDate", out var deleted) || deleted.ValueKind == JsonValueKind.Null)
            && item.TryGetProperty("login", out login) && login.ValueKind == JsonValueKind.Object;
    }

    private static bool IsItemId(string id) =>
        Guid.TryParseExact(id, "D", out var uuid) && uuid != Guid.Empty
        && string.Equals(uuid.ToString("D"), id, StringComparison.Ordinal);

    private static string GetOrigin(JsonElement login, string? exactOrigin)
    {
        if (login.TryGetProperty("uris", out var uris) && uris.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in uris.EnumerateArray())
            {
                if (Text(entry, "uri") is { Length: <= 4096 } uri
                    && !uri.Any(char.IsControl)
                    && CredentialDestination.Website(uri) is { } destination
                    && (exactOrigin is null || string.Equals(destination.Authority, exactOrigin, StringComparison.Ordinal)))
                {
                    return destination.Authority;
                }
            }
        }

        return string.Empty;
    }

    private static bool HasField(JsonElement login, string key) =>
        login.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String && !field.ValueEquals("");

    private static string? Text(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var text)
        && text.ValueKind == JsonValueKind.String ? text.GetString() : null;

    private static int? Number(JsonElement value, string key) =>
        value.TryGetProperty(key, out var number) && number.ValueKind == JsonValueKind.Number
        && number.TryGetInt32(out var result) ? result : null;
}
