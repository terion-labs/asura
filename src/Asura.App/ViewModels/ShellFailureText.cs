using Asura.App.Controls;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// What the window says when one of its own actions is refused: opening an
/// editor, switching a panel's connection, queuing a transfer, running a
/// command, or closing sessions.
///
/// These sites used to show the refusing exception's message, which is
/// whatever the lowest layer that threw happened to write ("Sequence contains
/// no matching element", "The operation deadline has elapsed."). A message
/// Asura wrote for people — a refusal marked readable — is still shown as
/// written; anything else is traced to secret-safe diagnostics and replaced
/// by a sentence that says what didn't happen and what to do next.
/// </summary>
internal static class ShellFailureText
{
    /// <summary>Opening the connection editor, or saving and applying what it returned.</summary>
    public static string ConnectionEditor(Exception exception) =>
        FailureReason.Refusal(
            "shell.connection-editor.refused",
            exception,
            ShellText.FailureConnectionEditor);

    /// <summary>Pointing a panel at another connection, or at a new one.</summary>
    public static string PanelConnection(Exception exception) =>
        FailureReason.Refusal(
            "shell.panel-connection.refused",
            exception,
            ShellText.FailurePanelConnection);

    /// <summary>A browser panel's back, forward, reload, stop, or address navigation.</summary>
    public static string BrowserNavigation(Exception exception) =>
        FailureReason.Refusal(
            "shell.browser.navigation.refused",
            exception,
            ShellText.FailureBrowserNavigation);

    /// <summary>Queuing a dropped, uploaded, or edited file transfer.</summary>
    public static string FileTransfer(Exception exception) =>
        FailureReason.Refusal(
            "shell.file-transfer.refused",
            exception,
            ShellText.FailureFileTransfer);

    /// <summary>Opening or saving an AI provider from Settings.</summary>
    public static string AiProviderEditor(Exception exception) =>
        FailureReason.Refusal(
            "shell.ai-provider-editor.refused",
            exception,
            ShellText.FailureAiProviderEditor);

    /// <summary>Opening or saving an MCP server from Settings.</summary>
    public static string McpServerEditor(Exception exception) =>
        FailureReason.Refusal(
            "shell.mcp-server-editor.refused",
            exception,
            ShellText.FailureMcpServerEditor);

    /// <summary>Opening the saved-screen editor.</summary>
    public static string SavedScreenEditor(Exception exception) =>
        FailureReason.Refusal(
            "shell.saved-screen-editor.refused",
            exception,
            ShellText.FailureSavedScreenEditor);

    /// <summary>Saving the workspace editor.</summary>
    public static string WorkspaceSave(Exception exception) =>
        FailureReason.Refusal(
            "shell.workspace.save.refused",
            exception,
            ShellText.FailureWorkspaceSave);

    /// <summary>A command from a menu, the command palette, or a shortcut.</summary>
    public static string Command(Exception exception) =>
        FailureReason.Refusal(
            "shell-command.refused",
            exception,
            ShellText.FailureCommand);

    /// <summary>
    /// The session host couldn't close the sessions of a window, tab, or
    /// panel. Its message is written for the host's own log, so the code
    /// chooses the sentence.
    /// </summary>
    public static string CloseFailed(HostError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Code switch
        {
            HostErrorCode.DeadlineExceeded =>
                ShellText.CloseFailedDeadline,
            HostErrorCode.ResynchronizationRequired =>
                ShellText.CloseFailedUnconfirmed,
            _ => ShellText.CloseFailedSessions,
        };
    }

    /// <summary>
    /// Why the session host refused a change to the workspace: opening,
    /// refreshing, moving or reordering tabs and panels. The host's message is
    /// written for its own log ("The workspace graph was not found."), so the
    /// code chooses the sentence, which ends in what to do next. The message
    /// goes to diagnostics by its code only.
    /// </summary>
    public static string HostReason(HostError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        SecretSafeDiagnosticProjection.WriteTrace(
            $"shell.host.{error.Code.ToString().ToLowerInvariant()}",
            SecretSafeDiagnosticKind.Unexpected);
        return error.Code switch
        {
            HostErrorCode.RevisionConflict
                or HostErrorCode.IdempotencyKeyReused
                or HostErrorCode.ResynchronizationRequired =>
                ShellText.HostRefusedChangedMeanwhile,
            HostErrorCode.NotFound or HostErrorCode.SessionClosed =>
                ShellText.HostRefusedNoLongerOpen,
            HostErrorCode.DeadlineExceeded => ShellText.HostRefusedDeadline,
            HostErrorCode.Cancelled => ShellText.HostRefusedCanceled,
            HostErrorCode.LeaseDenied or HostErrorCode.ConfirmationRequired =>
                ShellText.HostRefusedInUse,
            HostErrorCode.InvalidRequest
                or HostErrorCode.CapabilityNotSupported
                or HostErrorCode.UnsupportedProtocol =>
                ShellText.HostRefusedUnsupported,
            _ => CommonText.TryAgainSentence,
        };
    }

    /// <summary>
    /// A session that answered a close with something other than closing. The
    /// host's detail ("The terminal engine failed while closing.") is for its
    /// log; the outcome chooses the sentence.
    /// </summary>
    public static string SessionCloseFailed(SessionCloseOutcome outcome) => outcome switch
    {
        SessionCloseOutcome.ConfirmationRequired =>
            ShellText.SessionCloseNeedsConfirmation,
        _ => ShellText.SessionCloseFailed,
    };
}
