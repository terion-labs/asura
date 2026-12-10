using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// What a workspace-isolation failure says in the window, the terminal, and
/// the connection test. The default message for each code is worded for the
/// isolation layer ("The persistent workspace isolate could not be
/// prepared."), so it is replaced with the words the workspace settings use
/// and the step that gets past it. A message an isolation provider wrote for
/// one case ("The connection service couldn't start, and Asura couldn't
/// remove its private files.") is kept as written.
/// </summary>
internal static class WorkspaceIsolationText
{
    public static string Message(WorkspaceIsolationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return IsDefaultMessage(error) ? Curated(error.Code) : error.Message;
    }

    private static bool IsDefaultMessage(WorkspaceIsolationError error)
    {
        // Codes such as None have no default message to compare with.
        try
        {
            return string.Equals(
                error.Message,
                WorkspaceIsolationError.Create(error.Code).Message,
                StringComparison.Ordinal);
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>
    /// The failure without its "Try again." for surfaces that add a retry step
    /// of their own (the connection test and the terminal overlay), so the step
    /// is said once. Null when the message names a different step.
    /// </summary>
    public static string? ReasonBeforeRetry(WorkspaceIsolationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return IsDefaultMessage(error) && Parts(error.Code) is (var reason, _, true) ? reason : null;
    }

    internal static string Curated(WorkspaceIsolationErrorCode code) => Parts(code).Full;

    /// <summary>
    /// The reason alone, the whole message with its step, and whether that
    /// step is only "Try again.". Each is a message of its own, so a
    /// translation never joins a reason to a step.
    /// </summary>
    private static (string Reason, string Full, bool StepIsRetry) Parts(WorkspaceIsolationErrorCode code) => code switch
    {
        WorkspaceIsolationErrorCode.RuntimeMissing =>
            (WorkspacesText.IsolationRuntimeMissing, WorkspacesText.IsolationRuntimeMissingWithStep, false),
        WorkspaceIsolationErrorCode.RuntimeVersionTooOld =>
            (WorkspacesText.IsolationRuntimeVersionTooOld, WorkspacesText.IsolationRuntimeVersionTooOldWithStep, false),
        WorkspaceIsolationErrorCode.RuntimeUnavailable =>
            (WorkspacesText.IsolationRuntimeUnavailable, WorkspacesText.IsolationRuntimeUnavailableWithStep, false),
        WorkspaceIsolationErrorCode.PrepareFailed =>
            (WorkspacesText.IsolationPrepareFailed, WorkspacesText.IsolationPrepareFailedWithStep, true),
        WorkspaceIsolationErrorCode.StopFailed =>
            (WorkspacesText.IsolationStopFailed, WorkspacesText.IsolationStopFailedWithStep, true),
        WorkspaceIsolationErrorCode.WorkingDirectoryNotMounted =>
            (WorkspacesText.IsolationWorkingDirectoryNotMounted, WorkspacesText.IsolationWorkingDirectoryNotMountedWithStep, false),
        WorkspaceIsolationErrorCode.UnsupportedConnectionKind =>
            (WorkspacesText.IsolationUnsupportedConnectionKind, WorkspacesText.IsolationUnsupportedConnectionKindWithStep, false),
        WorkspaceIsolationErrorCode.HostCredentialBrokerUnavailable =>
            (WorkspacesText.IsolationHostCredentialBrokerUnavailable, WorkspacesText.IsolationHostCredentialBrokerUnavailableWithStep, false),
        WorkspaceIsolationErrorCode.Cancelled =>
            (WorkspacesText.IsolationCancelled, WorkspacesText.IsolationCancelled, false),
        WorkspaceIsolationErrorCode.Timeout =>
            (WorkspacesText.IsolationTimeout, WorkspacesText.IsolationTimeoutWithStep, true),
        WorkspaceIsolationErrorCode.ExecutableMappingUnavailable =>
            (WorkspacesText.IsolationExecutableMappingUnavailable, WorkspacesText.IsolationExecutableMappingUnavailableWithStep, false),
        WorkspaceIsolationErrorCode.PersistentEnvironmentResetRequired =>
            (WorkspacesText.IsolationPersistentEnvironmentResetRequired, WorkspacesText.IsolationPersistentEnvironmentResetRequiredWithStep, false),
        WorkspaceIsolationErrorCode.SshHostKeyTrustUnavailable =>
            (WorkspacesText.IsolationSshHostKeyTrustUnavailable, WorkspacesText.IsolationSshHostKeyTrustUnavailableWithStep, false),
        WorkspaceIsolationErrorCode.ImageNotBootable =>
            (WorkspacesText.IsolationImageNotBootable, WorkspacesText.IsolationImageNotBootableWithStep, false),
        _ =>
            (WorkspacesText.IsolationDefault, WorkspacesText.IsolationDefaultWithStep, true),
    };
}
