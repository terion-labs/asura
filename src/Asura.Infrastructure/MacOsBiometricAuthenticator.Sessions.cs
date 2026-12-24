using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Asura.Application;

namespace Asura.Infrastructure;

public sealed partial class MacOsBiometricAuthenticator
{
    public bool CanProtectSessions => SessionBridge.Available;

    public byte[]? Seal(SecretMaterial session, string binding)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!CanProtectSessions)
        {
            return null;
        }
        var input = SecretVaultBuffers.Copy(session);
        try
        {
            var output = new byte[4096];
            var written = SessionBridge.Seal(input, binding, output);
            return written is > 0 and <= 4096 ? output[..written] : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    internal static IBiometricApproval UnapprovedContextForTesting() => new Approval(NewContext());

    private sealed class Approval(nint context) : IBiometricApproval
    {
        private readonly Lock _gate = new();
        private nint _context = context;

        public SecretMaterial? Open(byte[] envelope, string binding)
        {
            lock (_gate)
            {
                if (_context == 0 || !SessionBridge.Available)
                {
                    return null;
                }
                var output = new byte[512];
                try
                {
                    var written = SessionBridge.Open(_context, envelope, binding, output);
                    return written is > 0 and <= 512 ? SecretMaterial.CopyFrom(output.AsSpan(0, written)) : null;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(output);
                }
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_context != 0)
                {
                    ObjC.Send(_context, Selectors.Invalidate);
                    ObjC.Send(_context, Selectors.Release);
                    _context = 0;
                }
            }
        }
    }

    // Resolve only the library shipped beside this app, never a search-path match.
    private sealed unsafe class SessionBridge
    {
        private readonly delegate* unmanaged[Cdecl]<byte*, int, byte*, byte*, int, int> _wrap;
        private readonly delegate* unmanaged[Cdecl]<nint, byte*, int, byte*, byte*, int, int> _unwrap;
        private static readonly SessionBridge Instance = new();
        internal static bool Available => Instance._available;
        private readonly bool _available;

        private SessionBridge()
        {
            if (OperatingSystem.IsMacOSVersionAtLeast(14)
                && NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, "libAsuraBiometrics.dylib"), out var library)
                && NativeLibrary.TryGetExport(library, "asura_biometric_available", out var available)
                && NativeLibrary.TryGetExport(library, "asura_biometric_seal", out var wrap)
                && NativeLibrary.TryGetExport(library, "asura_biometric_open", out var unwrap))
            {
                _wrap = (delegate* unmanaged[Cdecl]<byte*, int, byte*, byte*, int, int>)wrap;
                _unwrap = (delegate* unmanaged[Cdecl]<nint, byte*, int, byte*, byte*, int, int>)unwrap;
                _available = ((delegate* unmanaged[Cdecl]<int>)available)() == 1;
            }
        }

        internal static int Seal(byte[] input, string binding, byte[] output)
        {
            fixed (byte* source = input, info = Encoding.UTF8.GetBytes(binding + '\0'), destination = output)
            {
                return Instance._wrap(source, input.Length, info, destination, output.Length);
            }
        }

        internal static int Open(nint context, byte[] input, string binding, byte[] output)
        {
            fixed (byte* source = input, info = Encoding.UTF8.GetBytes(binding + '\0'), destination = output)
            {
                return Instance._unwrap(context, source, input.Length, info, destination, output.Length);
            }
        }
    }
}
