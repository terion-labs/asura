using System.Buffers;
using System.Buffers.Text;
using System.Globalization;
using System.Text;
using System.Text.Unicode;

namespace Asura.Terminal;

/// <summary>
/// Validates a single OSC 7501 body. The native VT parser owns framing, the
/// full 4096-byte wire limit and all replies. No record is modified until all
/// fields, including any superseded by duplicate keys, have been checked.
/// </summary>
internal static class TerminalProgramStatusProtocol
{
    internal const int MaximumBodyLength = 4_088;
    private const int MaximumMessageLength = 2_048;
    private const int MaximumTitleLength = 192;

    private static readonly SearchValues<byte> ValueBytes = SearchValues.Create(
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_.,+/=-"u8);
    private static readonly SearchValues<byte> NameBytes = SearchValues.Create(
        "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_.+-"u8);

    internal static TerminalProgramReport? Parse(ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty || body.Length > MaximumBodyLength)
        {
            return null;
        }

        ReadOnlySpan<byte> state = default;
        ReadOnlySpan<byte> kind = default;
        ReadOnlySpan<byte> id = default;
        ReadOnlySpan<byte> app = default;
        string? message = null;
        string? title = null;
        int? progress = null;
        foreach (var range in body.Split((byte)':'))
        {
            var pair = body[range];
            var equals = pair.IndexOf((byte)'=');
            if (equals <= 0)
            {
                continue;
            }

            var key = pair[..equals].Trim((byte)' ');
            var value = pair[(equals + 1)..].Trim((byte)' ');
            if (key.Length > 16)
            {
                return null;
            }

            // A malformed id must never accidentally address the root.
            if (key.SequenceEqual("id"u8))
            {
                if (!IsValidPath(value))
                {
                    return null;
                }

                id = value;
            }
            else if (key.SequenceEqual("msg"u8))
            {
                if (!TryDecodeText(value, MaximumMessageLength, out message))
                {
                    return null;
                }
            }
            else if (key.SequenceEqual("title"u8))
            {
                if (!TryDecodeText(value, MaximumTitleLength, out title))
                {
                    return null;
                }
            }
            else if (key.SequenceEqual("app"u8))
            {
                if (value.Length > 32)
                {
                    return null;
                }

                app = value.ContainsAnyExcept(NameBytes) ? default : value;
            }
            else if (value.ContainsAnyExcept(ValueBytes))
            {
                continue;
            }
            else if (key.SequenceEqual("state"u8))
            {
                state = value;
            }
            else if (key.SequenceEqual("kind"u8))
            {
                kind = value;
            }
            else if (key.SequenceEqual("progress"u8))
            {
                progress = byte.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
                    && percent <= 100
                    ? percent
                    : null;
            }
        }

        var status = Encoding.ASCII.GetString(state);
        if (status is not ("working" or "blocked" or "done" or "error" or "idle" or "clear"))
        {
            return null;
        }

        var reason = status is "blocked" ? Encoding.ASCII.GetString(kind) : null;
        return new TerminalProgramReport(
            Encoding.ASCII.GetString(id),
            status,
            reason is "permission" or "question" or "auth" ? reason : null,
            status is "working" or "blocked" ? progress : null,
            app.IsEmpty ? null : Encoding.ASCII.GetString(app),
            title,
            message);
    }

    private static bool IsValidPath(ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty || value.Length > 128)
        {
            return false;
        }

        var depth = 0;
        foreach (var range in value.Split((byte)'/'))
        {
            var segment = value[range];
            if (++depth > 8 || segment.Length is 0 or > 32 || segment.ContainsAnyExcept(NameBytes))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryDecodeText(ReadOnlySpan<byte> value, int maximumLength, out string? text)
    {
        text = null;
        if (value.Length > Base64.GetMaxEncodedToUtf8Length(maximumLength)
            || value.ContainsAnyExcept(ValueBytes)
            || value.Length % 4 == 1
            || (value.Length % 4 != 0 && value.Contains((byte)'=')))
        {
            return false;
        }

        var paddedLength = (value.Length + 3) & ~3;
        Span<byte> buffer = stackalloc byte[paddedLength];
        value.CopyTo(buffer);
        buffer[value.Length..].Fill((byte)'=');
        if (Base64.DecodeFromUtf8InPlace(buffer, out var length) != OperationStatus.Done
            || length > maximumLength
            || !Utf8.IsValid(buffer[..length]))
        {
            return false;
        }

        var decoded = Encoding.UTF8.GetString(buffer[..length]);
        StringBuilder? filtered = null;
        var offset = 0;
        foreach (var rune in decoded.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Control)
            {
                return false;
            }

            if (category is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
            {
                filtered ??= new StringBuilder(decoded.Length).Append(decoded, 0, offset);
            }
            else
            {
                filtered?.Append(decoded, offset, rune.Utf16SequenceLength);
            }

            offset += rune.Utf16SequenceLength;
        }

        text = filtered?.ToString() ?? decoded;
        return true;
    }
}
