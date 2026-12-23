namespace Asura.Application;

/// <summary>
/// Bitwarden's web vault routes item links through the fragment. Accept only
/// the two hosted vaults and the view action. Never navigate to pasted text.
/// </summary>
public static class BitwardenItemLink
{
    private const string UnitedStates = "https://vault.bitwarden.com";
    private const string Europe = "https://vault.bitwarden.eu";
    private const string ItemPath = "/#/vault?itemId=";
    private const string ViewAction = "&action=view";

    public static Uri? Create(string source, string entry)
    {
        var prefix = source switch
        {
            UnitedStates => UnitedStates + ItemPath,
            Europe => Europe + ItemPath,
            _ => null,
        };

        return prefix is not null && ItemId(entry) is { } id
            ? new Uri(prefix + id, UriKind.Absolute)
            : null;
    }

    public static bool TryParse(string? link, out string source, out string entry)
    {
        source = string.Empty;
        entry = string.Empty;
        if (link is null)
        {
            return false;
        }

        // Check the literal prefix before parsing. URI normalization would accept
        // redundant authority, path and escaping forms that the web vault never emits.
        var origin = link.StartsWith(UnitedStates + ItemPath, StringComparison.Ordinal) ? UnitedStates
            : link.StartsWith(Europe + ItemPath, StringComparison.Ordinal) ? Europe : null;
        if (origin is null)
        {
            return false;
        }

        var value = link.AsSpan(origin.Length + ItemPath.Length);
        if (value.EndsWith(ViewAction, StringComparison.Ordinal))
        {
            value = value[..^ViewAction.Length];
        }

        if (ItemId(value) is not { } id)
        {
            return false;
        }

        source = origin;
        entry = id;
        return true;
    }

    private static string? ItemId(ReadOnlySpan<char> value)
    {
        if (value.Length != 36 || !Guid.TryParseExact(value, "D", out var id) || id == Guid.Empty)
        {
            return null;
        }

        var canonical = id.ToString("D");
        return value.Equals(canonical, StringComparison.OrdinalIgnoreCase) ? canonical : null;
    }
}
