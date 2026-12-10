using System.Globalization;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.Views;

/// <summary>
/// The confirmations the shell asks, each written once. A call site states
/// which question it is asking and the facts that fill it in; the wording,
/// the intent, and the button labels live here so the same question is never
/// phrased two ways.
///
/// Only a question that loses data or work is <see cref="ConfirmationIntent.Destructive"/>.
/// Merging, pushing, trusting and authorizing are routine answers to a
/// deliberate request, and dressing them as deletions taught people to stop
/// reading the deletions. Where the action can be undone — a saved screen's
/// delete — there is no question at all.
/// </summary>
/// <summary>A saved item whose deletion <see cref="Confirmations.DefinitionDelete"/> asks about.</summary>
internal enum DeletableDefinition
{
    BrowserProfile,
    AiProvider,
    McpServer,
    Credential,
    Route,
}

internal static class Confirmations
{
    public static ConfirmationDialog FileDelete(
        bool isFolder,
        string name,
        string provider,
        bool hasVersionHistory) =>
        new(new ConfirmationDialogOptions
        {
            Heading = isFolder
                ? ShellText.ConfirmDeleteFolderHeading
                : ShellText.ConfirmDeleteFileHeading,
            Detail = ShellText.ConfirmFileDeleteDetail(name, provider),
            Notice = hasVersionHistory
                ? ShellText.ConfirmFileDeleteNoticeVersioned
                : ShellText.ConfirmFileDeleteNoticePermanent,
            ConfirmLabel = ShellText.ConfirmFileDeleteButton,
            Intent = ConfirmationIntent.Destructive,
        });

    public static ConfirmationDialog DefinitionDelete(DeletableDefinition definition, string name) =>
        new(new ConfirmationDialogOptions
        {
            Heading = definition switch
            {
                DeletableDefinition.BrowserProfile => ShellText.ConfirmDeleteBrowserProfileHeading,
                DeletableDefinition.AiProvider => ShellText.ConfirmDeleteAiProviderHeading,
                DeletableDefinition.McpServer => ShellText.ConfirmDeleteMcpServerHeading,
                DeletableDefinition.Credential => ShellText.ConfirmDeleteCredentialHeading,
                DeletableDefinition.Route => ShellText.ConfirmDeleteRouteHeading,
                _ => throw new ArgumentOutOfRangeException(nameof(definition), definition, null),
            },
            Detail = ShellText.ConfirmDefinitionDeleteDetail(name),
            Notice = ShellText.ConfirmDefinitionDeleteNotice,
            ConfirmLabel = CommonText.Delete,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmDeleteAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelDeleteAccessibleName,
        });

    public static ConfirmationDialog DiscardChanges(
        string? heading = null,
        string? detail = null) =>
        new(new ConfirmationDialogOptions
        {
            Heading = heading ?? ShellText.ConfirmDiscardLayoutHeading,
            Detail = detail ?? ShellText.ConfirmDiscardLayoutDetail,
            ConfirmLabel = CommonText.DiscardChanges,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmDiscardAccessibleName,
        });

    /// <summary>
    /// The save alert a window with unsaved edits asks as it closes: Save,
    /// Don't Save, or Cancel to keep editing.
    /// </summary>
    public static ConfirmationDialog SaveChanges(string heading, string detail) =>
        new(new ConfirmationDialogOptions
        {
            Heading = heading,
            Detail = detail,
            ConfirmLabel = CommonText.Save,
            AlternateLabel = ShellText.ConfirmDontSave,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmSaveChangesAccessibleName,
            CancelAutomationName = ShellText.ConfirmKeepEditingAccessibleName,
        });

