using System.Globalization;
using System.IO.Enumeration;
using System.Net;
using System.Text;
using Asura.Core;

namespace Asura.Application;

public sealed record SshConfigAlias(string Name, ConnectionEndpoint.Ssh Endpoint);

public sealed record SshConfigPreview(
    IReadOnlyList<SshConfigAlias> Aliases,
    IReadOnlyList<string> SkippedDirectives,
    bool HasSkippedSettings);

/// <summary>
/// Reads one user-selected file as data. This is deliberately a subset of
/// ssh_config. Asking ssh for its effective configuration can execute Match
/// commands. No file names, commands or option arguments leave the parser.
/// </summary>
public static class SshConfigDiscovery
{
    internal const int MaximumBytes = 1024 * 1024;
    private const int MaximumPatterns = 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static async Task<SshConfigPreview> ReadAsync(
        Stream source,
        string localUser,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(localUser);
        var buffer = new byte[MaximumBytes + 1];
        var length = await source.ReadAtLeastAsync(
            buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        if (length > MaximumBytes)
        {
            throw new InvalidDataException("SSH configuration exceeds the import size limit.");
        }

        var text = Utf8.GetString(buffer, 0, length).TrimStart('\uFEFF');
        return Parse(text, localUser, cancellationToken);
    }

    private static SshConfigPreview Parse(string text, string localUser, CancellationToken cancellationToken)
    {
        var sections = new List<Section> { new(["*"]) };
        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = new SortedSet<string>(StringComparer.Ordinal);
        var hasSkipped = false;
        var patternCount = 0;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = line.Trim();
            if (input.Length == 0 || input.StartsWith('#'))
            {
                continue;
            }

            var separator = input.AsSpan().IndexOfAny(' ', '\t', '=');
            if (separator <= 0 || input.Contains('\0'))
            {
                throw new InvalidDataException("Invalid SSH configuration line.");
            }

            var key = input[..separator].ToUpperInvariant();
            var value = input[separator..].TrimStart();
            if (value.StartsWith('='))
            {
                value = value[1..].TrimStart();
            }

            if (key is "INCLUDE" or "MATCH")
            {
                // Either can introduce settings for *other* hosts as well.
                return new SshConfigPreview([], [key is "MATCH" ? "Match" : "Include"], true);
            }

            if (key is "HOST" or "HOSTNAME" or "USER" or "PORT")
            {
                var comment = value.IndexOf('#', StringComparison.Ordinal);
                if (comment > 0 && char.IsWhiteSpace(value[comment - 1]))
                {
                    value = value[..comment].TrimEnd();
                }
            }

            if (key is "HOST")
            {
                var patterns = value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                patternCount += patterns.Length;
                if (patterns.Length == 0 || patternCount > MaximumPatterns)
                {
                    throw new InvalidDataException("Invalid number of SSH host patterns.");
                }

                for (var index = 0; index < patterns.Length; index++)
                {
                    var pattern = Unquote(patterns[index]);
                    var name = pattern.StartsWith('!') ? pattern[1..] : pattern;
                    if (name.Length is 0 or > 255 || name.Any(c => !IsNameCharacter(c) && c is not ('*' or '?' or ':')))
                    {
                        // A pattern we cannot match might alter another route.
                        throw new InvalidDataException("Unsupported SSH host pattern.");
                    }

                    patterns[index] = pattern;
                }

                var section = new Section(patterns);
                sections.Add(section);
                foreach (var pattern in patterns)
                {
                    if (!pattern.StartsWith('!') && !pattern.Contains('*') && !pattern.Contains('?')
                        && section.Matches(pattern))
                    {
                        aliases.Add(pattern);
                    }
                }

                continue;
            }

            var current = sections[^1];
            switch (key)
            {
                case "HOSTNAME":
                    current.Host ??= Unquote(value);
                    break;
                case "USER":
                    current.User ??= Unquote(value);
                    break;
                case "PORT":
                    current.Port ??= Unquote(value);
                    break;
                default:
                    hasSkipped = true;
                    // Never echo untrusted directive names, paths, or values.
                    if (BlockedDirective(key) is { } blocked)
                    {
                        current.Blocked = true;
                        skipped.Add(blocked);
                    }
                    else if (key is "IDENTITYFILE" or "STRICTHOSTKEYCHECKING")
                    {
                        skipped.Add(key is "IDENTITYFILE" ? "IdentityFile" : "StrictHostKeyChecking");
                    }

                    break;
            }
        }

        var results = new List<SshConfigAlias>();
        foreach (var alias in aliases.Order(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var endpoint = Resolve(alias, sections, localUser);
            // Asura connects to the resolved name. Avoid a second remap or
            // proxy rule that would apply when OpenSSH sees that name.
            if (endpoint is null || !IsHost(alias)
                || !string.Equals(endpoint.Host, alias, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(Resolve(endpoint.Host, sections, localUser)?.Host, endpoint.Host,
                        StringComparison.OrdinalIgnoreCase))
            {
                hasSkipped = true;
                continue;
            }

            results.Add(new SshConfigAlias(alias, endpoint));
        }

        return new SshConfigPreview(results.AsReadOnly(), [.. skipped], hasSkipped);
    }

    private static ConnectionEndpoint.Ssh? Resolve(string alias, List<Section> sections, string localUser)
    {
        string? host = null;
        string? user = null;
        string? port = null;
        foreach (var section in sections)
        {
            if (!section.Matches(alias))
            {
                continue;
            }

            if (section.Blocked)
            {
                return null;
            }

            // OpenSSH takes the first value for each option independently.
            host ??= section.Host;
            user ??= section.User;
            port ??= section.Port;
        }

        host ??= alias;
        user ??= localUser;
        if (!IsHost(host) || user.Length is 0 or > 255 || user.StartsWith('-') || !user.All(IsNameCharacter)
            || !int.TryParse(port ?? "22", NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number is < 1 or > 65535)
        {
            return null;
        }

        return new ConnectionEndpoint.Ssh(host, number, user);
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    private static bool IsNameCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-';

    private static bool IsHost(string value) =>
        value.Length is > 0 and <= 255 && !value.StartsWith('-')
        && (value.All(IsNameCharacter) || value.Contains(':')
            && value.All(c => char.IsAsciiHexDigit(c) || c is ':' or '.')
            && IPAddress.TryParse(value, out _));

    private static string? BlockedDirective(string key) => key switch
    {
        "PROXYJUMP" => "ProxyJump",
        "PROXYCOMMAND" => "ProxyCommand",
        "CANONICALIZEHOSTNAME" => "CanonicalizeHostname",
        "HOSTKEYALIAS" => "HostKeyAlias",
        "LOCALCOMMAND" => "LocalCommand",
        "REMOTECOMMAND" => "RemoteCommand",
        "KNOWNHOSTSCOMMAND" => "KnownHostsCommand",
        "CONTROLPATH" => "ControlPath",
        "LOCALFORWARD" => "LocalForward",
        "REMOTEFORWARD" => "RemoteForward",
        "DYNAMICFORWARD" => "DynamicForward",
        _ => null,
    };

    private sealed class Section(string[] patterns)
    {
        public string? Host { get; set; }
        public string? User { get; set; }
        public string? Port { get; set; }
        public bool Blocked { get; set; }

        public bool Matches(string alias)
        {
            var matched = false;
            foreach (var pattern in patterns)
            {
                var negated = pattern.StartsWith('!');
                if (FileSystemName.MatchesSimpleExpression(pattern.AsSpan(negated ? 1 : 0), alias))
                {
                    if (negated)
                    {
                        return false;
                    }

                    matched = true;
                }
            }

            return matched;
        }
    }
}
