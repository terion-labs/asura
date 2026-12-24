using System.Security.Cryptography;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    // Persistent biometric entries hold only the opaque, device-bound envelope.
    // Other methods are temporary and never written to storage.
    private sealed class QuickSession : IDisposable
    {
        private readonly byte[] _salt = RandomNumberGenerator.GetBytes(16);
        private readonly byte[] _nonce = RandomNumberGenerator.GetBytes(12);
        private readonly byte[] _tag = new byte[16];
        private SecretMaterial? _value;
        public byte[]? Envelope { get; }

        public QuickSession(CredentialStore store, string server, byte[] envelope)
        {
            Store = store;
            Server = server;
            Until = DateTimeOffset.MaxValue;
            Method = QuickUnlockMethod.Biometric;
            Envelope = envelope;
        }

        public QuickSession(CredentialStore store, string server, TimeProvider clock, SecretMaterial access, QuickUnlockMethod method, SecretMaterial? pin)
        {
            Store = store;
            Server = server;
            Until = clock.GetUtcNow() + QuickLifetime;
            Method = method;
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

        public bool TryRotate(SecretMaterial access)
        {
            // There is no retained PIN key to seal a replacement. Never
            // downgrade a PIN-protected session to unprotected material.
            if (_value is null || Method == QuickUnlockMethod.Pin || Busy)
            {
                return false;
            }
            var previous = _value;
            _value = access.Clone();
            previous.Dispose();
            return true;
        }

        public SecretMaterial? Open(SecretMaterial? key)
        {
            if (_value is null)
            {
                return null;
            }
            if (Method is QuickUnlockMethod.Biometric or QuickUnlockMethod.KeepUnlocked)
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
            _value?.Dispose();
        }
    }
}
