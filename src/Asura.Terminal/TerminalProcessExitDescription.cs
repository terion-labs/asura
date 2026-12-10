using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.Terminal;

/// <summary>
/// Describes the local process exit without treating remote-controlled PTY text as diagnostics.
/// </summary>
internal static class TerminalProcessExitDescription
{
    public static ConnectionRuntimeError? ClassifyStartupFailure(
        TerminalLaunchRequest launch,
        int? exitCode) =>
        IsSsh(launch) ? launch.MultiplexerSession?.ClassifyStartupExit(exitCode) : null;

    public static string Describe(
        TerminalLaunchRequest launch,
        int? exitCode)
    {
        ArgumentNullException.ThrowIfNull(launch);
        if (!IsSsh(launch))
        {
            return ExitCode(ssh: false, exitCode);
        }

        if (exitCode is null or 0)
        {
            return exitCode == 0
                ? TerminalText.SessionSshEndedNormally
                : TerminalText.SessionSshEnded;
        }

        return ExitCode(ssh: true, exitCode);
    }

    private static bool IsSsh(TerminalLaunchRequest launch) =>
        launch.ConnectionMetadata?.ConnectionBoundary.StartsWith(
            "SSH:",
            StringComparison.OrdinalIgnoreCase) == true;

    private static string ExitCode(bool ssh, int? exitCode) =>
        exitCode is { } known
            ? ssh
                ? TerminalText.SessionSshExitedWithCode(known.ToString(System.Globalization.CultureInfo.CurrentCulture))
                : TerminalText.SessionTerminalExitedWithCode(known.ToString(System.Globalization.CultureInfo.CurrentCulture))
            : ssh ? TerminalText.SessionSshExited : TerminalText.SessionTerminalExited;
}
