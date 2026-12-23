using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Asura.Application;
using Asura.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Asura.Databases;

/// <summary>
/// A single authenticated open. Never uses the per-query database client, connection pool,
/// workspace worker or a connection string containing the supplied password.
/// </summary>
public sealed class PostgresCredentialTest : IPostgresCredentialTest
{
    private const int TimeoutSeconds = 15;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly OpenConnection _open;
    private readonly Func<bool> _hasAmbientSettings;

    internal delegate Task OpenConnection(
        NpgsqlConnectionStringBuilder settings,
        Func<NpgsqlConnectionStringBuilder, CancellationToken, ValueTask<string>> providePassword,
        CancellationToken cancellationToken);

    public PostgresCredentialTest()
        : this(OpenAsync, HasAmbientSettings)
    {
    }

    internal PostgresCredentialTest(OpenConnection open, Func<bool> hasAmbientSettings)
    {
        _open = open;
        _hasAmbientSettings = hasAmbientSettings;
    }

    public PostgresCredentialTarget? Describe(DatabaseConnectionProfile profile, string panelBinding, long revision)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!string.Equals(profile.DriverId, "postgres", StringComparison.Ordinal) || profile.PasswordSecret is not null || profile.HasTunnel
            || profile.SchemaVersion != DatabaseConnectionProfile.CurrentSchemaVersion
            || profile.ConnectionString.Length is 0 or > 1024 || _hasAmbientSettings())
        {
            return null;
        }

        // Admit only the simple, canonical keys emitted by the connection editor. Reject
        // repeated keys, empty assignments, aliases and packed endpoints before a driver
        // builder can silently discard them. Never pass the original string to Npgsql.
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in profile.ConnectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var index = part.IndexOf('=');
            if (index <= 0 || !fields.TryAdd(part[..index].Trim(), part[(index + 1)..].Trim()))
            {
                return null;
            }
        }

        var port = 5432;
        if (!fields.Remove("Host", out var host) || !IsHost(host)
            || !fields.Remove("Username", out var username) || !IsIdentifier(username)
            || !fields.Remove("Database", out var database) || !IsIdentifier(database)
            || (fields.Remove("Port", out var portText)
                && (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535))
            || (fields.Remove("SSL Mode", out var sslMode) && !string.Equals(sslMode, "VerifyFull", StringComparison.OrdinalIgnoreCase))
            || fields.Count != 0)
        {
            return null;
        }

        return new(profile, host, port, database, username, panelBinding, revision);
    }

    public async Task<bool> TestAsync(
        PostgresCredentialTarget target,
        SecretMaterial password,
        Func<CancellationToken, ValueTask<bool>> isCurrent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(isCurrent);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
        var requests = 0;

        try
        {
            if (deadline.IsCancellationRequested || password.IsDisposed || password.Length > 16 * 1024
                || Describe(target.Profile, target.PanelBinding, target.Revision) != target
                || !await isCurrent(deadline.Token).ConfigureAwait(false))
            {
                return false;
            }

            deadline.Token.ThrowIfCancellationRequested();
            await _open(SettingsFor(target), ProvidePasswordAsync, deadline.Token).ConfigureAwait(false);
            return requests == 1 && !deadline.IsCancellationRequested
                && await isCurrent(deadline.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Driver errors can include server text, settings or callback details.
            return false;
        }

        async ValueTask<string> ProvidePasswordAsync(NpgsqlConnectionStringBuilder actual, CancellationToken token)
        {
            if (Interlocked.Increment(ref requests) != 1 || !Matches(actual, target)
                || _hasAmbientSettings() || !await isCurrent(deadline.Token).ConfigureAwait(false))
            {
                throw new InvalidOperationException();
            }
            token.ThrowIfCancellationRequested();
            deadline.Token.ThrowIfCancellationRequested();

            // The provider must throw on failure. Returning null would let Npgsql try
            // PGPASSWORD or .pgpass. Only this driver callback creates an immutable string.
            var bytes = new byte[password.Length];
            try
            {
                password.CopyTo(bytes);
                if (bytes.AsSpan().Contains((byte)0))
                {
                    throw new InvalidOperationException();
                }
                return StrictUtf8.GetString(bytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }
    }

    private static bool IsHost(string host) =>
        host.Length is > 0 and <= 253 && !host.EndsWith('.')
        && host.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.')
        && (IPAddress.TryParse(host, out var address)
            ? string.Equals(address.ToString(), host, StringComparison.Ordinal)
            : Uri.CheckHostName(host) == UriHostNameType.Dns);

    private static bool IsIdentifier(string name) =>
        name.Length is > 0 and <= 63 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-' or '@' or '$');

    private static NpgsqlConnectionStringBuilder SettingsFor(PostgresCredentialTarget target) => new()
    {
        Host = target.Host,
        Port = target.Port,
        Database = target.Database,
        Username = target.Username,
        SslMode = SslMode.VerifyFull,
        SslNegotiation = SslNegotiation.Postgres,
        GssEncryptionMode = GssEncryptionMode.Disable,
        RequireAuth = "ScramSHA256",
        Pooling = false,
        Enlist = false,
        Timeout = TimeoutSeconds,
    };

    private static bool Matches(NpgsqlConnectionStringBuilder actual, PostgresCredentialTarget target) =>
        actual.EquivalentTo(SettingsFor(target));

    private static async Task OpenAsync(
        NpgsqlConnectionStringBuilder settings,
        Func<NpgsqlConnectionStringBuilder, CancellationToken, ValueTask<string>> providePassword,
        CancellationToken cancellationToken)
    {
        var builder = new NpgsqlDataSourceBuilder(settings.ConnectionString) { Name = nameof(PostgresCredentialTest) };
        builder.UseLoggerFactory(NullLoggerFactory.Instance);
        builder.ConfigureTracing(static options => options.EnablePhysicalOpenTracing(false));
        builder.ConfigureTypeLoading(static options => options.EnableTypeLoading(false));
        builder.UseSslClientAuthenticationOptionsCallback(options =>
        {
            if (!string.Equals(options.TargetHost, settings.Host, StringComparison.Ordinal) || options.ClientCertificateContext is not null
                || options.ClientCertificates is { Count: > 0 })
            {
                throw new InvalidOperationException();
            }
        });
        builder.UsePasswordProvider(static _ => throw new NotSupportedException(), providePassword);
        await using var source = builder.Build();
        await using var connection = await source.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
    }

    // Npgsql 11 consults these independently of the connection string, including
    // local certificate files. Never mutate process-wide settings to run a test.
    private static bool HasAmbientSettings()
    {
        string[] variables =
        [
            "PGSSLCERT", "PGSSLKEY", "PGSSLROOTCERT", "PGOPTIONS", "PGAPPNAME",
            "PGCLIENTENCODING", "PGTZ", "PGTARGETSESSIONATTRS", "PGPASSWORD", "PGPASSFILE",
        ];
        if (variables.Any(key => Environment.GetEnvironmentVariable(key) is not null))
        {
            return true;
        }
        var windows = OperatingSystem.IsWindows();
        var home = Environment.GetEnvironmentVariable(windows ? "APPDATA" : "HOME");
        if (home is null)
        {
            return false;
        }
        var directory = Path.Combine(home, windows ? "postgresql" : ".postgresql");
        return File.Exists(Path.Combine(directory, "postgresql.crt")) || File.Exists(Path.Combine(directory, "root.crt"));
    }
}