    public static ConfirmationDialog WorkspaceIsolationRestart(
        string workspaceName,
        bool rebuildsIsolate = false) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmWorkspaceRestartHeading(workspaceName),
            Detail = ShellText.ConfirmWorkspaceRestartDetail,
            Notice = rebuildsIsolate
                ? ShellText.ConfirmWorkspaceRestartNoticeRebuild
                : ShellText.ConfirmWorkspaceRestartNotice,
            ConfirmLabel = ShellText.ConfirmWorkspaceRestartButton,
            // Running terminals end, and whatever they held ends with them.
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmWorkspaceRestartAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelWorkspaceRestartAccessibleName,
        });

    public static ConfirmationDialog RecreateWorkspaceIsolation(string workspaceName) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmRecreateEnvironmentHeading(workspaceName),
            Detail = ShellText.ConfirmRecreateEnvironmentDetail,
            Notice = ShellText.ConfirmRecreateEnvironmentNotice,
            ConfirmLabel = ShellText.ConfirmRecreateEnvironmentButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmRecreateEnvironmentAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelRecreateEnvironmentAccessibleName,
        });

    public static ConfirmationDialog GitDiscardChange(int count, string firstPath)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstPath);
        return new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = GitText.DiscardChangesHeading(count),
            Detail = GitText.DiscardChangesDetail(count, firstPath, count - 1),
            Notice = ShellText.ConfirmGitDiscardNotice,
            ConfirmLabel = GitText.DiscardChangesButton(count),
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmGitDiscardAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitDiscardAccessibleName,
        });
    }

    public static ConfirmationDialog GitMergeBranch(string sourceBranch, string targetBranch) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitMergeHeading(sourceBranch, targetBranch),
            Detail = ShellText.ConfirmGitMergeDetail,
            Notice = ShellText.ConfirmGitMergeNotice,
            ConfirmLabel = ShellText.ConfirmGitMergeButton,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmGitMergeAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitMergeAccessibleName,
        });

    public static ConfirmationDialog GitPushBranch(string branch, string remote) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitPushHeading(branch, remote),
            Detail = ShellText.ConfirmGitPushDetail,
            ConfirmLabel = ShellText.ConfirmGitPushButton,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmGitPushAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitPushAccessibleName,
        });

    public static ConfirmationDialog GitRebaseBranch(string currentBranch, string ontoBranch) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitRebaseHeading(currentBranch, ontoBranch),
            Detail = ShellText.ConfirmGitRebaseDetail(currentBranch, ontoBranch),
            Notice = ShellText.ConfirmGitRebaseNotice,
            ConfirmLabel = ShellText.ConfirmGitRebaseButton,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmGitRebaseAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitRebaseAccessibleName,
        });

    public static ConfirmationDialog GitDropStash(string subject) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitDropStashHeading,
            Detail = ShellText.ConfirmGitDropStashDetail(subject),
            Notice = ShellText.ConfirmGitDropStashNotice,
            ConfirmLabel = ShellText.ConfirmGitDropStashButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmGitDropStashAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitDropStashAccessibleName,
        });

    public static ConfirmationDialog GitDeleteBranch(string name) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitDeleteBranchHeading(name),
            Detail = ShellText.ConfirmGitDeleteBranchDetail,
            Notice = ShellText.ConfirmGitDeleteBranchNotice,
            ConfirmLabel = ShellText.ConfirmGitDeleteBranchButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmGitDeleteBranchAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitDeleteBranchAccessibleName,
        });

    public static ConfirmationDialog GitTrustRepository(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitTrustHeading,
            Detail = ShellText.ConfirmGitTrustDetail(path),
            Notice = ShellText.ConfirmGitTrustNotice,
            ConfirmLabel = ShellText.ConfirmGitTrustButton,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmGitTrustAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitTrustAccessibleName,
        });
    }

    public static ConfirmationDialog GitRemoveRemote(string name) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmGitRemoveRemoteHeading(name),
            Detail = ShellText.ConfirmGitRemoveRemoteDetail,
            Notice = ShellText.ConfirmGitRemoveRemoteNotice,
            ConfirmLabel = ShellText.ConfirmGitRemoveRemoteButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmGitRemoveRemoteAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelGitRemoveRemoteAccessibleName,
        });

    /// <summary>
    /// Something that could not be done, or a precondition the person has to
    /// change: what went wrong, answered with OK. The Git log window is kept
    /// for real command output, not for messages like these.
    /// </summary>
    public static ConfirmationDialog Problem(string heading, string detail) =>
        new(new ConfirmationDialogOptions
        {
            Heading = heading,
            Detail = detail,
            ConfirmLabel = CommonText.Ok,
            ShowsCancel = false,
            Intent = ConfirmationIntent.Acknowledge,
        });

    public static ConfirmationDialog HistoryClear() =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmHistoryClearHeading,
            Detail = ShellText.ConfirmHistoryClearDetail,
            Notice = ShellText.ConfirmHistoryClearNotice,
            ConfirmLabel = CommonText.Clear,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmHistoryClearAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelHistoryClearAccessibleName,
        });

    public static ConfirmationDialog HistoryReset() =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmHistoryResetHeading,
            Detail = ShellText.ConfirmHistoryResetDetail,
            Notice = ShellText.ConfirmHistoryResetNotice,
            ConfirmLabel = ShellText.ConfirmHistoryResetButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmHistoryResetAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelHistoryResetAccessibleName,
        });

    public static ConfirmationDialog HistoryRetentionChange(HistoryRetentionOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmHistoryRetentionHeading,
            Detail = $"{option.DisplayName}: {option.Description}",
            Notice = ShellText.ConfirmHistoryRetentionNotice,
            ConfirmLabel = ShellText.ConfirmApplyAndPruneButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmHistoryRetentionAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelHistoryRetentionAccessibleName,
        });
    }

    public static ConfirmationDialog AgentHistoryRetentionChange(
        AgentHistoryRetentionOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmAgentRetentionHeading,
            Detail = option.Description + ".",
            Notice = ShellText.ConfirmAgentRetentionNotice,
            ConfirmLabel = ShellText.ConfirmApplyAndPruneButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmAgentRetentionAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelAgentRetentionAccessibleName,
        });
    }

    public static ConfirmationDialog AgentConversationDelete(string title) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmAgentConversationDeleteHeading,
            Detail = ShellText.ConfirmAgentConversationDeleteDetail(title),
            Notice = ShellText.ConfirmAgentConversationDeleteNotice,
            ConfirmLabel = ShellText.ConfirmAgentConversationDeleteButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmAgentConversationDeleteAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelAgentConversationDeleteAccessibleName,
        });

    public static ConfirmationDialog AgentSavedScreenTarget(
        AgentSavedScreenLiveTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmAgentTabHeading(target.TabName),
            Detail = ShellText.ConfirmAgentTabDetail(
                CommonText.PanelCountInSentence(target.PanelCount),
                target.WorkspaceName,
                target.TemplateName,
                target.TemplateRevision.ToString(CultureInfo.InvariantCulture)),
            Notice = ShellText.ConfirmAgentTabNotice,
            ConfirmLabel = ShellText.ConfirmAgentTabButton,
            Intent = ConfirmationIntent.Confirm,
            ConfirmAutomationName = ShellText.ConfirmAgentTabAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelAgentTabAccessibleName,
        });
    }

    public static ConfirmationDialog LocalArtifactClear(LocalArtifactItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var (heading, confirmAutomationName) = item.Kind switch
        {
            LocalArtifactKind.Cache => (
                ShellText.ConfirmClearCacheHeading,
                ShellText.ConfirmClearCacheAccessibleName),
            LocalArtifactKind.InactiveApplicationLogs => (
                ShellText.ConfirmClearLogsHeading,
                ShellText.ConfirmClearLogsAccessibleName),
            _ => (
                ShellText.ConfirmClearFilesHeading,
                ShellText.ConfirmClearSelectedAccessibleName),
        };
        return LocalArtifactClear(
            heading,
            ShellText.ConfirmClearArtifactDetail(item.FileCountLabel, item.SizeLabel),
            confirmAutomationName);
    }

    public static ConfirmationDialog LocalArtifactClear(
        string? heading = null,
        string? detail = null,
        string? confirmAutomationName = null) =>
        new(new ConfirmationDialogOptions
        {
            Heading = heading ?? ShellText.ConfirmClearSelectedHeading,
            Detail = detail ?? ShellText.ConfirmClearSelectedDetail,
            Notice = ShellText.ConfirmClearArtifactNotice,
            ConfirmLabel = ShellText.ConfirmClearFilesButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = confirmAutomationName ?? ShellText.ConfirmClearSelectedAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelClearArtifactAccessibleName,
        });

    public static ConfirmationDialog RecoveryDataClear(
        string? heading = null,
        string? detail = null,
        string? confirmLabel = null) =>
        new(new ConfirmationDialogOptions
        {
            Heading = heading ?? ShellText.ConfirmRecoveryClearHeading,
            Detail = detail ?? ShellText.ConfirmRecoveryClearDetail,
            Notice = ShellText.ConfirmRecoveryClearNotice,
            ConfirmLabel = confirmLabel ?? ShellText.ConfirmRecoveryClearButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmRecoveryClearAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelRecoveryClearAccessibleName,
        });

    public static ConfirmationDialog TerminateWorkspace(string workspaceName, int tabCount) =>
        new(TerminateWorkspaceOptions(workspaceName, tabCount));

    /// <summary>
    /// Asked every time Terminate Workspace… is chosen, whether or not a
    /// session in it is busy: the menu item names an act, not a tidy-up, and
    /// its ellipsis promises the question.
    /// </summary>
    internal static ConfirmationDialogOptions TerminateWorkspaceOptions(
        string workspaceName,
        int tabCount)
    {
        return new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmTerminateWorkspaceHeading(workspaceName),
            Detail = ShellText.ConfirmTerminateWorkspaceDetail(tabCount),
            ConfirmLabel = ShellText.ConfirmTerminateButton,
            // Ending sessions that may still be working loses that work.
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmTerminateWorkspaceAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelTerminateWorkspaceAccessibleName,
        };
    }

    public static ConfirmationDialog CloseScope(
        CloseScopeResult.ConfirmationRequired confirmation) =>
        new(CloseScopeOptions(confirmation));

    internal static ConfirmationDialogOptions CloseScopeOptions(
        CloseScopeResult.ConfirmationRequired confirmation)
    {
        ArgumentNullException.ThrowIfNull(confirmation);
        // Alert headings and buttons are title case, like every other macOS
        // alert title; the detail under them is a sentence.
        return new ConfirmationDialogOptions
        {
            Heading = confirmation.Scope switch
            {
                CloseScopeKind.Panel => ShellText.ConfirmClosePanelHeading,
                CloseScopeKind.Tab => ShellText.ConfirmCloseTabHeading,
                // Terminate, not close: a tab or a window is put away and its
                // sessions happen to end, while this is asked for in order to
                // end them. The word should say which one you are doing.
                CloseScopeKind.Workspace => ShellText.ConfirmTerminateThisWorkspaceHeading,
                // The window, not the app: other windows, Quick Terminal and,
                // on macOS, the app itself keep running after this one closes.
                // Quitting asks its own question.
                CloseScopeKind.Window => ShellText.ConfirmCloseWindowHeading,
                CloseScopeKind.Session => ShellText.ConfirmCloseSessionHeading,
                _ => ShellText.ConfirmCloseSessionsHeading,
            },
            // Not "has active work" — that claims more than the signal
            // supports; idleness is inferred from prompt shape and can only be
            // confirmed, never refuted.
            Detail = ShellText.ConfirmCloseDetail(confirmation.Sessions.Count),
            Notice = string.Join(
                Environment.NewLine,
                confirmation.Sessions.Select(item => $"• {item.Title} — {item.Detail}")),
            ConfirmLabel = confirmation.Scope == CloseScopeKind.Window
                ? ShellText.ConfirmCloseWindowButton
                : ShellText.ConfirmCloseAnywayButton,
            // Ending a session that may still be working loses that work.
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmForceCloseAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelCloseAccessibleName,
            SuppressionLabel = DontAskAgain,
        };
    }

    /// <summary>
    /// The one question quitting asks, however many windows are open: what is
    /// still running everywhere, counted together, with Quit and Cancel.
    /// </summary>
    public static ConfirmationDialog QuitApplication(RunningSessionCensus census) =>
        new(QuitApplicationOptions(census));

    internal static ConfirmationDialogOptions QuitApplicationOptions(RunningSessionCensus census)
    {
        ArgumentNullException.ThrowIfNull(census);
        return new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmQuitHeading,
            Detail = census.Describe(),
            Notice = string.Join(
                Environment.NewLine,
                census.Sessions.Select(item => $"• {item.Title} — {item.Detail}")),
            ConfirmLabel = ShellText.ConfirmQuitButton,
            Intent = ConfirmationIntent.Destructive,
            ConfirmAutomationName = ShellText.ConfirmQuitAccessibleName,
            CancelAutomationName = ShellText.ConfirmCancelQuitAccessibleName,
            SuppressionLabel = DontAskAgain,
        };
    }

    private static string DontAskAgain => ShellText.ConfirmDontAskAgain;

    public static ConfirmationDialog OperationError(string message) =>
        new(new ConfirmationDialogOptions
        {
            Heading = ShellText.ConfirmCloseErrorHeading,
            Detail = message,
            ConfirmLabel = CommonText.Ok,
            ShowsCancel = false,
            Intent = ConfirmationIntent.Acknowledge,
            ConfirmAutomationName = ShellText.ConfirmDismissErrorAccessibleName,
        });
}
