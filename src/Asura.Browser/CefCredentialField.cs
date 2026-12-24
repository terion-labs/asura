using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Asura.Application;

namespace Asura.Browser;

/// <summary>
/// Keeps a one-shot closure in a dedicated isolated world on the main frame.
/// The closure owns the exact form and candidate nodes. Navigation destroys its
/// context. Changes are checked in the same renderer turn as assignment.
/// No secret appears in an expression, return value, log, or input event data.
/// </summary>
internal sealed class CefCredentialField(
    ICefDevToolsTransport transport,
    string group,
    string objectId,
    CredentialFieldKind kind,
    Func<bool> authorize) : IBrowserCredentialField
{
    private static readonly string Capture = LoadCredentialScript();
    private const string Apply = "function (value, username) { return this(value, username); }";
    private const int MaximumSecretBytes = 16 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    // A fixed word from CredentialForms.js, never text from the page.
    private const string AnotherAccount = "account";
    private int _used;
    private int _released;

    public bool AccountMismatch { get; private set; }

    private static string LoadCredentialScript()
    {
        using var stream = typeof(CefCredentialField).Assembly.GetManifestResourceStream(
            "Asura.Browser.Assets.CredentialForms.js")
            ?? throw new InvalidOperationException("Credential form detection is unavailable.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static async Task<NativeCredentialProbe> ProbeAsync(
        ICefDevToolsTransport transport,
        BrowserAddress address,
        CredentialFieldKind? kind,
        Func<bool>? authorize,
        CancellationToken cancellationToken)
    {
        if (!address.Value.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.Ordinal) || cancellationToken.IsCancellationRequested
            || kind.HasValue != (authorize is not null))
        {
            return default;
        }

        var group = Guid.NewGuid().ToString("N");
        var ownsGroup = false;
        try
        {
            var frame = await MainFrameAsync(transport, address, cancellationToken).ConfigureAwait(true);
            if (frame is null)
            {
                return default;
            }

            var world = JsonSerializer.Serialize(
                new CdpCreateIsolatedWorldParameters(frame.Id, "asura-credential-fill", GrantUniveralAccess: false),
                BrowserJsonContext.Default.CdpCreateIsolatedWorldParameters);
            using var context = await SendAsync(transport, "Page.createIsolatedWorld", world, cancellationToken)
                .ConfigureAwait(true);
            var contextId = context.RootElement.GetProperty("result").GetProperty("executionContextId").GetInt32();
            if (contextId <= 0)
            {
                return default;
            }

            var action = kind switch
            {
                null => "inspect",
                CredentialFieldKind.Password => "password",
                CredentialFieldKind.Username => "username",
                CredentialFieldKind.OneTimeCode => "otp",
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
            var parameters = JsonSerializer.Serialize(
                new CdpCredentialProbe(Capture, contextId, group, Silent: true,
                    [new(frame.Origin), new(action)]),
                BrowserJsonContext.Default.CdpCredentialProbe);
            ownsGroup = true;
            using var probe = await SendAsync(transport, "Runtime.callFunctionOn", parameters, cancellationToken)
                .ConfigureAwait(true);
            var answer = probe.RootElement.GetProperty("result");
            var remote = answer.GetProperty("result");
            if (answer.TryGetProperty("exceptionDetails", out _)
                || frame != await MainFrameAsync(transport, address, cancellationToken).ConfigureAwait(true))
            {
                return default;
            }

            if (kind is null)
            {
                // A primitive bit mask is the only inspection result. No DOM
                // handles, field values or form metadata leave the renderer.
                if (!remote.GetProperty("type").ValueEquals("number")
                    || !remote.GetProperty("value").TryGetInt32(out var mask) || mask is < 0 or > 7)
                {
                    return default;
                }

                return new NativeCredentialProbe(Actions: new BrowserCredentialActions(
                    Password: (mask & 1) != 0, Username: (mask & 2) != 0, OneTimeCode: (mask & 4) != 0));
            }

            if (!remote.GetProperty("type").ValueEquals("function")
                || remote.GetProperty("objectId").GetString() is not { Length: > 0 and <= 512 } id)
            {
                return default;
            }

            ownsGroup = false;
            return new NativeCredentialProbe(Field: new CefCredentialField(transport, group, id, kind.Value, authorize!));
        }
        catch (Exception)
        {
            // Browser protocol errors can include page-controlled strings.
            return default;
        }
        finally
        {
            if (ownsGroup)
            {
                await ReleaseAsync(transport, group).ConfigureAwait(true);
            }
        }
    }

    public Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken) =>
        FillAsync(secret, null, cancellationToken);

    public async Task<bool> FillAsync(SecretMaterial secret, string? username, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (Interlocked.Exchange(ref _used, 1) != 0 || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            var parameters = EncodeFill(objectId, secret,
                kind == CredentialFieldKind.Password && !string.IsNullOrWhiteSpace(username) ? username : null);
            if (parameters is null || cancellationToken.IsCancellationRequested || !authorize())
            {
                return false;
            }

            using var reply = await SendAsync(transport, "Runtime.callFunctionOn", parameters, cancellationToken)
                .ConfigureAwait(true);
            var answer = reply.RootElement.GetProperty("result");
            if (answer.TryGetProperty("exceptionDetails", out _))
            {
                return false;
            }

            var value = answer.GetProperty("result").GetProperty("value");
            AccountMismatch = value.ValueKind == JsonValueKind.String && value.ValueEquals(AnotherAccount);
            return value.ValueKind == JsonValueKind.True;
        }
        catch (Exception)
        {
            // No propagation or retry: a timed-out command may have run.
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _used, 1);
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            await ReleaseAsync(transport, group).ConfigureAwait(true);
        }
    }

    private static async Task<MainFrame?> MainFrameAsync(
        ICefDevToolsTransport transport, BrowserAddress address, CancellationToken cancellationToken)
    {
        using var reply = await SendAsync(transport, "Page.getFrameTree", "{}", cancellationToken)
            .ConfigureAwait(true);
        var frame = reply.RootElement.GetProperty("result").GetProperty("frameTree").GetProperty("frame");
        if (frame.TryGetProperty("parentId", out _) || frame.TryGetProperty("unreachableUrl", out _)
            || frame.GetProperty("id").GetString() is not { Length: > 0 } id
            || frame.GetProperty("loaderId").GetString() is not { Length: > 0 } loader
            || frame.GetProperty("securityOrigin").GetString() is not { Length: > 0 } origin
            || !BrowserAddress.TryParse(origin, out var securityAddress)
            || !BrowserNavigationOrigin.FromAddress(address).Allows(securityAddress)
            || !BrowserAddress.TryParse(frame.GetProperty("url").GetString(), out var visible)
            || visible != address)
        {
            return null;
        }

        return new MainFrame(id, loader, origin);
    }

    private static string? EncodeFill(string id, SecretMaterial secret, string? username)
    {
        if (secret.Length > MaximumSecretBytes || username is { Length: > 1024 }
            || username is not null && username.AsSpan().IndexOfAny('\0', '\r', '\n') >= 0)
        {
            return null;
        }

        // The vendor transport accepts a JSON string. Write UTF-8 directly
        // into a single pre-sized buffer, without a separate password string.
        var bytes = new byte[secret.Length];
        var buffer = new ArrayBufferWriter<byte>(4096 + (6 * (bytes.Length + (username?.Length ?? 0))));
        try
        {
            secret.CopyTo(bytes);
            if (bytes.AsSpan().IndexOfAny((byte)0, (byte)'\r', (byte)'\n') >= 0)
            {
                return null;
            }

            _ = StrictUtf8.GetCharCount(bytes);
            using var writer = new Utf8JsonWriter(buffer);
            writer.WriteStartObject();
            writer.WriteString("objectId", id);
            writer.WriteString("functionDeclaration", Apply);
            writer.WriteBoolean("silent", true);
            writer.WriteBoolean("returnByValue", true);
            writer.WriteStartArray("arguments");
            writer.WriteStartObject();
            writer.WriteString("value", bytes);
            writer.WriteEndObject();
            if (username is not null)
            {
                writer.WriteStartObject();
                writer.WriteString("value", username);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.Flush();
            return StrictUtf8.GetString(buffer.WrittenSpan);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            buffer.Clear();
        }
    }

    private static async Task<JsonDocument> SendAsync(
        ICefDevToolsTransport transport, string method, string parameters, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var json = await transport.ExecuteAsync(method, parameters)
            .WaitAsync(Timeout, cancellationToken).ConfigureAwait(true);
        return JsonDocument.Parse(json);
    }

    private static async Task ReleaseAsync(ICefDevToolsTransport transport, string group)
    {
        try
        {
            using var reply = await SendAsync(transport, "Runtime.releaseObjectGroup",
                JsonSerializer.Serialize(new CdpCredentialGroup(group), BrowserJsonContext.Default.CdpCredentialGroup),
                CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception)
        {
            // A destroyed execution context has already released its objects.
        }
    }

    private sealed record MainFrame(string Id, string Loader, string Origin);
}
