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

    /// <summary>The program's file name, or null when it cannot be read.</summary>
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
        if (OperatingSystem.IsMacOS())
        {
            var buffer = stackalloc byte[MaximumPathBytes];
            var length = ProcPidPath(processId, buffer, MaximumPathBytes);
            return length is > 0 and < MaximumPathBytes
                ? Path.GetFileName(Encoding.UTF8.GetString(new ReadOnlySpan<byte>(buffer, length)))
                : null;
        }

        try
        {
            return File.ReadAllText(string.Create(CultureInfo.InvariantCulture, $"/proc/{processId}/comm"))
                .TrimEnd('\n');
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [LibraryImport("libc", EntryPoint = "tcgetpgrp")]
    private static partial int TerminalForegroundGroup(int descriptor);

    [LibraryImport("libproc", EntryPoint = "proc_pidpath")]
    private static partial int ProcPidPath(int processId, byte* buffer, uint bufferSize);
}
