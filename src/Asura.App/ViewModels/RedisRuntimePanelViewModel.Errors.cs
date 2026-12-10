using System.Net.Sockets;
using System.Text.RegularExpressions;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// A Redis failure as a person reads it: what went wrong and what to do
/// next. The client library's own text ("It was not possible to connect to
/// the redis server(s). ConnectTimeout") goes to diagnostics, not the panel;
/// a reason the server itself gave — a permission or a query syntax error —
/// is kept after the curated sentence, because only the server can say it.
/// </summary>
internal static partial class RedisErrorText
{
    private const string CuratedKey = "Asura.Redis.CuratedMessage";

    /// <summary>
    /// Marks an exception the panel threw itself with words meant for the
    /// person ("Enter a field name."), so it is shown as written.
    /// </summary>
    public static TException Curated<TException>(TException exception)
        where TException : Exception
    {
        ArgumentNullException.ThrowIfNull(exception);
        exception.Data[CuratedKey] = true;
        return exception;
    }

    private static bool IsCurated(Exception exception) => exception.Data.Contains(CuratedKey);

    public static string ForConnection(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        SecretSafeDiagnostics.WriteTrace("redis.connect.failed", exception);
        if (Known(exception) is { } known) { return known; }
        return Classify(exception) switch
        {
            Failure.Unreachable => RedisText.ConnectUnreachable,
            Failure.TimedOut => RedisText.ConnectTimedOut,
            Failure.Tls => RedisText.ConnectTls,
            Failure.Permission => WithServerReason(RedisText.ConnectPermission, exception),
            Failure.Server => WithServerReason(RedisText.ConnectRefused, exception),
            _ => RedisText.ConnectFailed,
        };
    }

    public static string ForCommand(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (IsCurated(exception)) { return exception.Message; }
        SecretSafeDiagnostics.WriteTrace("redis.command.failed", exception);
        if (Known(exception) is { } known) { return known; }
        return Classify(exception) switch
        {
            Failure.Unreachable => RedisText.CommandUnreachable,
            Failure.TimedOut => RedisText.CommandTimedOut,
            Failure.Tls => RedisText.CommandTls,
            Failure.Permission => WithServerReason(RedisText.CommandPermission, exception),
            Failure.WrongType => RedisText.CommandWrongType,
            Failure.ReadOnly => RedisText.CommandReadOnly,
            Failure.OutOfMemory => RedisText.CommandOutOfMemory,
            Failure.Server => WithServerReason(RedisText.CommandRefused, exception),
            _ => RedisText.CommandFailed,
        };
    }

    /// <summary>
    /// The failures Asura's own Redis layer reports, each with the step that
    /// gets past it. Retrying doesn't help with a build that has no SSH
    /// tunnels or a database a cluster doesn't have, so these never fall
    /// through to the generic "try again". Null for anything else.
    /// </summary>
    private static string? Known(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            switch (current)
            {
                case InvalidOperationException when message.StartsWith("SSH tunneling is unavailable", StringComparison.Ordinal):
                    return RedisText.NoSshTunnels;
                case NotSupportedException when message.StartsWith("Redis Cluster supports logical database zero only", StringComparison.Ordinal):
                    return RedisText.ClusterDatabaseZeroOnly;
                case ArgumentOutOfRangeException when DatabaseRange().Match(message) is { Success: true } range:
                    return RedisText.DatabaseOutOfRange(range.Groups["last"].Value);
                case NotSupportedException or ArgumentException when message.StartsWith("The Redis endpoint is not a TCP endpoint", StringComparison.Ordinal):
                    return RedisText.TcpOnly;
                case ArgumentException when message.StartsWith("The Redis connection needs a host", StringComparison.Ordinal)
                    || message.StartsWith("The Redis connection needs an endpoint", StringComparison.Ordinal):
                    return RedisText.EnterHost;
                case ArgumentException when message.StartsWith("Enter a Redis connection string or URL", StringComparison.Ordinal):
                    return RedisText.EnterConnectionString;
                case ArgumentException when message.StartsWith("Redis logical database must be a non-negative number", StringComparison.Ordinal):
                    return RedisText.EnterDatabaseNumber;
                case NotSupportedException when message.Contains("has no entries that can be removed one at a time", StringComparison.Ordinal):
                    return RedisText.EntriesNotRemovable;
            }
        }

        return null;
    }

    private static string? ServerReply(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            if (current.GetType().Name.Contains("RedisServerException", StringComparison.Ordinal)
                || message.StartsWith("NOPERM", StringComparison.Ordinal)
                || message.Contains("no permissions", StringComparison.OrdinalIgnoreCase))
            {
                return message;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^This Redis server exposes logical databases 0 through (?<last>\d+)\.", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex DatabaseRange();

    private enum Failure
    {
        Other,
        Unreachable,
        TimedOut,
        Tls,
        Permission,
        WrongType,
        ReadOnly,
        OutOfMemory,
        Server,
    }

    private static Failure Classify(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            if (message.StartsWith("NOPERM", StringComparison.Ordinal)
                || message.Contains("no permissions", StringComparison.OrdinalIgnoreCase))
            {
                return Failure.Permission;
            }

            if (message.StartsWith("WRONGTYPE", StringComparison.Ordinal)) { return Failure.WrongType; }
            if (message.StartsWith("READONLY", StringComparison.Ordinal)) { return Failure.ReadOnly; }
            if (message.StartsWith("OOM", StringComparison.Ordinal)) { return Failure.OutOfMemory; }
            if (current is TimeoutException || current.GetType().Name.Contains("Timeout", StringComparison.Ordinal))
            {
                return Failure.TimedOut;
            }

            if (current is System.Security.Authentication.AuthenticationException) { return Failure.Tls; }
            if (current is SocketException or IOException
                || current.GetType().Name.Contains("RedisConnectionException", StringComparison.Ordinal))
            {
                return Failure.Unreachable;
            }

            if (current.GetType().Name.Contains("RedisServerException", StringComparison.Ordinal)) { return Failure.Server; }
        }

        return Failure.Other;
    }

    /// <summary>
    /// The server's reason after the curated sentence, on one line and
    /// bounded: the reply is the server's own words, not the client's. The
    /// reply is taken from the exception that carries it, so a wrapper's text
    /// ("Redis command failed.") is never quoted as what Redis said.
    /// </summary>
    private static string WithServerReason(string curated, Exception exception)
    {
        var reason = ServerReply(exception)?.Split('\n', 2)[0].Trim();
        if (string.IsNullOrEmpty(reason)) { return curated; }
        if (reason.Length > 200) { reason = string.Concat(reason.AsSpan(0, 199), "…"); }
        return RedisText.WithServerReply(curated, reason);
    }
}
