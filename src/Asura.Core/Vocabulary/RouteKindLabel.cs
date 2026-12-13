namespace Asura.Core.Vocabulary;

/// <summary>
/// The name of each <see cref="NetworkConnectionKind"/> as a person reads it:
/// the VPN products as their makers write them, and Proxy from the
/// vocabulary. It lives in Core so that route errors raised below the
/// presentation layer name a kind the same way the route editor does.
/// </summary>
public static class RouteKindLabel
{
    /// <summary>The name of <paramref name="kind"/>.</summary>
    public static string For(NetworkConnectionKind kind) => kind switch
    {
        NetworkConnectionKind.Proxy => ConnectionsText.RouteKindProxy,
        NetworkConnectionKind.WireGuard => "WireGuard",
        NetworkConnectionKind.OpenVpn => "OpenVPN",
        NetworkConnectionKind.AnyConnect => "AnyConnect",
        NetworkConnectionKind.Tailscale => "Tailscale",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
