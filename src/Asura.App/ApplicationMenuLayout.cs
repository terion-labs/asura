using System.Collections.Immutable;
using System.Globalization;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App;

internal abstract record MenuNode;

internal sealed record MenuSeparatorNode : MenuNode
{
    public static MenuSeparatorNode Instance { get; } = new();
}

internal sealed record MenuSubmenuNode(string Title, ImmutableArray<MenuNode> Items) : MenuNode;

/// <summary>
/// One menu item that runs a registry command.
/// </summary>
/// <param name="StateTitle">
/// A <see cref="CommandStates"/> fact and the title to show while it holds,
/// for items such as Show Sidebar / Hide Sidebar.
/// </param>
/// <param name="CheckedWhen">A fact that puts a check mark beside the item.</param>
/// <param name="Fallback">
/// The command to run instead while this one is unavailable. Close Tab closes
/// the window when there is no tab, as in Safari and Terminal.
/// </param>
internal sealed record MenuCommandNode(
    string Title,
    CommandId Command,
    ImmutableDictionary<string, string> Arguments,
    (string State, string Title)? StateTitle = null,
    string? CheckedWhen = null,
    CommandId? Fallback = null) : MenuNode;

/// <summary>
/// The structure of Asura's menu bar. Every item runs a command from
/// <see cref="BuiltInCommands.Registry"/>, so the menus, the command palette
/// and keymaps share one command vocabulary.
/// </summary>
internal static class ApplicationMenuLayout
{
    public static string WindowMenuTitle => WorkspacesText.MenuWindowMenu;
    public static string HelpMenuTitle => WorkspacesText.MenuHelpMenu;

    /// <summary>
    /// Terminal commands the menu leaves to the terminal keymap. They are
    /// keystroke translations for the shell, and a menu key equivalent would
    /// take those keys away from it. The Edit menu's Copy, Paste, Select All
    /// and Find reach the terminal versions of those commands.
    /// </summary>
    public static IReadOnlySet<CommandId> TerminalKeystrokeCommands { get; } = new HashSet<CommandId>
    {
        BuiltInCommands.Copy,
        BuiltInCommands.Paste,
        BuiltInCommands.SelectAll,
        BuiltInCommands.Find,
        BuiltInCommands.MoveWordLeft,
        BuiltInCommands.MoveWordRight,
        BuiltInCommands.DeleteWordBackward,
        BuiltInCommands.DeleteWordForward,
        BuiltInCommands.MoveToLineStart,
        BuiltInCommands.MoveToLineEnd,
        BuiltInCommands.SendInterrupt,
        BuiltInCommands.SendEndOfFile,
        BuiltInCommands.ClearScreen,
        BuiltInCommands.SendPrefix,
    };

    /// <summary>The application menu's own items, before Avalonia's standard ones.</summary>
    public static ImmutableArray<MenuNode> ApplicationMenu { get; } =
    [
        Item(WorkspacesText.MenuAboutAsura, BuiltInCommands.About),
        MenuSeparatorNode.Instance,
        Item(WorkspacesText.MenuSettingsEllipsis, BuiltInCommands.ShowSettings),
        Item(WorkspacesText.MenuCheckForUpdatesEllipsis, BuiltInCommands.CheckForUpdates),
        MenuSeparatorNode.Instance,
        Item(WorkspacesText.MenuInstallCommandLineToolEllipsis, BuiltInCommands.InstallCommandLineTool),
    ];

