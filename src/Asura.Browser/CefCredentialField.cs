using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Asura.Application;

namespace Asura.Browser;

/// <summary>
/// Keeps a one-shot closure in a dedicated isolated world on the main frame.
/// The closure owns the exact input node. Navigation destroys its context and
/// changes to the field are checked in the same renderer turn as assignment.
/// No secret appears in an expression, return value, log, or input event data.
/// </summary>
internal sealed class CefCredentialField(
    ICefDevToolsTransport transport,
    string group,
    string objectId,
    Func<bool> authorize) : IBrowserCredentialField
{
    private const string Capture = """
        function (origin, kind) {
          const page = document, url = location.href;
          const focused = Object.getOwnPropertyDescriptor(Document.prototype, 'activeElement').get;
          const field = focused.call(page);
          const valid = () => {
            if (!isSecureContext || window !== top || page !== document ||
                location.origin !== origin || location.href !== url ||
                !(field instanceof HTMLInputElement) || field !== focused.call(page) ||
                !field.isConnected || field.ownerDocument !== page ||
                field.matches(':disabled, [readonly]') || field.closest('[inert]') ||
                !field.checkVisibility({ opacityProperty: true, visibilityProperty: true })) return false;
            const rect = field.getBoundingClientRect();
            const x = (Math.max(0, rect.left) + Math.min(innerWidth, rect.right)) / 2;
            const y = (Math.max(0, rect.top) + Math.min(innerHeight, rect.bottom)) / 2;
            if (page.elementFromPoint(x, y) !== field) return false;
            if (field.form) {
              const formProperty = name =>
                Object.getOwnPropertyDescriptor(HTMLFormElement.prototype, name).get.call(field.form);
              if (new URL(formProperty('action')).origin !== origin ||
                  (field.name && formProperty('method') === 'get')) return false;
            }
            const hints = field.autocomplete.toLowerCase().split(/\s+/);
            if (kind === 'otp') return hints.includes('one-time-code') &&
              ['text', 'tel', 'number', 'password'].includes(field.type);
            return kind === 'password' && field.type === 'password' &&
              !hints.includes('one-time-code') && !hints.includes('new-password');
          };
          if (!valid()) return null;
          return value => {
            if (!valid() || (field.maxLength >= 0 && value.length > field.maxLength)) return false;
            field.value = value;
            if (field.value !== value) return false;
            field.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
            return true;
          };
        }
        """;

    private const string Apply = "function (value) { return this(value); }";
    private const int MaximumSecretBytes = 16 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private int _used;
    private int _released;

    internal static async Task<IBrowserCredentialField?> PrepareAsync(
        ICefDevToolsTransport transport,
        BrowserAddress address,
        CredentialFieldKind kind,
        Func<bool> authorize,
        CancellationToken cancellationToken)
    {
        if (!address.Value.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.Ordinal) || cancellationToken.IsCancellationRequested
            || kind is not (CredentialFieldKind.Password or CredentialFieldKind.OneTimeCode))
        {
            return null;
        }

        var group = Guid.NewGuid().ToString("N");
        var ownsGroup = false;
        try
        {
            var frame = await MainFrameAsync(transport, address, cancellationToken).ConfigureAwait(true);
            if (frame is null)
            {
                return null;
            }

            var world = JsonSerializer.Serialize(
                new CdpCreateIsolatedWorldParameters(frame.Id, "asura-credential-fill", GrantUniveralAccess: false),
                BrowserJsonContext.Default.CdpCreateIsolatedWorldParameters);
            using var context = await SendAsync(transport, "Page.createIsolatedWorld", world, cancellationToken)
                .ConfigureAwait(true);
            var contextId = context.RootElement.GetProperty("result").GetProperty("executionContextId").GetInt32();
            if (contextId <= 0)
            {
                return null;
            }

            var parameters = JsonSerializer.Serialize(
                new CdpCredentialProbe(Capture, contextId, group, Silent: true,
                    [new(frame.Origin), new(kind == CredentialFieldKind.Password ? "password" : "otp")]),
                BrowserJsonContext.Default.CdpCredentialProbe);
            ownsGroup = true;
            using var probe = await SendAsync(transport, "Runtime.callFunctionOn", parameters, cancellationToken)
                .ConfigureAwait(true);
            var answer = probe.RootElement.GetProperty("result");
            var remote = answer.GetProperty("result");
            if (answer.TryGetProperty("exceptionDetails", out _)
                || !remote.GetProperty("type").ValueEquals("function")
                || remote.GetProperty("objectId").GetString() is not { Length: > 0 and <= 512 } id
                || frame != await MainFrameAsync(transport, address, cancellationToken).ConfigureAwait(true))
            {
                return null;
            }

            ownsGroup = false;
            return new CefCredentialField(transport, group, id, authorize);
        }
        catch (Exception)
        {
            // Browser protocol errors can include page-controlled strings.
            return null;
        }
        finally
        {
            if (ownsGroup)
            {
                await ReleaseAsync(transport, group).ConfigureAwait(true);
            }
        }
    }

    public async Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secret);
        if (Interlocked.Exchange(ref _used, 1) != 0 || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            var parameters = EncodeFill(objectId, secret);
            if (parameters is null || cancellationToken.IsCancellationRequested || !authorize())
            {
                return false;
            }

            using var reply = await SendAsync(transport, "Runtime.callFunctionOn", parameters, cancellationToken)
                .ConfigureAwait(true);
            var answer = reply.RootElement.GetProperty("result");
            return !answer.TryGetProperty("exceptionDetails", out _)
                && answer.GetProperty("result").GetProperty("value").ValueKind == JsonValueKind.True;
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

    private static string? EncodeFill(string id, SecretMaterial secret)
    {
        if (secret.Length > MaximumSecretBytes)
        {
            return null;
        }

        // The vendor transport accepts a JSON string. Write UTF-8 directly
        // into a single pre-sized buffer, without a separate password string.
        var bytes = new byte[secret.Length];
        var buffer = new ArrayBufferWriter<byte>(4096 + (6 * bytes.Length));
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
