namespace Asura.Application;

/// <summary>An enrolled CLI account is distinct from a legacy web vault link.</summary>
public static class BitwardenAccount
{
    public const string UnitedStates = "https://vault.bitwarden.com";
    public const string Europe = "https://vault.bitwarden.eu";

    public static string? Create(string server, string userId) =>
        server is UnitedStates or Europe && Guid.TryParseExact(userId, "D", out var id) && id != Guid.Empty
            ? server + "/" + id.ToString("D") : null;

    public static bool TryParse(string source, out string server, out string userId)
    {
        server = userId = string.Empty;
        if (source is not { Length: > 37 } || source[^37] != '/'
            || !string.Equals(Create(source[..^37], source[^36..]), source, StringComparison.Ordinal))
        {
            return false;
        }

        server = source[..^37];
        userId = source[^36..];
        return true;
    }
}