    public static ImmutableArray<MenuSubmenuNode> MenuBar { get; } =
    [
        new(WorkspacesText.MenuFileMenu,
        [
            Item(CommonText.NewWindow, BuiltInCommands.NewWindow),
            Item(WorkspacesText.MenuNewTerminalTab, BuiltInCommands.NewTerminalTab),
            Item(WorkspacesText.MenuNewTabEllipsis, BuiltInCommands.NewTab),
            Item(WorkspacesText.MenuReopenClosedTab, BuiltInCommands.ReopenClosedTab),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuCloseTab, BuiltInCommands.CloseTab) with { Fallback = BuiltInCommands.CloseWindow },
            Item(WorkspacesText.MenuCloseOtherTabs, BuiltInCommands.CloseOtherTabs),
            Item(WorkspacesText.MenuCloseWindow, BuiltInCommands.CloseWindow),
            Item(WorkspacesText.MenuClosePanel, BuiltInCommands.ClosePanel),
            MenuSeparatorNode.Instance,

            // The agent's conversation, where Messages keeps its own; the
            // history's row menu deletes the conversation it was opened on.
            Item(WorkspacesText.MenuDeleteConversationEllipsis, BuiltInCommands.DeleteAgentConversation),
        ]),
        new(WorkspacesText.MenuEditMenu,
        [
            Item(CommonText.Undo, BuiltInCommands.EditUndo),
            Item(WorkspacesText.MenuRedo, BuiltInCommands.EditRedo),
            MenuSeparatorNode.Instance,
            Item(CommonText.Cut, BuiltInCommands.EditCut),
            Item(CommonText.Copy, BuiltInCommands.EditCopy),
            Item(CommonText.Paste, BuiltInCommands.EditPaste),
            Item(WorkspacesText.MenuPasteAndMatchStyle, BuiltInCommands.EditPasteAndMatchStyle),
            Item(CommonText.Delete, BuiltInCommands.EditDelete),
            Item(CommonText.SelectAll, BuiltInCommands.EditSelectAll),
            MenuSeparatorNode.Instance,
            new MenuSubmenuNode(WorkspacesText.MenuFindMenu,
            [
                Item(WorkspacesText.MenuFindEllipsis, BuiltInCommands.EditFind),
                Item(WorkspacesText.MenuFindNext, BuiltInCommands.EditFindNext),
                Item(WorkspacesText.MenuFindPrevious, BuiltInCommands.EditFindPrevious),
                Item(WorkspacesText.MenuUseSelectionForFind, BuiltInCommands.EditUseSelectionForFind),
                Item(WorkspacesText.MenuJumpToSelection, BuiltInCommands.EditJumpToSelection),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuSearchInPanel, BuiltInCommands.EditPanelSearch),
            ]),
        ]),
        new(WorkspacesText.MenuViewMenu,
        [
            Toggle(WorkspacesText.MenuShowSidebar, WorkspacesText.MenuHideSidebar, BuiltInCommands.ToggleSidebar, CommandStates.IsSidebarVisible),
            Toggle(
                WorkspacesText.MenuShowAgentPanel,
                WorkspacesText.MenuHideAgentPanel,
                BuiltInCommands.ToggleAgentPanel,
                CommandStates.IsAgentPanelVisible),
            MenuSeparatorNode.Instance,
            Item(ShellText.CliAgents, BuiltInCommands.ToggleCliAgents),
            Item(ShellText.CliNextInput, BuiltInCommands.NextCliAgent),
            Item(WorkspacesText.MenuCommandPaletteEllipsis, BuiltInCommands.ShowCommandPalette),
            Toggle(
                WorkspacesText.MenuShowQuickTerminal,
                WorkspacesText.MenuHideQuickTerminal,
                BuiltInCommands.ToggleQuickTerminal,
                CommandStates.IsQuickTerminalVisible),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuActualSize, BuiltInCommands.ResetFontSize),
            Item(WorkspacesText.MenuBigger, BuiltInCommands.IncreaseFontSize),
            Item(WorkspacesText.MenuSmaller, BuiltInCommands.DecreaseFontSize),
            MenuSeparatorNode.Instance,
            Toggle(
                WorkspacesText.MenuEnterFullScreen,
                WorkspacesText.MenuExitFullScreen,
                BuiltInCommands.ToggleFullScreen,
                CommandStates.IsFullScreen),
        ]),
        new(WorkspacesText.MenuTerminalMenu,
        [
            Item(WorkspacesText.MenuClearScrollback, BuiltInCommands.ClearScrollback),
            Item(WorkspacesText.MenuEnterCopyMode, BuiltInCommands.EnterTerminalCopyMode),
        ]),
        new(WorkspacesText.MenuPanelMenu,
        [
            Item(WorkspacesText.MenuAddPanelEllipsis, BuiltInCommands.AddPanel),
            Item(WorkspacesText.MenuLayoutDesignerEllipsis, BuiltInCommands.ShowLayoutDesigner),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuSplitRight, BuiltInCommands.SplitPanel, ("orientation", "left-right")),
            Item(WorkspacesText.MenuSplitDown, BuiltInCommands.SplitPanel, ("orientation", "top-bottom")),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuFocusPanelLeft, BuiltInCommands.FocusPanel, ("direction", "left")),
            Item(WorkspacesText.MenuFocusPanelRight, BuiltInCommands.FocusPanel, ("direction", "right")),
            Item(WorkspacesText.MenuFocusPanelUp, BuiltInCommands.FocusPanel, ("direction", "up")),
            Item(WorkspacesText.MenuFocusPanelDown, BuiltInCommands.FocusPanel, ("direction", "down")),
            Item(WorkspacesText.MenuFocusNextPanel, BuiltInCommands.FocusPanel, ("direction", "next")),
            Item(WorkspacesText.MenuFocusPreviousPanel, BuiltInCommands.FocusPanel, ("direction", "previous")),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuZoomPanel, BuiltInCommands.TogglePanelZoom) with { CheckedWhen = CommandStates.IsPanelZoomed },
            MenuSeparatorNode.Instance,

            // Each panel's context menu, so every item there has a menu-bar
            // path that menu search finds. The focused panel runs them; the
            // others' stay dimmed.
            new MenuSubmenuNode(WorkspacesText.MenuDockerMenu,
            [
                Item(WorkspacesText.MenuShowLogs, BuiltInCommands.DockerShowLogs),
                Item(WorkspacesText.MenuBrowseFiles, BuiltInCommands.DockerBrowseFiles),
                Item(WorkspacesText.MenuOpenShellInNewTab, BuiltInCommands.DockerOpenShell),
                Item(WorkspacesText.MenuShowJson, BuiltInCommands.DockerShowJson),
                MenuSeparatorNode.Instance,
                Item(CommonText.Start, BuiltInCommands.DockerStart),
                Item(CommonText.Stop, BuiltInCommands.DockerStop),
                Item(CommonText.Restart, BuiltInCommands.DockerRestart),
                Item(WorkspacesText.MenuPause, BuiltInCommands.DockerPause),
                Item(WorkspacesText.MenuResume, BuiltInCommands.DockerResume),
                MenuSeparatorNode.Instance,
                Item(CommonText.CopyName, BuiltInCommands.DockerCopyName),
                Item(WorkspacesText.MenuCopyId, BuiltInCommands.DockerCopyId),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuStartAll, BuiltInCommands.DockerStackStart),
                Item(WorkspacesText.MenuStopAll, BuiltInCommands.DockerStackStop),
                Item(WorkspacesText.MenuRestartRunning, BuiltInCommands.DockerStackRestart),
                Item(WorkspacesText.MenuPauseRunning, BuiltInCommands.DockerStackPause),
                Item(WorkspacesText.MenuResumePaused, BuiltInCommands.DockerStackResume),
                Toggle(WorkspacesText.MenuCollapseStack, WorkspacesText.MenuExpandStack, BuiltInCommands.DockerStackToggle, CommandStates.IsDockerStackCollapsed),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuKubernetesMenu,
            [
                Item(WorkspacesText.MenuShowLogs, BuiltInCommands.KubernetesShowLogs),
                Item(WorkspacesText.MenuOpenPodTerminal, BuiltInCommands.KubernetesOpenTerminal),
                Item(WorkspacesText.MenuPortForwardEllipsis, BuiltInCommands.KubernetesPortForward),
                Item(WorkspacesText.MenuEditManifestEllipsis, BuiltInCommands.KubernetesEditManifest),
                MenuSeparatorNode.Instance,
                Plural(CommonText.CopyName, WorkspacesText.MenuCopyNames, BuiltInCommands.KubernetesCopyName),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDeleteEllipsis, BuiltInCommands.KubernetesDelete),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuBrowserMenu,
            [
                Item(WorkspacesText.MenuReloadPage, BuiltInCommands.BrowserReload),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuFilesMenu,
            [
                Item(CommonText.Open, BuiltInCommands.FilesOpen),
                Item(WorkspacesText.MenuOpenWithDefaultApp, BuiltInCommands.FilesOpenExternally),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDownloadEllipsis, BuiltInCommands.FilesDownload),
                Item(WorkspacesText.MenuUploadEllipsis, BuiltInCommands.FilesUpload),
                Item(WorkspacesText.MenuTransferEllipsis, BuiltInCommands.FilesTransfer),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuNewFolderEllipsis, BuiltInCommands.FilesNewFolder),
                Item(WorkspacesText.MenuRenameEllipsis, BuiltInCommands.FilesRename),
                Item(CommonText.CopyName, BuiltInCommands.FilesCopyName),
                Item(WorkspacesText.MenuCopyPath, BuiltInCommands.FilesCopyPath),
                Item(WorkspacesText.MenuPermissionsEllipsis, BuiltInCommands.FilesPermissions),
                Item(CommonText.Refresh, BuiltInCommands.FilesRefresh),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDeleteEllipsis, BuiltInCommands.FilesDelete)
                    with { StateTitle = (CommandStates.MovesToTrash, WorkspacesText.MenuMoveToTrash) },
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuDatabaseMenu,
            [
                Item(WorkspacesText.MenuReconnect, BuiltInCommands.DatabaseReconnect),
                Toggle(CommonText.Connect, CommonText.Disconnect, BuiltInCommands.DatabaseToggleConnection, CommandStates.IsDatabaseConnected),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuOpenInNewTab, BuiltInCommands.DatabaseOpenObjectInTab),
                Item(WorkspacesText.MenuOpenInNewPanel, BuiltInCommands.DatabaseOpenObjectInPanel),
                Item(WorkspacesText.MenuOpenStructure, BuiltInCommands.DatabaseOpenStructure),
                Item(CommonText.CopyName, BuiltInCommands.DatabaseCopyObjectName),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuOpenCellEditorEllipsis, BuiltInCommands.DatabaseOpenCellEditor),
                Item(WorkspacesText.MenuCopyRow, BuiltInCommands.DatabaseCopyRow),
                Item(WorkspacesText.MenuCopyCellValue, BuiltInCommands.DatabaseCopyCell),
                Item(WorkspacesText.MenuCopyAllColumnValues, BuiltInCommands.DatabaseCopyColumn),
                Item(WorkspacesText.MenuCopyRowAsJson, BuiltInCommands.DatabaseCopyRowAsJson),
                Item(WorkspacesText.MenuCopyRowAsCsv, BuiltInCommands.DatabaseCopyRowAsCsv),
                Item(WorkspacesText.MenuCopyRowAsSqlInsert, BuiltInCommands.DatabaseCopyRowAsInsert),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuFilterByCellValue, BuiltInCommands.DatabaseFilterEqual),
                Item(WorkspacesText.MenuFilterExcludingCellValue, BuiltInCommands.DatabaseFilterNotEqual),
                Item(WorkspacesText.MenuFilterLessThanCellValue, BuiltInCommands.DatabaseFilterLessThan),
                Item(WorkspacesText.MenuFilterLessThanOrEqualToCellValue, BuiltInCommands.DatabaseFilterLessThanOrEqual),
                Item(WorkspacesText.MenuFilterGreaterThanCellValue, BuiltInCommands.DatabaseFilterGreaterThan),
                Item(WorkspacesText.MenuFilterGreaterThanOrEqualToCellValue, BuiltInCommands.DatabaseFilterGreaterThanOrEqual),
                Item(WorkspacesText.MenuFilterContainingCellValue, BuiltInCommands.DatabaseFilterContains),
                Item(WorkspacesText.MenuFilterNotContainingCellValue, BuiltInCommands.DatabaseFilterNotContains),
                Item(WorkspacesText.MenuFilterStartingWithCellValue, BuiltInCommands.DatabaseFilterStartsWith),
                Item(WorkspacesText.MenuFilterEndingWithCellValue, BuiltInCommands.DatabaseFilterEndsWith),
                Item(WorkspacesText.MenuFilterWhereColumnInCellValue, BuiltInCommands.DatabaseFilterIn),
                Item(WorkspacesText.MenuFilterWhereColumnNotInCellValue, BuiltInCommands.DatabaseFilterNotIn),
                Item(WorkspacesText.MenuFilterWhereColumnIsNull, BuiltInCommands.DatabaseFilterIsNull),
                Item(WorkspacesText.MenuFilterWhereColumnIsNotNull, BuiltInCommands.DatabaseFilterIsNotNull),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuExportPageEllipsis, BuiltInCommands.DatabaseExportPage),
                MenuSeparatorNode.Instance,
                Item(CommonText.Refresh, BuiltInCommands.DatabaseRefresh),
                MenuSeparatorNode.Instance,
                Item(CommonText.Paste, BuiltInCommands.DatabasePaste),
                Item(WorkspacesText.MenuSetValueToEmpty, BuiltInCommands.DatabaseSetEmpty),
                Item(WorkspacesText.MenuSetValueToNull, BuiltInCommands.DatabaseSetNull),
                Item(WorkspacesText.MenuSetValueToDefault, BuiltInCommands.DatabaseSetDefault),
                Item(WorkspacesText.MenuSetValueFromFileEllipsis, BuiltInCommands.DatabaseSetFromFile),
                Item(WorkspacesText.MenuAddRow, BuiltInCommands.DatabaseAddRow),
                Item(WorkspacesText.MenuDuplicateRow, BuiltInCommands.DatabaseDuplicateRow),
                Item(WorkspacesText.MenuImportCsvEllipsis, BuiltInCommands.DatabaseImportCsv),
                MenuSeparatorNode.Instance,
                Plural(WorkspacesText.MenuDeleteRow, WorkspacesText.MenuDeleteRows, BuiltInCommands.DatabaseDeleteRow),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuProcessesMenu,
            [
                Item(CommonText.CopyName, BuiltInCommands.ProcessesCopyName),
                Item(WorkspacesText.MenuCopyProcessId, BuiltInCommands.ProcessesCopyProcessId),
                MenuSeparatorNode.Instance,
                Item(CommonText.Refresh, BuiltInCommands.ProcessesRefresh),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuRedisMenu,
            [
                Item(WorkspacesText.MenuRemoveEntry, BuiltInCommands.RedisRemoveEntry),
            ]),
        ]),
        new(WorkspacesText.MenuWorkspaceMenu,
        [
            Item(WorkspacesText.MenuShowPreviousWorkspace, BuiltInCommands.PreviousWorkspace),
            Item(WorkspacesText.MenuShowNextWorkspace, BuiltInCommands.NextWorkspace),
            MenuSeparatorNode.Instance,
            .. Positions(9, position => Item(
                WorkspacesText.MenuGoToWorkspace(Ordinal(position)),
                BuiltInCommands.SelectWorkspace,
                Position(position))),
            MenuSeparatorNode.Instance,
            new MenuSubmenuNode(WorkspacesText.MenuMoveTabToWorkspaceMenu,
            [
                .. Positions(9, position => Item(
                    WorkspacesText.MenuWorkspaceAtPosition(Ordinal(position)),
                    BuiltInCommands.MoveTabToWorkspace,
                    Position(position))),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuMovePanelToWorkspaceMenu,
            [
                .. Positions(9, position => Item(
                    WorkspacesText.MenuWorkspaceAtPosition(Ordinal(position)),
                    BuiltInCommands.MovePanelToWorkspace,
                    Position(position))),
            ]),
            MenuSeparatorNode.Instance,

            // The rail tile's menu, for the workspace in front: ending it
            // comes last, behind a separator, as it does there.
            Item(WorkspacesText.MenuWorkspaceSettingsEllipsis, BuiltInCommands.EditWorkspace),
            Item(WorkspacesText.MenuSaveWorkspaceLayout, BuiltInCommands.SaveWorkspaceLayout),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuTerminateWorkspaceEllipsis, BuiltInCommands.TerminateWorkspace),
        ]),
        // The focused Git panel's core commands. Those that ask something
        // first open the same dialogs as the panel's own buttons and rows.
        new(WorkspacesText.MenuGitMenu,
        [
            Item(WorkspacesText.MenuRefreshRepository, BuiltInCommands.GitRefresh),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuStageAllChanges, BuiltInCommands.GitStageAll),
            Item(WorkspacesText.MenuUnstageAllChanges, BuiltInCommands.GitUnstageAll),
            Item(WorkspacesText.MenuCommitStagedChanges, BuiltInCommands.GitCommit),
            Item(WorkspacesText.MenuStashChangesEllipsis, BuiltInCommands.GitStash),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuFetchEllipsis, BuiltInCommands.GitFetch),
            Item(WorkspacesText.MenuPull, BuiltInCommands.GitPull),
            Item(WorkspacesText.MenuPush, BuiltInCommands.GitPush),
            Item(WorkspacesText.MenuSyncWithRemote, BuiltInCommands.GitSync),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuNewBranchEllipsis, BuiltInCommands.GitNewBranch),
            Item(WorkspacesText.MenuMergeBranchEllipsis, BuiltInCommands.GitMerge),
            Item(WorkspacesText.MenuRebaseBranchEllipsis, BuiltInCommands.GitRebase),
            MenuSeparatorNode.Instance,

            // The panel's context menus, one submenu per list, grouped as the
            // context menus group them. Each acts on the row selected in its
            // list of the focused Git panel and is dimmed otherwise.
            new MenuSubmenuNode(WorkspacesText.MenuBranchMenu,
            [
                Item(WorkspacesText.MenuCheckOutBranch, BuiltInCommands.GitBranchCheckout),
                Item(WorkspacesText.MenuCheckOutBranchAsWorktreeEllipsis, BuiltInCommands.GitBranchCheckoutWorktree),
                Item(WorkspacesText.MenuFastForwardToUpstream, BuiltInCommands.GitBranchFastForward),
                Item(WorkspacesText.MenuPushBranchEllipsis, BuiltInCommands.GitBranchPush),
                Item(WorkspacesText.MenuMergeIntoCurrentBranchEllipsis, BuiltInCommands.GitBranchMerge),
                Item(WorkspacesText.MenuRebaseCurrentBranchOntoBranchEllipsis, BuiltInCommands.GitBranchRebase),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuNewTagAtBranchEllipsis, BuiltInCommands.GitBranchNewTag),
                Item(WorkspacesText.MenuRenameBranchEllipsis, BuiltInCommands.GitBranchRename),
                Item(WorkspacesText.MenuCopyBranchName, BuiltInCommands.GitBranchCopyName),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDeleteBranchEllipsis, BuiltInCommands.GitBranchDelete),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuTagMenu,
            [
                Item(WorkspacesText.MenuCopyTagName, BuiltInCommands.GitTagCopyName),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDeleteTagEllipsis, BuiltInCommands.GitTagDelete),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuRemoteMenu,
            [
                Item(WorkspacesText.MenuFetchRemote, BuiltInCommands.GitRemoteFetch),
                Item(WorkspacesText.MenuEditRemoteEllipsis, BuiltInCommands.GitRemoteEdit),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuRemoveRemoteEllipsis, BuiltInCommands.GitRemoteRemove),
            ]),
            MenuSeparatorNode.Instance,
            new MenuSubmenuNode(WorkspacesText.MenuCommitMenu,
            [
                Item(WorkspacesText.MenuNewBranchAtCommitEllipsis, BuiltInCommands.GitCommitNewBranch),
                Item(WorkspacesText.MenuNewTagAtCommitEllipsis, BuiltInCommands.GitCommitNewTag),
                Item(WorkspacesText.MenuCheckOutCommitEllipsis, BuiltInCommands.GitCommitCheckout),
                Plural(WorkspacesText.MenuCherryPickCommitEllipsis, WorkspacesText.MenuCherryPickCommitsEllipsis, BuiltInCommands.GitCommitCherryPick),
                Plural(WorkspacesText.MenuRevertCommitEllipsis, WorkspacesText.MenuRevertCommitsEllipsis, BuiltInCommands.GitCommitRevert),
                Item(WorkspacesText.MenuInteractiveRebaseEllipsis, BuiltInCommands.GitCommitInteractiveRebase),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuCompareWithLocalChanges, BuiltInCommands.GitCommitCompareLocal),
                Item(WorkspacesText.MenuCompareRevisionsEllipsis, BuiltInCommands.GitCommitCompare),
                Item(WorkspacesText.MenuOpenCommitOnHost, BuiltInCommands.GitCommitOpenOnHost),
                Item(WorkspacesText.MenuSaveCommitAsPatchEllipsis, BuiltInCommands.GitCommitSavePatch),
                Item(WorkspacesText.MenuCopyCommitSha, BuiltInCommands.GitCommitCopySha),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuResetBranchToCommitKeepingStagedChangesEllipsis, BuiltInCommands.GitCommitResetSoft),
                Item(WorkspacesText.MenuResetBranchToCommitKeepingWorkingChangesEllipsis, BuiltInCommands.GitCommitResetMixed),
                Item(WorkspacesText.MenuResetBranchToCommitDiscardingTrackedChangesEllipsis, BuiltInCommands.GitCommitResetHard),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuFileMenu,
            [
                Item(WorkspacesText.MenuFileHistoryAndBlameEllipsis, BuiltInCommands.GitFileHistory),
                Item(WorkspacesText.MenuCompareInExternalDiffToolEllipsis, BuiltInCommands.GitFileExternalDiff),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuCopyPatch, BuiltInCommands.GitFileCopyPatch),
                Item(WorkspacesText.MenuSavePatchEllipsis, BuiltInCommands.GitFileSavePatch),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuIgnoreFileEllipsis, BuiltInCommands.GitFileIgnore),
                Item(WorkspacesText.MenuIgnoreExtensionEllipsis, BuiltInCommands.GitFileIgnoreExtension),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuStageHunk, BuiltInCommands.GitHunkStage),
                Item(WorkspacesText.MenuUnstageHunk, BuiltInCommands.GitHunkUnstage),
            ]),
            MenuSeparatorNode.Instance,
            new MenuSubmenuNode(WorkspacesText.MenuStashMenu,
            [
                Item(WorkspacesText.MenuApplyStash, BuiltInCommands.GitStashApply),
                Item(WorkspacesText.MenuPopStash, BuiltInCommands.GitStashPop),
                Item(WorkspacesText.MenuShowStashPatchEllipsis, BuiltInCommands.GitStashShowPatch),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuDropStashEllipsis, BuiltInCommands.GitStashDrop),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuWorktreeMenu,
            [
                Item(WorkspacesText.MenuOpenWorktree, BuiltInCommands.GitWorktreeOpen),
                Item(WorkspacesText.MenuLockWorktreeEllipsis, BuiltInCommands.GitWorktreeLock),
                Item(WorkspacesText.MenuUnlockWorktreeEllipsis, BuiltInCommands.GitWorktreeUnlock),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuRemoveWorktreeEllipsis, BuiltInCommands.GitWorktreeRemove),
            ]),
            new MenuSubmenuNode(WorkspacesText.MenuSubmoduleMenu,
            [
                Item(WorkspacesText.MenuOpenSubmodule, BuiltInCommands.GitSubmoduleOpen),
                Item(WorkspacesText.MenuSubmoduleDetailsEllipsis, BuiltInCommands.GitSubmoduleDetails),
                Item(WorkspacesText.MenuUpdateSubmoduleEllipsis, BuiltInCommands.GitSubmoduleUpdate),
                Item(WorkspacesText.MenuSyncSubmoduleEllipsis, BuiltInCommands.GitSubmoduleSync),
                MenuSeparatorNode.Instance,
                Item(WorkspacesText.MenuRemoveSubmoduleEllipsis, BuiltInCommands.GitSubmoduleRemove),
            ]),
        ]),
        new(WindowMenuTitle,
        [
            Item(WorkspacesText.MenuMinimize, BuiltInCommands.MinimizeWindow),
            Item(WorkspacesText.MenuZoom, BuiltInCommands.ZoomWindow),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuShowPreviousTab, BuiltInCommands.PreviousTab),
            Item(WorkspacesText.MenuShowNextTab, BuiltInCommands.NextTab),
            Item(WorkspacesText.MenuShowLastActiveTab, BuiltInCommands.LastTab),
            new MenuSubmenuNode(WorkspacesText.MenuGoToTabMenu,
            [
                .. Positions(10, position => Item(
                    WorkspacesText.MenuTabAtPosition(Ordinal(position)),
                    BuiltInCommands.SelectTab,
                    Position(position))),
            ]),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuMoveTabLeft, BuiltInCommands.MoveTabLeft),
            Item(WorkspacesText.MenuMoveTabRight, BuiltInCommands.MoveTabRight),
            Item(WorkspacesText.MenuRenameTabEllipsis, BuiltInCommands.RenameTab),
            Item(WorkspacesText.MenuChangeTabIconEllipsis, BuiltInCommands.ChangeTabIcon),
            Item(WorkspacesText.MenuMoveTabToNewWindow, BuiltInCommands.MoveTabToNewWindow),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuMoveFocusToNextArea, BuiltInCommands.FocusNextArea),
            Item(WorkspacesText.MenuMoveFocusToPreviousArea, BuiltInCommands.FocusPreviousArea),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuBringAllToFront, BuiltInCommands.BringAllToFront),
        ]),
        new(HelpMenuTitle,
        [
            Item(WorkspacesText.MenuAsuraHelp, BuiltInCommands.ShowHelp),
            Item(WorkspacesText.MenuKeyboardShortcuts, BuiltInCommands.ShowKeyboardShortcuts),
            Item(WorkspacesText.MenuReleaseNotes, BuiltInCommands.ShowReleaseNotes),
            MenuSeparatorNode.Instance,
            Item(WorkspacesText.MenuReportAnIssueEllipsis, BuiltInCommands.ReportIssue),
        ]),
    ];

    /// <summary>Every command item, in menu order, including the application menu's.</summary>
    public static IEnumerable<MenuCommandNode> AllCommands() =>
        Flatten(ApplicationMenu).Concat(MenuBar.SelectMany(menu => Flatten(menu.Items)));

    private static IEnumerable<MenuCommandNode> Flatten(IEnumerable<MenuNode> nodes)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case MenuCommandNode command:
                    yield return command;
                    break;
                case MenuSubmenuNode submenu:
                    foreach (var child in Flatten(submenu.Items))
                    {
                        yield return child;
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static MenuCommandNode Item(
        string title,
        CommandId command,
        params (string Name, string Value)[] arguments) => new(
            title,
            command,
            arguments.ToImmutableDictionary(
                argument => argument.Name,
                argument => argument.Value,
                StringComparer.Ordinal));

    private static MenuCommandNode Toggle(
        string title,
        string titleWhenOn,
        CommandId command,
        string state) => Item(title, command) with { StateTitle = (state, titleWhenOn) };

    /// <summary>An item that names the plural while more than one thing is selected.</summary>
    private static MenuCommandNode Plural(string title, string plural, CommandId command) =>
        Toggle(title, plural, command, CommandStates.HasMultipleSelection);

    /// <summary>A zero-based position as the one-based number the menu shows.</summary>
    private static string Ordinal(int position) =>
        (position + 1).ToString(CultureInfo.InvariantCulture);

    private static (string Name, string Value) Position(int position) =>
        ("position", position.ToString(CultureInfo.InvariantCulture));

    private static IEnumerable<MenuNode> Positions(int count, Func<int, MenuNode> create) =>
        Enumerable.Range(0, count).Select(create);
}
