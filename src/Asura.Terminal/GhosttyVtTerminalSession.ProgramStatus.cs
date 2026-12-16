using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Asura.Terminal.GhosttyVt;

namespace Asura.Terminal;

internal sealed partial class GhosttyVtTerminalSession
{
    private unsafe void ConfigureActivityUnsafe()
    {
        var programStatus =
            (void*)(delegate* unmanaged[Cdecl]<nint, nint, byte*, nuint, void>)&OnNativeProgramStatus;
        EnsureSuccess(
            GhosttyVtNative.TerminalSet(_terminal, GhosttyVtTerminalOption.ProgramStatus, programStatus),
            "set terminal program status callback");

        var progress =
            (void*)(delegate* unmanaged[Cdecl]<nint, nint, GhosttyVtProgressReport*, void>)&OnNativeProgress;
        EnsureSuccess(
            GhosttyVtNative.TerminalSet(_terminal, GhosttyVtTerminalOption.ProgressReport, progress),
            "set terminal progress callback");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnNativeProgramStatus(nint terminal, nint userdata, byte* body, nuint length)
    {
        _ = terminal;
        if (userdata == 0 || length > TerminalProgramStatusProtocol.MaximumBodyLength)
        {
            return;
        }

        try
        {
            if (GCHandle.FromIntPtr(userdata).Target is not GhosttyVtTerminalSession session)
            {
                return;
            }

            if (body is null && length == 0)
            {
                session.CaptureProgramResetUnsafe();
            }
            else if (body is not null && TerminalProgramStatusProtocol.Parse(
                new ReadOnlySpan<byte>(body, (int)length)) is { } report)
            {
                session.CaptureProgramStatusUnsafe(report);
            }
        }
        catch
        {
            // No managed exception can escape into the native VT parser.
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnNativeProgress(nint terminal, nint userdata, GhosttyVtProgressReport* report)
    {
        _ = terminal;
        if (userdata == 0 || report is null || report->Size < (nuint)sizeof(GhosttyVtProgressReport))
        {
            return;
        }

        try
        {
            if (GCHandle.FromIntPtr(userdata).Target is GhosttyVtTerminalSession session
                && report->State is >= 0 and <= 4)
            {
                session.CaptureProgressUnsafe(report->State, report->Progress is >= 0 and <= 100 ? report->Progress : null);
            }
        }
        catch
        {
            // No managed exception can escape into the native VT parser.
        }
    }
}
