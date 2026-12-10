using System.Net.Sockets;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Renci.SshNet.Common;

namespace Asura.Files;

/// <summary>
/// Turns an SSH tunnel failure into a sentence people can act on. The library's
/// own message names sockets, algorithms, and error numbers, so it goes to
/// diagnostics instead of the screen.
/// </summary>
internal static class SshTunnelFailureText
{
    public const string BrowserRoute = "browser";

    public const string DatabaseTunnel = "database";

    public static string Describe(string what, ConnectionProfile connection, Exception exception)
    {
        SecretSafeDiagnosticProjection.WriteTrace("ssh.tunnel.open-failed", exception);
        var reason = exception switch
        {
            SshAuthenticationException =>
                ConnectionsText.SshTunnelCredentialsRejected,
            SshOperationTimeoutException or SocketException or SshConnectionException =>
                ConnectionsText.SshTunnelNoResponse,
            _ => ConnectionsText.SshTunnelRetry,
        };
        return $"{ConnectionsText.SshTunnelOpenFailed(what, connection.Name)} {reason}";
    }
}
