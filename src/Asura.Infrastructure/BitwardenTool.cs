namespace Asura.Infrastructure;

internal static class BitwardenTool
{
    // Use a standalone CLI from a known install location. Do not pick up a
    // project-local npm binary, environment override, shell alias or shim.
    public static string? Find()
    {
        foreach (var path in Locations())
        {
            try
            {
                var file = new FileInfo(path);
                if (file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) && CredentialTool.IsTrusted(file))
                {
                    return file.FullName;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Try the next standard location.
            }
        }

        return null;
    }

    private static IEnumerable<string> Locations()
    {
        if (OperatingSystem.IsWindows())
        {
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (Path.IsPathFullyQualified(programs))
            {
                yield return Path.Combine(programs, "Bitwarden CLI", "bw.exe");
                yield return Path.Combine(programs, "Bitwarden", "bw.exe");
            }
            yield break;
        }

        if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (Path.IsPathFullyQualified(home))
            {
                yield return Path.Combine(home, "Library", "Application Support", "Asura", "Tools", "bw");
            }
            yield return "/opt/homebrew/bin/bw";
        }

        yield return "/usr/local/bin/bw";
        yield return "/usr/bin/bw";
    }
}
