using System.Security.Cryptography;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    // Never persisted. PIN mode holds only authenticated ciphertext. The
    // biometric mode is a local user-presence check on a live in-memory
    // session, like the application lock. It is not a keychain binding.
    private sealed class QuickSession : IDisposable
    {
        private readonly byte[] _salt = RandomNumberGenerator.GetBytes(16);
        private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12);
        private readonly byte[] _tag = new byte[16];
        private readonly SecretMaterial _value;

        public QuickSession(CredentialStore store, string server, TimeProvider clock, SecretMaterial access, SecretMaterial? pin)
        {
            Store = store;
            Server = server;
            Until = clock.GetUtcNow() + QuickLifetime;
            Method = pin is null ? QuickUnlockMethod.Biometric : QuickUnlockMethod.Pin;
            if (pin is null)
            {
                _value = access.Clone();
                return;
            }

            using var key = DeriveKey(pin);
            using var cipher = Cipher(key);
            var bytes = new byte[access.Length];
            try
            {
                access.CopyTo(bytes);
                cipher.Encrypt(_nonce, bytes, bytes, _tag);
                _value = SecretMaterial.TakeOwnership(bytes);
            }
            catch
            {
                CryptographicOperations.ZeroMemory(bytes);
                throw;
            }
        }

        public CredentialStore Store { get; }
        public string Server { get; }
        public DateTimeOffset Until { get; }
        public QuickUnlockMethod Method { get; }
        public ITimer? Timer { get; set; }
        public int Misses { get; set; }
        public bool Busy { get; set; }

        public static bool ValidPin(SecretMaterial? pin)
        {
            if (pin is not { Length: >= 6 and <= 12 })
            {
                return false;
            }
            Span<byte> digits = stackalloc byte[pin.Length];
            try
            {
                pin.CopyTo(digits);
                return !digits.ContainsAnyExceptInRange((byte)'0', (byte)'9');
            }
            finally
            {
                CryptographicOperations.ZeroMemory(digits);
            }
        }

        public SecretMaterial DeriveKey(SecretMaterial pin)
        {
            Span<byte> digits = stackalloc byte[pin.Length];
            try
            {
                pin.CopyTo(digits);
                return SecretMaterial.TakeOwnership(Rfc2898DeriveBytes.Pbkdf2(digits, _salt, 600_000, HashAlgorithmName.SHA256, 32));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(digits);
            }
        }

        private static AesGcm Cipher(SecretMaterial key)
        {
            Span<byte> bytes = stackalloc byte[32];
            try
            {
                key.CopyTo(bytes);
                return new AesGcm(bytes, 16);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }

        public SecretMaterial? Open(SecretMaterial? key)
        {
            if (Method == QuickUnlockMethod.Biometric)
            {
                return _value.Clone();
            }
            if (key is null)
            {
                return null;
            }
            using var cipher = Cipher(key);
            var bytes = new byte[_value.Length];
            try
            {
                _value.CopyTo(bytes);
                cipher.Decrypt(_nonce, bytes, _tag, bytes);
                return SecretMaterial.CopyFrom(bytes);
            }
            catch (AuthenticationTagMismatchException)
            {
                return null;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }

        public void Dispose()
        {
            Timer?.Dispose();
            _value.Dispose();
        }
    }
}
