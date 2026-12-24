using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Asura.Infrastructure;

/// <summary>Bindings to the same libsodium crypto_box API used by KeePassXC.</summary>
internal sealed class KeePassBrowserSodium
{
    private const int MacLength = 16;
    public const int KeyLength = 32;
    public const int NonceLength = 24;

    private static readonly Lazy<KeePassBrowserSodium?> Installed = new(Load);
    public static KeePassBrowserSodium? Instance => Installed.Value;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Initialize();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int KeyPair([Out] byte[] publicKey, [Out] byte[] secretKey);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Box([Out] byte[] destination, byte[] source, ulong length, byte[] nonce, byte[] peer, byte[] secret);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Increment([In, Out] byte[] value, nuint length);

    private readonly KeyPair _generate;
    private readonly Box _encrypt;
    private readonly Box _decrypt;
    private readonly Increment _increment;

    private KeePassBrowserSodium(nint library)
    {
        T Export<T>(string name) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

        if (Export<Initialize>("sodium_init")() < 0)
        {
            throw new CryptographicException();
        }
        _generate = Export<KeyPair>("crypto_box_keypair");
        _encrypt = Export<Box>("crypto_box_easy");
        _decrypt = Export<Box>("crypto_box_open_easy");
        _increment = Export<Increment>("sodium_increment");
    }

    internal byte[] Generate(byte[] secret)
    {
        var publicKey = new byte[KeyLength];
        if (secret.Length != KeyLength || _generate(publicKey, secret) != 0)
        {
            throw new CryptographicException();
        }
        return publicKey;
    }

    internal byte[] NextNonce(byte[] nonce)
    {
        var next = (byte[])nonce.Clone();
        _increment(next, (nuint)next.Length);
        return next;
    }

    internal byte[] Transform(bool encrypt, byte[] source, byte[] nonce, byte[] peer, byte[] secret)
    {
        if (nonce.Length != NonceLength || peer.Length != KeyLength || secret.Length != KeyLength
            || !encrypt && source.Length <= MacLength)
        {
            throw new CryptographicException();
        }
        var destination = new byte[checked(source.Length + (encrypt ? MacLength : -MacLength))];
        var box = encrypt ? _encrypt : _decrypt;
        if (box(destination, source, (ulong)source.Length, nonce, peer, secret) != 0)
        {
            CryptographicOperations.ZeroMemory(destination);
            throw new CryptographicException();
        }
        return destination;
    }

    private static KeePassBrowserSodium? Load()
    {
        foreach (var path in Locations())
        {
            nint library = 0;
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists)
                {
                    continue;
                }

                if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    if (file.ResolveLinkTarget(true) is not FileInfo target
                        || !target.Name.StartsWith("libsodium.", StringComparison.Ordinal)
                        || !IsLibraryTarget(file, target))
                    {
                        continue;
                    }
                    file = target;
                }

                if (CredentialTool.IsTrusted(file, executable: false) && NativeLibrary.TryLoad(file.FullName, out library))
                {
                    // The binding and its function pointers live for the lifetime of the process.
                    return new KeePassBrowserSodium(library);
                }
            }
            catch (Exception error) when (error is UnauthorizedAccessException or IOException or EntryPointNotFoundException
                or CryptographicException or BadImageFormatException or DllNotFoundException)
            {
                if (library != 0)
                {
                    NativeLibrary.Free(library);
                }
            }
        }

        return null;
    }

    private static bool IsLibraryTarget(FileInfo link, FileInfo target) =>
        string.Equals(link.DirectoryName, target.DirectoryName, StringComparison.Ordinal)
        || OperatingSystem.IsMacOS() && target.Directory?.Parent?.Parent?.FullName
            is "/opt/homebrew/Cellar/libsodium" or "/usr/local/Cellar/libsodium";

    private static IEnumerable<string> Locations()
    {
        if (OperatingSystem.IsMacOS())
        {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var directories = new List<string> { "/Applications/KeePassXC.app/Contents/Frameworks" };
            if (Path.IsPathFullyQualified(profile))
            {
                directories.Add(Path.Combine(profile, "Library/Application Support/Asura/Tools/KeePassXC.app/Contents/Frameworks"));
            }

            directories.AddRange(["/opt/homebrew/lib", "/usr/local/lib"]);
            foreach (var root in directories)
            {
                yield return Path.Combine(root, "libsodium.26.dylib");
                yield return Path.Combine(root, "libsodium.23.dylib");
                yield return Path.Combine(root, "libsodium.dylib");
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            foreach (var root in new[] { "/usr/lib/x86_64-linux-gnu", "/usr/lib/aarch64-linux-gnu", "/usr/lib64", "/usr/lib" })
            {
                yield return Path.Combine(root, "libsodium.so.26");
                yield return Path.Combine(root, "libsodium.so.23");
            }
        }
        else if (OperatingSystem.IsWindows())
        {
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (Path.IsPathFullyQualified(programs))
            {
                yield return Path.Combine(programs, "KeePassXC", "libsodium.dll");
            }
        }
    }
}
