using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Asura.Application;

/// <summary>RFC 6238 default profile: a six-digit code, 30-second steps and a Base32 setup key.</summary>
internal static class LocalOneTimeCode
{
    private const int MaximumSetupLength = 256;
    private const int MinimumKeyLength = 10;

    // Decode from bytes so neither the pasted nor decoded secret becomes an immutable string.
    public static SecretMaterial? Decode(SecretMaterial setup)
    {
        if (setup.Length > MaximumSetupLength)
        {
            return null;
        }

        Span<byte> input = stackalloc byte[setup.Length];
        Span<byte> output = stackalloc byte[MaximumSetupLength * 5 / 8];
        try
        {
            setup.CopyTo(input);
            var bits = 0;
            var remaining = 0;
            var written = 0;
            var padding = 0;
            foreach (var value in input)
            {
                if (value is (byte)' ' or (byte)'-')
                {
                    continue;
                }

                if (value == '=')
                {
                    padding++;
                    continue;
                }

                var symbol = value switch
                {
                    >= (byte)'A' and <= (byte)'Z' => value - 'A',
                    >= (byte)'a' and <= (byte)'z' => value - 'a',
                    >= (byte)'2' and <= (byte)'7' => value - '2' + 26,
                    _ => -1,
                };
                if (symbol < 0 || padding > 0)
                {
                    return null;
                }

                remaining = (remaining << 5) | symbol;
                bits += 5;
                if (bits >= 8)
                {
                    bits -= 8;
                    output[written++] = (byte)(remaining >> bits);
                    remaining &= (1 << bits) - 1;
                }
            }

            var expectedPadding = (8 - (((written * 8) + bits) / 5 % 8)) % 8;
            return written >= MinimumKeyLength && bits < 5 && remaining == 0 && (padding == 0 || padding == expectedPadding)
                ? SecretMaterial.CopyFrom(output[..written])
                : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
            CryptographicOperations.ZeroMemory(output);
        }
    }

    public static SecretMaterial? Generate(SecretMaterial seed, DateTimeOffset now)
    {
        if (seed.Length is < MinimumKeyLength or > MaximumSetupLength || now < DateTimeOffset.UnixEpoch)
        {
            return null;
        }

        Span<byte> key = stackalloc byte[seed.Length];
        Span<byte> counter = stackalloc byte[8];
        Span<byte> digest = stackalloc byte[20];
        Span<byte> code = stackalloc byte[6];
        try
        {
            seed.CopyTo(key);
            BinaryPrimitives.WriteInt64BigEndian(counter, now.ToUnixTimeSeconds() / 30);
            // RFC 6238 sections 1 and 4: existing default-profile authenticators require
            // HMAC-SHA-1. Changing the keyed function would produce unusable codes.
#pragma warning disable CA5350
            HMACSHA1.HashData(key, counter, digest);
#pragma warning restore CA5350
            var offset = digest[^1] & 15;
            var truncated = BinaryPrimitives.ReadUInt32BigEndian(digest[offset..]) & 0x7fffffff;
            return (truncated % 1_000_000).TryFormat(code, out _, "D6", CultureInfo.InvariantCulture)
                ? SecretMaterial.CopyFrom(code)
                : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(digest);
            CryptographicOperations.ZeroMemory(code);
        }
    }
}
