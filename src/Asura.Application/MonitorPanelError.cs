using Asura.Core.Vocabulary;

namespace Asura.Application;

/// <summary>
/// A stable, content-free monitoring failure. Native exception text, process names, and command
/// lines must not cross this boundary.
/// </summary>
public sealed record MonitorPanelError(
    MonitorPanelErrorCode Code,
    string StableCode,
    string Message,
    bool Retryable)
{
    public static MonitorPanelError Create(MonitorPanelErrorCode code) => code switch
    {
        MonitorPanelErrorCode.InvalidQuery =>
            New(code, "monitor_invalid_query", MonitorText.MonitorErrorInvalidQuery, false),
        MonitorPanelErrorCode.Unavailable =>
            New(code, "monitor_unavailable", MonitorText.MonitorErrorUnavailable, true),
        MonitorPanelErrorCode.AccessDenied =>
            New(code, "monitor_access_denied", MonitorText.MonitorErrorAccessDenied, false),
        MonitorPanelErrorCode.CaptureFailed =>
            New(code, "monitor_capture_failed", MonitorText.MonitorErrorCaptureFailed, true),
        MonitorPanelErrorCode.SessionClosed =>
            New(code, "monitor_session_closed", MonitorText.MonitorErrorSessionClosed, false),
        MonitorPanelErrorCode.Cancelled =>
            New(code, "monitor_cancelled", MonitorText.MonitorErrorCancelled, false),
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };

    private static MonitorPanelError New(
        MonitorPanelErrorCode code,
        string stableCode,
        string message,
        bool retryable) =>
        new(code, stableCode, message, retryable);
}
