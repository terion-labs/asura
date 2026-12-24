using System.Security.Cryptography;
using System.Text.Json;
using Asura.Application;

namespace Asura.Infrastructure;

/// <summary>Owns a decrypted response. Passwords and codes never become managed strings.</summary>
internal sealed class KeePassBrowserReply : IDisposable
{
    private readonly JsonDocument _document;
    private readonly byte[] _buffer;
    internal JsonElement Root => _document.RootElement;

    internal KeePassBrowserReply(byte[] buffer)
    {
        _buffer = buffer;
        try
        {
            _document = JsonDocument.Parse(buffer, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch
        {
            CryptographicOperations.ZeroMemory(buffer);
            throw;
        }
    }

    public void Dispose()
    {
        _document.Dispose();
        CryptographicOperations.ZeroMemory(_buffer);
    }

    internal SecretMaterial? ReadField(CredentialFieldRequest request, int? entry = null)
    {
        var reader = new Utf8JsonReader(_buffer);
        if (entry is { } index)
        {
            if (!Find(ref reader, "entries"u8) || reader.TokenType != JsonTokenType.StartArray)
            {
                return null;
            }
            for (var i = 0; i < index; i++)
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                {
                    return null;
                }
                reader.Skip();
            }
        }

        var field = request.Field == CredentialFieldKind.Password ? "password"u8 : "totp"u8;
        if (!Find(ref reader, field) || reader.TokenType != JsonTokenType.String || reader.ValueSpan.Length > 96 * 1024)
        {
            return null;
        }
        var bytes = new byte[reader.ValueSpan.Length];
        try
        {
            var length = reader.CopyString(bytes);
            var value = bytes.AsSpan(0, length);
            return CredentialFieldReader.IsSingleLine(value) ? CredentialTool.ReadField(request, value) : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static bool Find(ref Utf8JsonReader reader, ReadOnlySpan<byte> field)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return false;
        }
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var found = reader.ValueTextEquals(field);
            if (!reader.Read())
            {
                return false;
            }
            if (found)
            {
                return true;
            }
            reader.Skip();
        }
        return false;
    }
}
