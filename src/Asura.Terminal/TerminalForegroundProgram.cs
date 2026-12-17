using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Asura.Terminal;

/// <summary>
/// Names the program in a terminal's foreground: the leader of the process
/// group the terminal's line discipline delivers input to, read from the
/// operating system rather than from anything printed on the screen. A
/// program cannot pass itself off as another this way, which is what lets a
/// close tell an SSH client the person typed from any other running command.
/// </summary>
internal static unsafe partial class TerminalForegroundProgram
{
    private const int MaximumPathBytes = 4_096;

    /// <summary>The foreground executable's name, or null when it cannot be read.</summary>
    public static string? Read(SafeFileHandle? master)
    {
        if (master is null || master.IsInvalid || master.IsClosed
            || !(OperatingSystem.IsMacOS() || OperatingSystem.IsLinux()))
        {
            return null;
        }

        var added = false;
        try
        {
            master.DangerousAddRef(ref added);
            var group = TerminalForegroundGroup((int)master.DangerousGetHandle());
            return group > 0 ? ProgramName(group) : null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
        finally
        {
            if (added)
            {
                master.DangerousRelease();
            }
        }
    }

    private static string? ProgramName(int processId)
    {
        try
        {
            string? path;
            if (OperatingSystem.IsMacOS())
            {
                var buffer = stackalloc byte[MaximumPathBytes];
                var length = ProcPidPath(processId, buffer, MaximumPathBytes);
                path = length is > 0 and < MaximumPathBytes
                    ? Encoding.UTF8.GetString(new ReadOnlySpan<byte>(buffer, length))
                    : null;
            }
            else
            {
                // The process can change /proc/.../comm independently of the executable.
                path = new FileInfo(string.Create(CultureInfo.InvariantCulture, $"/proc/{processId}/exe")).LinkTarget;
            }

            return path is null ? null : ExecutableName(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // The native Claude installer uses a version as the executable's basename.
    // Only recognize the version currently linked from the command.
    internal static string ExecutableName(string path)
    {
        var name = Path.GetFileName(path);
        if (Version.TryParse(name, out _)
            && Path.GetDirectoryName(path) is { } directory
            && directory.EndsWith("/share/claude/versions", StringComparison.Ordinal))
        {
            var link = Path.Combine(directory, "../../../bin/claude");
            if (File.Exists(link) && string.Equals(File.ResolveLinkTarget(link, true)?.FullName, path, StringComparison.Ordinal))
            {
                return "claude";
            }
        }

        return name;
    }

    [LibraryImport("libc", EntryPoint = "tcgetpgrp")]
    private static partial int TerminalForegroundGroup(int descriptor);

    [LibraryImport("libproc", EntryPoint = "proc_pidpath")]
    private static partial int ProcPidPath(int processId, byte* buffer, uint bufferSize);
}
