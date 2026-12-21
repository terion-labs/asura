using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

namespace Asura.Packaging;

/// <summary>Check the assembly entering the packages without executing its code.</summary>
internal static class LinuxStorageIdentity
{
    internal static int Verify(string[] arguments)
    {
        if (arguments is not [var assemblyPath])
        {
            throw new PackagingUsageException("linux-storage-validate requires Asura.Infrastructure.dll.");
        }

        using var stream = File.OpenRead(assemblyPath);
        using var assembly = new PEReader(stream);
        var metadata = assembly.GetMetadataReader();
        var identity = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition).Single(type =>
            metadata.StringComparer.Equals(type.Namespace, "Asura.Infrastructure")
            && metadata.StringComparer.Equals(type.Name, "ApplicationStorageIdentity"));
        var fields = identity.GetFields().Select(metadata.GetFieldDefinition)
            .ToDictionary(field => metadata.GetString(field.Name), StringComparer.Ordinal);

        Check("PosixDirectoryName", "asura");
        Check("DirectoryName", "Asura");
        Check("SecretServiceName", "sh.asura");
        Console.WriteLine("Verified the production Linux directory, browser runtime and Secret Service identity.");
        return 0;

        void Check(string name, string expected)
        {
            var constant = metadata.GetConstant(fields[name].GetDefaultValue());
            if (constant.TypeCode != ConstantTypeCode.String
                || !string.Equals(Encoding.Unicode.GetString(metadata.GetBlobBytes(constant.Value)),
                    expected, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"The Linux package uses the wrong storage identity for {name}.");
            }
        }
    }
}
