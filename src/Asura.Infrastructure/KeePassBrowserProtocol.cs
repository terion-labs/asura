using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Asura.Processes;

namespace Asura.Infrastructure;

/// <summary>
/// One short-lived KeePassXC-Browser channel through the official native host.
/// https://github.com/keepassxreboot/keepassxc-browser/blob/develop/keepassxc-protocol.md
/// </summary>
internal sealed class KeePassBrowserProtocol : IDisposable
{
    private const int MaximumMessage = 1024 * 1024;
    private readonly KeePassBrowserSodium _sodium;
    private readonly Func<byte[], CancellationToken, Task<byte[]>> _exchange;
    private readonly byte[] _secret = new byte[KeePassBrowserSodium.KeyLength];
    private readonly byte[] _clientId = RandomNumberGenerator.GetBytes(KeePassBrowserSodium.NonceLength);
    private byte[]? _peer;
    internal byte[] PublicKey { get; }

    internal KeePassBrowserProtocol(KeePassBrowserSodium sodium, Func<byte[], CancellationToken, Task<byte[]>> exchange)
    {
        _sodium = sodium;
        _exchange = exchange;
        PublicKey = sodium.Generate(_secret);
    }

    public void Dispose() => CryptographicOperations.ZeroMemory(_secret);

    internal byte[] CreateIdentificationKey()
    {
        var secret = new byte[KeePassBrowserSodium.KeyLength];
        try
        {
            return _sodium.Generate(secret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    internal static async Task<T> RunAsync<T>(ProcessStartInfo start, KeePassBrowserSodium sodium, TimeSpan timeout,
        Func<KeePassBrowserProtocol, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var token = deadline.Token;
        token.ThrowIfCancellationRequested();
        using var process = ChildProcess.Start(start);
        async Task<byte[]> ExchangeFrameAsync(byte[] frame, CancellationToken ct)
        {
            using var registration = ct.Register(() => CredentialTool.Stop(process));
            return await ExchangeAsync(process.StandardInput.BaseStream, process.StandardOutput.BaseStream, frame, ct)
                .ConfigureAwait(false);
        }
        using var protocol = new KeePassBrowserProtocol(sodium, ExchangeFrameAsync);
        try
        {
            return await operation(protocol, token).ConfigureAwait(false);
        }
        finally
        {
            CredentialTool.Stop(process);
        }
    }

    // Native messaging uses a four-byte length in the host's byte order.
    internal static async Task<byte[]> ExchangeAsync(Stream input, Stream output, byte[] frame, CancellationToken token)
    {
        if (!BitConverter.IsLittleEndian || frame.Length is <= 0 or > MaximumMessage)
        {
            throw new InvalidDataException();
        }
        var prefix = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, frame.Length);
        await input.WriteAsync(prefix, token).ConfigureAwait(false);
        await input.WriteAsync(frame, token).ConfigureAwait(false);
        await input.FlushAsync(token).ConfigureAwait(false);
        await output.ReadExactlyAsync(prefix, token).ConfigureAwait(false);
        var size = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (size is <= 0 or > MaximumMessage)
        {
            throw new InvalidDataException();
        }
        var result = new byte[size];
        await output.ReadExactlyAsync(result, token).ConfigureAwait(false);
        return result;
    }

    internal async Task ConnectAsync(CancellationToken token)
    {
        // An installed proxy can sit silently when desktop integration is off.
        // This handshake requires no prompt. Leave the longer timeout for user approval.
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(token);
        handshake.CancelAfter(TimeSpan.FromSeconds(4));
        using var response = await ExchangeEnvelopeAsync("change-public-keys", null, handshake.Token).ConfigureAwait(false);
        var key = response.Root.GetProperty("publicKey").GetBytesFromBase64();
        if (key.Length != KeePassBrowserSodium.KeyLength)
        {
            throw new InvalidDataException();
        }
        _peer = key;
    }

    internal async Task<KeePassBrowserReply> RequestAsync(string action, Action<Utf8JsonWriter>? add, CancellationToken token)
    {
        if (_peer is null)
        {
            throw new InvalidOperationException();
        }

        var cleartext = JsonBody(writer =>
        {
            writer.WriteString("action", action);
            add?.Invoke(writer);
        });
        try
        {
            return await ExchangeEnvelopeAsync(action, cleartext, token).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(cleartext);
        }
    }

    private async Task<KeePassBrowserReply> ExchangeEnvelopeAsync(string action, byte[]? cleartext, CancellationToken token)
    {
        var nonce = RandomNumberGenerator.GetBytes(KeePassBrowserSodium.NonceLength);
        var expected = _sodium.NextNonce(nonce);
        var frame = JsonBody(writer =>
        {
            writer.WriteString("action", action);
            writer.WriteBase64String("clientID", _clientId);
            writer.WriteBase64String("nonce", nonce);
            if (cleartext is null)
            {
                writer.WriteBase64String("publicKey", PublicKey);
            }
            else
            {
                writer.WriteBase64String("message", _sodium.Transform(true, cleartext, nonce, _peer!, _secret));
            }
        });

        var bytes = await _exchange(frame, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        using var envelope = JsonDocument.Parse(bytes);
        var root = envelope.RootElement;
        if (!root.GetProperty("action").ValueEquals(action))
        {
            throw new InvalidDataException();
        }
        if (root.TryGetProperty("errorCode", out var code))
        {
            throw new KeePassBrowserError(code.GetString());
        }
        CheckNonce(root, expected);
        var body = cleartext is null ? bytes
            : _sodium.Transform(false, root.GetProperty("message").GetBytesFromBase64(), expected, _peer!, _secret);
        var response = new KeePassBrowserReply(body);
        try
        {
            CheckNonce(response.Root, expected);
            if (!response.Root.GetProperty("success").ValueEquals("true"))
            {
                throw new InvalidDataException();
            }
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static void CheckNonce(JsonElement response, byte[] expected)
    {
        if (!CryptographicOperations.FixedTimeEquals(response.GetProperty("nonce").GetBytesFromBase64(), expected))
        {
            throw new InvalidDataException();
        }
    }

    internal static byte[] JsonBody(Action<Utf8JsonWriter> build)
    {
        var buffer = new ArrayBufferWriter<byte>();
        try
        {
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                build(writer);
                writer.WriteEndObject();
            }
            return buffer.WrittenSpan.ToArray();
        }
        finally
        {
            buffer.Clear();
        }
    }
}

internal sealed class KeePassBrowserError(string? code) : IOException
{
    internal string? Code { get; } = code;
}
