using Asura.Core.Vocabulary;

namespace Asura.Core;

public static class BuiltInCommands
{
    private static readonly Lazy<CommandRegistry> RegistryFactory = new(CreateRegistry);

    // The same commands built in English, read only for their titles: the
    // palette matches them so the English name people know still finds a
    // command. Never handed out, so nothing runs from it.
    private static readonly Lazy<CommandRegistry> EnglishRegistryFactory = new(() => EnglishText.Of(CreateRegistry));

    public static CommandId NewTab { get; } = new("tab.new");
    public static CommandId SplitPanel { get; } = new("panel.split");
    public static CommandId FocusPanel { get; } = new("panel.focus");
    public static CommandId TogglePanelZoom { get; } = new("panel.zoom.toggle");
    public static CommandId ClosePanel { get; } = new("panel.close");
    public static CommandId RenameTab { get; } = new("tab.rename");
    public static CommandId ChangeTabIcon { get; } = new("tab.change-icon");
    public static CommandId CloseTab { get; } = new("tab.close");
    public static CommandId MoveTabLeft { get; } = new("tab.move-left");
    public static CommandId MoveTabRight { get; } = new("tab.move-right");
    public static CommandId MoveTabToWorkspace { get; } = new("tab.move-to-workspace");
    public static CommandId MoveTabToNewWindow { get; } = new("tab.move-to-new-window");
    public static CommandId CloseOtherTabs { get; } = new("tab.close-others");
    public static CommandId MovePanelToWorkspace { get; } = new("panel.move-to-workspace");
    public static CommandId NextTab { get; } = new("tab.next");
    public static CommandId PreviousTab { get; } = new("tab.previous");
    public static CommandId LastTab { get; } = new("tab.last");
    public static CommandId SelectTab { get; } = new("tab.select-position");
    public static CommandId SelectWorkspace { get; } = new("workspace.select-position");
    public static CommandId NextWorkspace { get; } = new("workspace.next");
    public static CommandId PreviousWorkspace { get; } = new("workspace.previous");

    // The rail tile's menu, for the workspace in front in the menu bar.
    public static CommandId EditWorkspace { get; } = new("workspace.edit");
    public static CommandId SaveWorkspaceLayout { get; } = new("workspace.save-layout");
    public static CommandId TerminateWorkspace { get; } = new("workspace.terminate");

    /// <summary>
    /// A saved conversation's menu in the agent's history, for the
    /// conversation the agent panel shows in the menu bar.
    /// </summary>
    public static CommandId DeleteAgentConversation { get; } = new("agent.delete-conversation");
    public static CommandId EnterTerminalCopyMode { get; } = new("terminal.copy-mode");
    public static CommandId SendPrefix { get; } = new("terminal.send-prefix");
    public static CommandId FocusNextArea { get; } = new("window.focus-next-area");
    public static CommandId FocusPreviousArea { get; } = new("window.focus-previous-area");

    public static CommandId Copy { get; } = new("terminal.copy");
    public static CommandId Paste { get; } = new("terminal.paste");
    public static CommandId SelectAll { get; } = new("terminal.select-all");
    public static CommandId MoveWordLeft { get; } = new("terminal.word-left");
    public static CommandId MoveWordRight { get; } = new("terminal.word-right");
    public static CommandId DeleteWordBackward { get; } = new("terminal.delete-word-backward");
    public static CommandId DeleteWordForward { get; } = new("terminal.delete-word-forward");
    public static CommandId MoveToLineStart { get; } = new("terminal.line-start");
    public static CommandId MoveToLineEnd { get; } = new("terminal.line-end");
    public static CommandId Find { get; } = new("terminal.find");
    public static CommandId IncreaseFontSize { get; } = new("terminal.font-increase");
    public static CommandId DecreaseFontSize { get; } = new("terminal.font-decrease");
    public static CommandId ResetFontSize { get; } = new("terminal.font-reset");
    public static CommandId ClearScrollback { get; } = new("terminal.clear-scrollback");
    public static CommandId SendInterrupt { get; } = new("terminal.send-interrupt");
    public static CommandId SendEndOfFile { get; } = new("terminal.send-eof");
    public static CommandId ClearScreen { get; } = new("terminal.clear-screen");

    public static CommandId About { get; } = new("app.about");
    public static CommandId ShowSettings { get; } = new("app.settings");
    public static CommandId CheckForUpdates { get; } = new("app.check-for-updates");
    public static CommandId InstallCommandLineTool { get; } = new("app.install-command-line-tool");

    public static CommandId NewWindow { get; } = new("window.new");
    public static CommandId CloseWindow { get; } = new("window.close");
    public static CommandId MinimizeWindow { get; } = new("window.minimize");
    public static CommandId ZoomWindow { get; } = new("window.zoom");
    public static CommandId ToggleFullScreen { get; } = new("window.toggle-full-screen");
    public static CommandId BringAllToFront { get; } = new("window.bring-all-to-front");

    public static CommandId NewTerminalTab { get; } = new("tab.new-terminal");
    public static CommandId ReopenClosedTab { get; } = new("tab.reopen-closed");

    public static CommandId ToggleSidebar { get; } = new("view.toggle-sidebar");
    public static CommandId ToggleCliAgents { get; } = new("view.cli-agents");
    public static CommandId NextCliAgent { get; } = new("view.next-cli-agent-input");
    public static CommandId ToggleAgentPanel { get; } = new("view.toggle-agent-panel");
    public static CommandId ShowCommandPalette { get; } = new("view.command-palette");
    public static CommandId ToggleQuickTerminal { get; } = new("view.toggle-quick-terminal");

    public static CommandId AddPanel { get; } = new("panel.add");
    public static CommandId ShowLayoutDesigner { get; } = new("layout.designer");

    public static CommandId EditUndo { get; } = new("edit.undo");
    public static CommandId EditRedo { get; } = new("edit.redo");
    public static CommandId EditCut { get; } = new("edit.cut");
    public static CommandId EditCopy { get; } = new("edit.copy");
    public static CommandId EditPaste { get; } = new("edit.paste");
    public static CommandId EditPasteAndMatchStyle { get; } = new("edit.paste-and-match-style");
    public static CommandId EditDelete { get; } = new("edit.delete");
    public static CommandId EditSelectAll { get; } = new("edit.select-all");
    public static CommandId EditFind { get; } = new("edit.find");
    public static CommandId EditFindNext { get; } = new("edit.find-next");
    public static CommandId EditFindPrevious { get; } = new("edit.find-previous");
    public static CommandId EditUseSelectionForFind { get; } = new("edit.use-selection-for-find");
    public static CommandId EditJumpToSelection { get; } = new("edit.jump-to-selection");
    public static CommandId EditPanelSearch { get; } = new("edit.panel-search");

    public static CommandId GitRefresh { get; } = new("git.refresh");
    public static CommandId GitStageAll { get; } = new("git.stage-all");
    public static CommandId GitUnstageAll { get; } = new("git.unstage-all");
    public static CommandId GitCommit { get; } = new("git.commit");
    public static CommandId GitPull { get; } = new("git.pull");
    public static CommandId GitPush { get; } = new("git.push");
    public static CommandId GitSync { get; } = new("git.sync");
    public static CommandId GitFetch { get; } = new("git.fetch");
    public static CommandId GitNewBranch { get; } = new("git.new-branch");
    public static CommandId GitMerge { get; } = new("git.merge");
    public static CommandId GitRebase { get; } = new("git.rebase");
    public static CommandId GitStash { get; } = new("git.stash");

    // The Git panel's context menus, repeated in the Git menu's submenus.
    public static CommandId GitBranchCheckout { get; } = new("git.branch-checkout");
    public static CommandId GitBranchCheckoutWorktree { get; } = new("git.branch-checkout-worktree");
    public static CommandId GitBranchFastForward { get; } = new("git.branch-fast-forward");
    public static CommandId GitBranchPush { get; } = new("git.branch-push");
    public static CommandId GitBranchMerge { get; } = new("git.branch-merge");
    public static CommandId GitBranchRebase { get; } = new("git.branch-rebase");
    public static CommandId GitBranchNewTag { get; } = new("git.branch-new-tag");
    public static CommandId GitBranchRename { get; } = new("git.branch-rename");
    public static CommandId GitBranchCopyName { get; } = new("git.branch-copy-name");
    public static CommandId GitBranchDelete { get; } = new("git.branch-delete");
    public static CommandId GitTagCopyName { get; } = new("git.tag-copy-name");
    public static CommandId GitTagDelete { get; } = new("git.tag-delete");
    public static CommandId GitRemoteFetch { get; } = new("git.remote-fetch");
    public static CommandId GitRemoteEdit { get; } = new("git.remote-edit");
    public static CommandId GitRemoteRemove { get; } = new("git.remote-remove");
    public static CommandId GitCommitNewBranch { get; } = new("git.commit-new-branch");
    public static CommandId GitCommitNewTag { get; } = new("git.commit-new-tag");
    public static CommandId GitCommitCheckout { get; } = new("git.commit-checkout");
    public static CommandId GitCommitCherryPick { get; } = new("git.commit-cherry-pick");
    public static CommandId GitCommitRevert { get; } = new("git.commit-revert");
    public static CommandId GitCommitInteractiveRebase { get; } = new("git.commit-interactive-rebase");
    public static CommandId GitCommitCompareLocal { get; } = new("git.commit-compare-local");
    public static CommandId GitCommitCompare { get; } = new("git.commit-compare");
    public static CommandId GitCommitOpenOnHost { get; } = new("git.commit-open-on-host");
    public static CommandId GitCommitSavePatch { get; } = new("git.commit-save-patch");
    public static CommandId GitCommitCopySha { get; } = new("git.commit-copy-sha");
    public static CommandId GitCommitResetSoft { get; } = new("git.commit-reset-soft");
    public static CommandId GitCommitResetMixed { get; } = new("git.commit-reset-mixed");
    public static CommandId GitCommitResetHard { get; } = new("git.commit-reset-hard");
    public static CommandId GitFileHistory { get; } = new("git.file-history");
    public static CommandId GitFileExternalDiff { get; } = new("git.file-external-diff");
    public static CommandId GitFileCopyPatch { get; } = new("git.file-copy-patch");
    public static CommandId GitFileSavePatch { get; } = new("git.file-save-patch");
    public static CommandId GitFileIgnore { get; } = new("git.file-ignore");
    public static CommandId GitFileIgnoreExtension { get; } = new("git.file-ignore-extension");
    public static CommandId GitHunkStage { get; } = new("git.hunk-stage");
    public static CommandId GitHunkUnstage { get; } = new("git.hunk-unstage");
    public static CommandId GitStashApply { get; } = new("git.stash-apply");
    public static CommandId GitStashPop { get; } = new("git.stash-pop");
    public static CommandId GitStashShowPatch { get; } = new("git.stash-show-patch");
    public static CommandId GitStashDrop { get; } = new("git.stash-drop");
    public static CommandId GitWorktreeOpen { get; } = new("git.worktree-open");
    public static CommandId GitWorktreeLock { get; } = new("git.worktree-lock");
    public static CommandId GitWorktreeUnlock { get; } = new("git.worktree-unlock");
    public static CommandId GitWorktreeRemove { get; } = new("git.worktree-remove");
    public static CommandId GitSubmoduleOpen { get; } = new("git.submodule-open");
    public static CommandId GitSubmoduleDetails { get; } = new("git.submodule-details");
    public static CommandId GitSubmoduleUpdate { get; } = new("git.submodule-update");
    public static CommandId GitSubmoduleSync { get; } = new("git.submodule-sync");
    public static CommandId GitSubmoduleRemove { get; } = new("git.submodule-remove");

    public static CommandId DockerShowLogs { get; } = new("docker.show-logs");
    public static CommandId DockerBrowseFiles { get; } = new("docker.browse-files");
    public static CommandId DockerOpenShell { get; } = new("docker.open-shell");
    public static CommandId DockerShowJson { get; } = new("docker.show-json");
    public static CommandId DockerStart { get; } = new("docker.start");
    public static CommandId DockerStop { get; } = new("docker.stop");
    public static CommandId DockerRestart { get; } = new("docker.restart");
    public static CommandId DockerPause { get; } = new("docker.pause");
    public static CommandId DockerResume { get; } = new("docker.resume");
    public static CommandId DockerCopyName { get; } = new("docker.copy-name");
    public static CommandId DockerCopyId { get; } = new("docker.copy-id");
    public static CommandId DockerStackStart { get; } = new("docker.stack-start");
    public static CommandId DockerStackStop { get; } = new("docker.stack-stop");
    public static CommandId DockerStackRestart { get; } = new("docker.stack-restart");
    public static CommandId DockerStackPause { get; } = new("docker.stack-pause");
    public static CommandId DockerStackResume { get; } = new("docker.stack-resume");
    public static CommandId DockerStackToggle { get; } = new("docker.stack-toggle");

    public static CommandId KubernetesShowLogs { get; } = new("kubernetes.show-logs");
    public static CommandId KubernetesOpenTerminal { get; } = new("kubernetes.open-terminal");
    public static CommandId KubernetesPortForward { get; } = new("kubernetes.port-forward");
    public static CommandId KubernetesEditManifest { get; } = new("kubernetes.edit-manifest");
    public static CommandId KubernetesCopyName { get; } = new("kubernetes.copy-name");
    public static CommandId KubernetesDelete { get; } = new("kubernetes.delete");

    public static CommandId FilesOpen { get; } = new("files.open");
    public static CommandId FilesOpenExternally { get; } = new("files.open-externally");
    public static CommandId FilesDownload { get; } = new("files.download");
    public static CommandId FilesUpload { get; } = new("files.upload");
    public static CommandId FilesTransfer { get; } = new("files.transfer");
    public static CommandId FilesNewFolder { get; } = new("files.new-folder");
    public static CommandId FilesRename { get; } = new("files.rename");
    public static CommandId FilesCopyName { get; } = new("files.copy-name");
    public static CommandId FilesCopyPath { get; } = new("files.copy-path");
    public static CommandId FilesPermissions { get; } = new("files.permissions");
    public static CommandId FilesRefresh { get; } = new("files.refresh");
    public static CommandId FilesDelete { get; } = new("files.delete");

    public static CommandId BrowserReload { get; } = new("browser.reload");

    public static CommandId DatabaseReconnect { get; } = new("database.reconnect");
    public static CommandId DatabaseToggleConnection { get; } = new("database.toggle-connection");
    public static CommandId DatabaseOpenObjectInTab { get; } = new("database.open-object-in-tab");
    public static CommandId DatabaseOpenObjectInPanel { get; } = new("database.open-object-in-panel");
    public static CommandId DatabaseOpenStructure { get; } = new("database.open-structure");
    public static CommandId DatabaseCopyObjectName { get; } = new("database.copy-object-name");
    public static CommandId DatabaseOpenCellEditor { get; } = new("database.open-cell-editor");
    public static CommandId DatabaseCopyRow { get; } = new("database.copy-row");
    public static CommandId DatabaseCopyCell { get; } = new("database.copy-cell");
    public static CommandId DatabaseCopyColumn { get; } = new("database.copy-column");
    public static CommandId DatabaseCopyRowAsJson { get; } = new("database.copy-row-json");
    public static CommandId DatabaseCopyRowAsCsv { get; } = new("database.copy-row-csv");
    public static CommandId DatabaseCopyRowAsInsert { get; } = new("database.copy-row-insert");
    public static CommandId DatabaseFilterEqual { get; } = new("database.filter-equal");
    public static CommandId DatabaseFilterNotEqual { get; } = new("database.filter-not-equal");
    public static CommandId DatabaseFilterLessThan { get; } = new("database.filter-less-than");
    public static CommandId DatabaseFilterLessThanOrEqual { get; } = new("database.filter-less-than-or-equal");
    public static CommandId DatabaseFilterGreaterThan { get; } = new("database.filter-greater-than");
    public static CommandId DatabaseFilterGreaterThanOrEqual { get; } = new("database.filter-greater-than-or-equal");
    public static CommandId DatabaseFilterContains { get; } = new("database.filter-contains");
    public static CommandId DatabaseFilterNotContains { get; } = new("database.filter-not-contains");
    public static CommandId DatabaseFilterStartsWith { get; } = new("database.filter-starts-with");
    public static CommandId DatabaseFilterEndsWith { get; } = new("database.filter-ends-with");
    public static CommandId DatabaseFilterIn { get; } = new("database.filter-in");
    public static CommandId DatabaseFilterNotIn { get; } = new("database.filter-not-in");
    public static CommandId DatabaseFilterIsNull { get; } = new("database.filter-is-null");
    public static CommandId DatabaseFilterIsNotNull { get; } = new("database.filter-is-not-null");
    public static CommandId DatabaseExportPage { get; } = new("database.export-page");
    public static CommandId DatabaseRefresh { get; } = new("database.refresh");
    public static CommandId DatabasePaste { get; } = new("database.paste");
    public static CommandId DatabaseSetEmpty { get; } = new("database.set-empty");
    public static CommandId DatabaseSetNull { get; } = new("database.set-null");
    public static CommandId DatabaseSetDefault { get; } = new("database.set-default");
    public static CommandId DatabaseSetFromFile { get; } = new("database.set-from-file");
    public static CommandId DatabaseAddRow { get; } = new("database.add-row");
    public static CommandId DatabaseDuplicateRow { get; } = new("database.duplicate-row");
    public static CommandId DatabaseImportCsv { get; } = new("database.import-csv");
    public static CommandId DatabaseDeleteRow { get; } = new("database.delete-row");

    public static CommandId ProcessesCopyName { get; } = new("processes.copy-name");
    public static CommandId ProcessesCopyProcessId { get; } = new("processes.copy-process-id");
    public static CommandId ProcessesRefresh { get; } = new("processes.refresh");

    public static CommandId RedisRemoveEntry { get; } = new("redis.remove-entry");

    /// <summary>
    /// The commands a focused panel carries out on what it shows: the items
    /// of the Docker, Kubernetes, Files, Database, Processes and Redis context menus,
    /// which the menu bar repeats under Panel, and of the Git panel's, which
    /// it repeats in the Git menu's submenus. The panel answers whether it
    /// can run each one now. The Git menu's own commands above the submenus
    /// run the panel view model's commands instead.
    /// </summary>
    public static IReadOnlySet<CommandId> PanelContextCommands { get; } = new HashSet<CommandId>
    {
        DockerShowLogs, DockerBrowseFiles, DockerOpenShell, DockerShowJson,
        DockerStart, DockerStop, DockerRestart, DockerPause, DockerResume,
        DockerCopyName, DockerCopyId,
        DockerStackStart, DockerStackStop, DockerStackRestart, DockerStackPause,
        DockerStackResume, DockerStackToggle,
        KubernetesShowLogs, KubernetesOpenTerminal, KubernetesPortForward,
        KubernetesEditManifest, KubernetesCopyName, KubernetesDelete,
        FilesOpen, FilesOpenExternally, FilesDownload, FilesUpload, FilesTransfer,
        FilesNewFolder, FilesRename, FilesCopyName, FilesCopyPath, FilesPermissions,
        FilesRefresh, FilesDelete,
        BrowserReload,
        DatabaseReconnect, DatabaseToggleConnection,
        DatabaseOpenObjectInTab, DatabaseOpenObjectInPanel, DatabaseOpenStructure,
        DatabaseCopyObjectName,
        DatabaseOpenCellEditor, DatabaseCopyRow, DatabaseCopyCell, DatabaseCopyColumn,
        DatabaseCopyRowAsJson, DatabaseCopyRowAsCsv, DatabaseCopyRowAsInsert,
        DatabaseFilterEqual, DatabaseFilterNotEqual, DatabaseFilterLessThan,
        DatabaseFilterLessThanOrEqual, DatabaseFilterGreaterThan,
        DatabaseFilterGreaterThanOrEqual, DatabaseFilterContains,
        DatabaseFilterNotContains, DatabaseFilterStartsWith, DatabaseFilterEndsWith,
        DatabaseFilterIn, DatabaseFilterNotIn, DatabaseFilterIsNull, DatabaseFilterIsNotNull,
        DatabaseExportPage, DatabaseRefresh, DatabasePaste, DatabaseSetEmpty,
        DatabaseSetNull, DatabaseSetDefault, DatabaseSetFromFile, DatabaseAddRow,
        DatabaseDuplicateRow, DatabaseImportCsv, DatabaseDeleteRow,
        ProcessesCopyName, ProcessesCopyProcessId, ProcessesRefresh,
        RedisRemoveEntry,
        GitBranchCheckout, GitBranchCheckoutWorktree, GitBranchFastForward, GitBranchPush, GitBranchMerge, GitBranchRebase, GitBranchNewTag, GitBranchRename, GitBranchCopyName, GitBranchDelete,
        GitTagCopyName, GitTagDelete,
        GitRemoteFetch, GitRemoteEdit, GitRemoteRemove,
        GitCommitNewBranch, GitCommitNewTag, GitCommitCheckout, GitCommitCherryPick, GitCommitRevert, GitCommitInteractiveRebase, GitCommitCompareLocal, GitCommitCompare, GitCommitOpenOnHost, GitCommitSavePatch, GitCommitCopySha, GitCommitResetSoft, GitCommitResetMixed, GitCommitResetHard,
        GitFileHistory, GitFileExternalDiff, GitFileCopyPatch, GitFileSavePatch, GitFileIgnore, GitFileIgnoreExtension, GitHunkStage, GitHunkUnstage,
        GitStashApply, GitStashPop, GitStashShowPatch, GitStashDrop,
        GitWorktreeOpen, GitWorktreeLock, GitWorktreeUnlock, GitWorktreeRemove,
        GitSubmoduleOpen, GitSubmoduleDetails, GitSubmoduleUpdate, GitSubmoduleSync, GitSubmoduleRemove,
    };

    public static CommandId ShowHelp { get; } = new("help.asura");
    public static CommandId ShowKeyboardShortcuts { get; } = new("help.keyboard-shortcuts");
    public static CommandId ShowReleaseNotes { get; } = new("help.release-notes");
    public static CommandId ReportIssue { get; } = new("help.report-issue");

    /// <summary>
    /// Commands that ship without a shortcut on purpose. Apple's standard
    /// menus leave these to the pointer, menu search and Full Keyboard Access;
    /// people can still bind them.
    /// </summary>
    public static IReadOnlySet<CommandId> UnboundByDefault { get; } = new HashSet<CommandId>
    {
        About,
        CheckForUpdates,
        InstallCommandLineTool,
        ChangeTabIcon,
        MoveTabToNewWindow,
        CloseOtherTabs,
        ZoomWindow,
        BringAllToFront,
        ToggleQuickTerminal,
        EditDelete,
        EditWorkspace,
        SaveWorkspaceLayout,
        TerminateWorkspace,
        DeleteAgentConversation,
        GitRefresh,
        GitStageAll,
        GitUnstageAll,
        GitCommit,
        GitPull,
        GitPush,
        GitSync,
        GitFetch,
        GitNewBranch,
        GitMerge,
        GitRebase,
        GitStash,
        DockerShowLogs,
        DockerBrowseFiles,
        DockerOpenShell,
        DockerShowJson,
        DockerStart,
        DockerStop,
        DockerRestart,
        DockerPause,
        DockerResume,
        DockerCopyName,
        DockerCopyId,
        DockerStackStart,
        DockerStackStop,
        DockerStackRestart,
        DockerStackPause,
        DockerStackResume,
        DockerStackToggle,
        KubernetesShowLogs,
        KubernetesOpenTerminal,
        KubernetesPortForward,
        KubernetesEditManifest,
        KubernetesCopyName,
        KubernetesDelete,
        FilesOpenExternally,
        FilesDownload,
        FilesUpload,
        FilesTransfer,
        FilesRename,
        FilesCopyName,
        FilesCopyPath,
        FilesPermissions,
        FilesRefresh,

        // The grid answers Command-C and Command-V for Copy Row and Paste,
        // which are the Edit menu's keys, and Delete Row takes the bare
        // Delete key, which no menu item may take from every field.
        DatabaseReconnect,
        DatabaseToggleConnection,
        DatabaseOpenObjectInTab,
        DatabaseOpenObjectInPanel,
        DatabaseOpenStructure,
        DatabaseCopyObjectName,
        DatabaseCopyRow,
        DatabaseCopyColumn,
        DatabaseCopyRowAsJson,
        DatabaseCopyRowAsCsv,
        DatabaseCopyRowAsInsert,
        DatabaseFilterEqual,
        DatabaseFilterNotEqual,
        DatabaseFilterLessThan,
        DatabaseFilterLessThanOrEqual,
        DatabaseFilterGreaterThan,
        DatabaseFilterGreaterThanOrEqual,
        DatabaseFilterContains,
        DatabaseFilterNotContains,
        DatabaseFilterStartsWith,
        DatabaseFilterEndsWith,
        DatabaseFilterIn,
        DatabaseFilterNotIn,
        DatabaseFilterIsNull,
        DatabaseFilterIsNotNull,
        DatabaseExportPage,
        DatabasePaste,
        DatabaseSetEmpty,
        DatabaseSetNull,
        DatabaseSetDefault,
        DatabaseSetFromFile,
        DatabaseDuplicateRow,
        DatabaseImportCsv,
        DatabaseDeleteRow,
        ProcessesCopyName,
        ProcessesCopyProcessId,
        ProcessesRefresh,
        RedisRemoveEntry,
        GitBranchCheckout,
        GitBranchCheckoutWorktree,
        GitBranchFastForward,
        GitBranchPush,
        GitBranchMerge,
        GitBranchRebase,
        GitBranchNewTag,
        GitBranchRename,
        GitBranchCopyName,
        GitBranchDelete,
        GitTagCopyName,
        GitTagDelete,
        GitRemoteFetch,
        GitRemoteEdit,
        GitRemoteRemove,
        GitCommitNewBranch,
        GitCommitNewTag,
        GitCommitCheckout,
        GitCommitCherryPick,
        GitCommitRevert,
        GitCommitInteractiveRebase,
        GitCommitCompareLocal,
        GitCommitCompare,
        GitCommitOpenOnHost,
        GitCommitSavePatch,
        GitCommitCopySha,
        GitCommitResetSoft,
        GitCommitResetMixed,
        GitCommitResetHard,
        GitFileHistory,
        GitFileExternalDiff,
        GitFileCopyPatch,
        GitFileSavePatch,
        GitFileIgnore,
        GitFileIgnoreExtension,
        GitHunkStage,
        GitHunkUnstage,
        GitStashApply,
        GitStashPop,
        GitStashShowPatch,
        GitStashDrop,
        GitWorktreeOpen,
        GitWorktreeLock,
        GitWorktreeUnlock,
        GitWorktreeRemove,
        GitSubmoduleOpen,
        GitSubmoduleDetails,
        GitSubmoduleUpdate,
        GitSubmoduleSync,
        GitSubmoduleRemove,
        ShowHelp,
        ShowKeyboardShortcuts,
        ShowReleaseNotes,
        ReportIssue,
    };

    public static CommandRegistry Registry => RegistryFactory.Value;

    /// <summary>
    /// The English titles of one invocation of a built-in command: its title,
    /// the title for <paramref name="arguments"/> ("Focus Panel Left"), and
    /// the title it takes in a state ("Hide Sidebar"). Empty for a command
    /// that is not built in.
    /// </summary>
    public static IReadOnlyList<string> EnglishTitles(
        CommandId id,
        IReadOnlyDictionary<string, string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (!EnglishRegistryFactory.Value.TryGet(id, out var command) || command is null)
        {
            return [];
        }

        // An invocation's title is read when asked for, so it is asked in English too.
        var invocationTitle = EnglishText.Of(() => command.TitleFor(arguments));
        return [.. new[] { command.Title, invocationTitle, command.StateTitle?.Title }
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
    }

    private static CommandRegistry CreateRegistry()
    {
        var orientationSchema = new CommandParameterSchema(
            [new CommandParameter("orientation", CommandParameterType.Choice, true, ["left-right", "top-bottom"])]);
        var directionSchema = new CommandParameterSchema(
            [new CommandParameter("direction", CommandParameterType.Choice, true, ["left", "right", "up", "down", "next", "previous"])]);
        var positionSchema = new CommandParameterSchema(
            [new CommandParameter("position", CommandParameterType.Integer, true)]);

        return new CommandRegistry(
        [
            // A new tab opens a workspace first when the window has none.
            Define(NewTab, WorkspacesText.MenuNewTabEllipsis, "Tabs", CommandContext.Window | CommandContext.Workspace),
            Define(
                SplitPanel,
                WorkspacesText.CommandSplitPanel,
                "Panels",
                CommandContext.Panel,
                orientationSchema,
                arguments => arguments.GetValueOrDefault("orientation") switch
                {
                    "left-right" => WorkspacesText.MenuSplitRight,
                    "top-bottom" => WorkspacesText.MenuSplitDown,
                    _ => null,
                }),
            Define(
                FocusPanel,
                WorkspacesText.CommandFocusPanel,
                "Panels",
                CommandContext.Panel,
                directionSchema,
                arguments => arguments.GetValueOrDefault("direction") switch
                {
                    "left" => WorkspacesText.MenuFocusPanelLeft,
                    "right" => WorkspacesText.MenuFocusPanelRight,
                    "up" => WorkspacesText.MenuFocusPanelUp,
                    "down" => WorkspacesText.MenuFocusPanelDown,
                    "next" => WorkspacesText.MenuFocusNextPanel,
                    "previous" => WorkspacesText.MenuFocusPreviousPanel,
                    _ => null,
                }),
            Define(TogglePanelZoom, WorkspacesText.MenuZoomPanel, "Panels", CommandContext.Panel),
            Define(ClosePanel, WorkspacesText.MenuClosePanel, "Panels", CommandContext.Panel),
            Define(RenameTab, WorkspacesText.MenuRenameTabEllipsis, "Tabs", CommandContext.Tab),
            Define(ChangeTabIcon, WorkspacesText.MenuChangeTabIconEllipsis, "Tabs", CommandContext.Tab),
            Define(CloseTab, WorkspacesText.MenuCloseTab, "Tabs", CommandContext.Tab),
            Define(
                CloseOtherTabs,
                WorkspacesText.MenuCloseOtherTabs,
                "Tabs",
                CommandContext.Tab,
                state: CommandStates.HasOtherTabs),
            Define(MoveTabLeft, WorkspacesText.MenuMoveTabLeft, "Tabs", CommandContext.Tab),
            Define(MoveTabRight, WorkspacesText.MenuMoveTabRight, "Tabs", CommandContext.Tab),
            Define(
                MoveTabToWorkspace,
                WorkspacesText.CommandMoveTabToOpenWorkspace,
                "Tabs",
                CommandContext.Tab,
                positionSchema,
                arguments => PositionTitle(WorkspacesText.CommandMoveTabToWorkspaceAt, arguments)),
            Define(
                MovePanelToWorkspace,
                WorkspacesText.CommandMovePanelToOpenWorkspace,
                "Panels",
                CommandContext.Panel,
                positionSchema,
                arguments => PositionTitle(WorkspacesText.CommandMovePanelToWorkspaceAt, arguments)),
            Define(
                MoveTabToNewWindow,
                WorkspacesText.MenuMoveTabToNewWindow,
                "Tabs",
                CommandContext.Tab,
                state: CommandStates.HasOtherTabs),
            Define(NextTab, WorkspacesText.MenuShowNextTab, "Tabs", CommandContext.Tab),
            Define(PreviousTab, WorkspacesText.MenuShowPreviousTab, "Tabs", CommandContext.Tab),
            Define(LastTab, WorkspacesText.MenuShowLastActiveTab, "Tabs", CommandContext.Tab),
            Define(
                SelectTab,
                WorkspacesText.CommandGoToTabByPosition,
                "Tabs",
                CommandContext.Tab,
                positionSchema,
                arguments => PositionTitle(WorkspacesText.CommandGoToTabAt, arguments)),
            Define(
                SelectWorkspace,
                WorkspacesText.CommandGoToWorkspaceByPosition,
                "Workspaces",
                CommandContext.Window,
                positionSchema,
                arguments => PositionTitle(WorkspacesText.MenuGoToWorkspace, arguments)),
            Define(NextWorkspace, WorkspacesText.MenuShowNextWorkspace, "Workspaces", CommandContext.Window),
            Define(PreviousWorkspace, WorkspacesText.MenuShowPreviousWorkspace, "Workspaces", CommandContext.Window),

            // The workspace in front, as its rail tile's menu acts on that
            // tile's workspace. The window reports which of them it can run.
            DefineSelectionCommand(EditWorkspace, WorkspacesText.MenuWorkspaceSettingsEllipsis, "Workspaces", CommandContext.Window),
            DefineSelectionCommand(SaveWorkspaceLayout, WorkspacesText.MenuSaveWorkspaceLayout, "Workspaces", CommandContext.Window),
            DefineSelectionCommand(TerminateWorkspace, WorkspacesText.MenuTerminateWorkspaceEllipsis, "Workspaces", CommandContext.Window),

            // The agent panel in front: the main window's, or Quick Terminal's
            // while it is the key window.
            DefineSelectionCommand(
                DeleteAgentConversation,
                WorkspacesText.MenuDeleteConversationEllipsis,
                "Agent",
                CommandContext.Window | CommandContext.QuickTerminal),
            Define(FocusNextArea, WorkspacesText.MenuMoveFocusToNextArea, "Window", CommandContext.Window),
            Define(FocusPreviousArea, WorkspacesText.MenuMoveFocusToPreviousArea, "Window", CommandContext.Window),
            Define(EnterTerminalCopyMode, WorkspacesText.MenuEnterCopyMode, "Terminal", CommandContext.Terminal),
            Define(SendPrefix, WorkspacesText.CommandSendLiteralPrefix, "Terminal", CommandContext.Terminal),
            Define(Copy, CommonText.Copy, "Terminal", CommandContext.Terminal),
            Define(Paste, CommonText.Paste, "Terminal", CommandContext.Terminal),
            Define(SelectAll, WorkspacesText.CommandSelectVisibleTerminalContent, "Terminal", CommandContext.Terminal),
            Define(MoveWordLeft, WorkspacesText.CommandMoveWordLeft, "Terminal", CommandContext.Terminal),
            Define(MoveWordRight, WorkspacesText.CommandMoveWordRight, "Terminal", CommandContext.Terminal),
            Define(DeleteWordBackward, WorkspacesText.CommandDeletePreviousWord, "Terminal", CommandContext.Terminal),
            Define(DeleteWordForward, WorkspacesText.CommandDeleteNextWord, "Terminal", CommandContext.Terminal),
            Define(MoveToLineStart, WorkspacesText.CommandMoveToLineStart, "Terminal", CommandContext.Terminal),
            Define(MoveToLineEnd, WorkspacesText.CommandMoveToLineEnd, "Terminal", CommandContext.Terminal),
            Define(Find, WorkspacesText.MenuFindEllipsis, "Terminal", CommandContext.Terminal),
            Define(IncreaseFontSize, WorkspacesText.MenuBigger, "Terminal", CommandContext.Terminal),
            Define(DecreaseFontSize, WorkspacesText.MenuSmaller, "Terminal", CommandContext.Terminal),
            Define(ResetFontSize, WorkspacesText.MenuActualSize, "Terminal", CommandContext.Terminal),
            Define(ClearScrollback, WorkspacesText.MenuClearScrollback, "Terminal", CommandContext.Terminal),
            Define(SendInterrupt, WorkspacesText.CommandSendInterrupt, "Terminal", CommandContext.Terminal),
            Define(SendEndOfFile, WorkspacesText.CommandSendEndOfFile, "Terminal", CommandContext.Terminal),
            Define(ClearScreen, WorkspacesText.CommandClearScreen, "Terminal", CommandContext.Terminal),

            Define(About, WorkspacesText.MenuAboutAsura, "Application", CommandContext.Global),
            Define(ShowSettings, WorkspacesText.MenuSettingsEllipsis, "Application", CommandContext.Global),
            Define(CheckForUpdates, WorkspacesText.MenuCheckForUpdatesEllipsis, "Application", CommandContext.Global),
            Define(InstallCommandLineTool, WorkspacesText.MenuInstallCommandLineToolEllipsis, "Application", CommandContext.Global),

            Define(NewWindow, CommonText.NewWindow, "Window", CommandContext.Global),
            Define(CloseWindow, WorkspacesText.MenuCloseWindow, "Window", CommandContext.Global),
            Define(MinimizeWindow, WorkspacesText.MenuMinimize, "Window", CommandContext.Global),
            Define(ZoomWindow, WorkspacesText.MenuZoom, "Window", CommandContext.Global),
            Define(
                ToggleFullScreen,
                WorkspacesText.MenuEnterFullScreen,
                "Window",
                CommandContext.Global,
                stateTitle: (CommandStates.IsFullScreen, WorkspacesText.MenuExitFullScreen)),
            Define(BringAllToFront, WorkspacesText.MenuBringAllToFront, "Window", CommandContext.Global),

            Define(NewTerminalTab, WorkspacesText.MenuNewTerminalTab, "Tabs", CommandContext.Global),
            Define(
                ReopenClosedTab,
                WorkspacesText.MenuReopenClosedTab,
                "Tabs",
                CommandContext.Workspace,
                state: CommandStates.CanReopenClosedTab),

            // A show/hide command names what it will do now, as the menu
            // bar does. Its plain title is the "show" form, which lists that
            // don't know the state, such as Keyboard Shortcuts, use.
            Define(
                ToggleSidebar,
                WorkspacesText.MenuShowSidebar,
                "View",
                CommandContext.Workspace,
                stateTitle: (CommandStates.IsSidebarVisible, WorkspacesText.MenuHideSidebar)),
            Define(
                ToggleAgentPanel,
                WorkspacesText.MenuShowAgentPanel,
                "View",
                CommandContext.Workspace,
                stateTitle: (CommandStates.IsAgentPanelVisible, WorkspacesText.MenuHideAgentPanel)),
            Define(ToggleCliAgents, ShellText.CliAgents, "View", CommandContext.Workspace),
            Define(NextCliAgent, ShellText.CliNextInput, "View", CommandContext.Workspace),
            Define(ShowCommandPalette, WorkspacesText.MenuCommandPaletteEllipsis, "View", CommandContext.Window),
            Define(
                ToggleQuickTerminal,
                WorkspacesText.MenuShowQuickTerminal,
                "View",
                CommandContext.Global,
                stateTitle: (CommandStates.IsQuickTerminalVisible, WorkspacesText.MenuHideQuickTerminal)),

            Define(AddPanel, WorkspacesText.MenuAddPanelEllipsis, "Panels", CommandContext.Tab),
            Define(ShowLayoutDesigner, WorkspacesText.MenuLayoutDesignerEllipsis, "Panels", CommandContext.Window),

            Define(EditUndo, CommonText.Undo, "Edit", CommandContext.Global, state: CommandStates.CanUndo),
            Define(EditRedo, WorkspacesText.MenuRedo, "Edit", CommandContext.Global, state: CommandStates.CanRedo),
            Define(EditCut, CommonText.Cut, "Edit", CommandContext.Global, state: CommandStates.CanCut),
            Define(EditCopy, CommonText.Copy, "Edit", CommandContext.Global, state: CommandStates.CanCopy),
            Define(EditPaste, CommonText.Paste, "Edit", CommandContext.Global, state: CommandStates.CanPaste),
            Define(
                EditPasteAndMatchStyle,
                WorkspacesText.MenuPasteAndMatchStyle,
                "Edit",
                CommandContext.Global,
                state: CommandStates.CanPaste),
            Define(EditDelete, CommonText.Delete, "Edit", CommandContext.Global, state: CommandStates.CanDelete),
            Define(EditSelectAll, CommonText.SelectAll, "Edit", CommandContext.Global, state: CommandStates.CanSelectAll),
            Define(EditFind, WorkspacesText.MenuFindEllipsis, "Edit", CommandContext.Global, state: CommandStates.CanFind),
            Define(EditFindNext, WorkspacesText.MenuFindNext, "Edit", CommandContext.Global, state: CommandStates.CanFindNext),
            Define(EditFindPrevious, WorkspacesText.MenuFindPrevious, "Edit", CommandContext.Global, state: CommandStates.CanFindNext),
            Define(
                EditUseSelectionForFind,
                WorkspacesText.MenuUseSelectionForFind,
                "Edit",
                CommandContext.Global,
                state: CommandStates.CanUseSelectionForFind),
            Define(
                EditJumpToSelection,
                WorkspacesText.MenuJumpToSelection,
                "Edit",
                CommandContext.Global,
                state: CommandStates.CanJumpToSelection),
            Define(EditPanelSearch, WorkspacesText.MenuSearchInPanel, "Edit", CommandContext.Global, state: CommandStates.CanFind),

            DefinePanelCommand(GitRefresh, WorkspacesText.MenuRefreshRepository, "Git"),
            DefinePanelCommand(GitStageAll, WorkspacesText.MenuStageAllChanges, "Git"),
            DefinePanelCommand(GitUnstageAll, WorkspacesText.MenuUnstageAllChanges, "Git"),
            DefinePanelCommand(GitCommit, WorkspacesText.MenuCommitStagedChanges, "Git"),
            DefinePanelCommand(GitPull, WorkspacesText.MenuPull, "Git"),
            DefinePanelCommand(GitPush, WorkspacesText.MenuPush, "Git"),
            DefinePanelCommand(GitSync, WorkspacesText.MenuSyncWithRemote, "Git"),
            DefinePanelCommand(GitFetch, WorkspacesText.MenuFetchEllipsis, "Git"),
            DefinePanelCommand(GitNewBranch, WorkspacesText.MenuNewBranchEllipsis, "Git"),
            DefinePanelCommand(GitMerge, WorkspacesText.MenuMergeBranchEllipsis, "Git"),
            DefinePanelCommand(GitRebase, WorkspacesText.MenuRebaseBranchEllipsis, "Git"),
            DefinePanelCommand(GitStash, WorkspacesText.MenuStashChangesEllipsis, "Git"),

            // Each panel's context menu, in its order. The context menus take
            // their titles from here, so a menu-bar item and its context-menu
            // item cannot drift apart.
            DefinePanelCommand(DockerShowLogs, WorkspacesText.MenuShowLogs, "Docker"),
            DefinePanelCommand(DockerBrowseFiles, WorkspacesText.MenuBrowseFiles, "Docker"),
            DefinePanelCommand(DockerOpenShell, WorkspacesText.MenuOpenShellInNewTab, "Docker"),
            DefinePanelCommand(DockerShowJson, WorkspacesText.MenuShowJson, "Docker"),
            DefinePanelCommand(DockerStart, CommonText.Start, "Docker"),
            DefinePanelCommand(DockerStop, CommonText.Stop, "Docker"),
            DefinePanelCommand(DockerRestart, CommonText.Restart, "Docker"),
            DefinePanelCommand(DockerPause, WorkspacesText.MenuPause, "Docker"),
            DefinePanelCommand(DockerResume, WorkspacesText.MenuResume, "Docker"),
            DefinePanelCommand(DockerCopyName, CommonText.CopyName, "Docker"),
            DefinePanelCommand(DockerCopyId, WorkspacesText.MenuCopyId, "Docker"),

            // A stack heading's menu, for the stack of the selected container
            // in the menu bar.
            DefinePanelCommand(DockerStackStart, WorkspacesText.MenuStartAll, "Docker"),
            DefinePanelCommand(DockerStackStop, WorkspacesText.MenuStopAll, "Docker"),
            DefinePanelCommand(DockerStackRestart, WorkspacesText.MenuRestartRunning, "Docker"),
            DefinePanelCommand(DockerStackPause, WorkspacesText.MenuPauseRunning, "Docker"),
            DefinePanelCommand(DockerStackResume, WorkspacesText.MenuResumePaused, "Docker"),
            DefinePanelCommand(
                DockerStackToggle,
                WorkspacesText.MenuCollapseStack,
                "Docker",
                (CommandStates.IsDockerStackCollapsed, WorkspacesText.MenuExpandStack)),

            DefinePanelCommand(KubernetesShowLogs, WorkspacesText.MenuShowLogs, "Kubernetes"),
            DefinePanelCommand(KubernetesOpenTerminal, WorkspacesText.MenuOpenPodTerminal, "Kubernetes"),
            DefinePanelCommand(KubernetesPortForward, WorkspacesText.MenuPortForwardEllipsis, "Kubernetes"),
            DefinePanelCommand(KubernetesEditManifest, WorkspacesText.MenuEditManifestEllipsis, "Kubernetes"),
            DefinePanelCommand(
                KubernetesCopyName,
                CommonText.CopyName,
                "Kubernetes",
                (CommandStates.HasMultipleSelection, WorkspacesText.MenuCopyNames)),
            DefinePanelCommand(KubernetesDelete, WorkspacesText.MenuDeleteEllipsis, "Kubernetes"),

            DefinePanelCommand(FilesOpen, CommonText.Open, "Files"),
            DefinePanelCommand(FilesOpenExternally, WorkspacesText.MenuOpenWithDefaultApp, "Files"),
            DefinePanelCommand(FilesDownload, WorkspacesText.MenuDownloadEllipsis, "Files"),
            DefinePanelCommand(FilesUpload, WorkspacesText.MenuUploadEllipsis, "Files"),
            DefinePanelCommand(FilesTransfer, WorkspacesText.MenuTransferEllipsis, "Files"),
            DefinePanelCommand(FilesNewFolder, WorkspacesText.MenuNewFolderEllipsis, "Files"),
            DefinePanelCommand(FilesRename, WorkspacesText.MenuRenameEllipsis, "Files"),
            DefinePanelCommand(FilesCopyName, CommonText.CopyName, "Files"),
            DefinePanelCommand(FilesCopyPath, WorkspacesText.MenuCopyPath, "Files"),
            DefinePanelCommand(FilesPermissions, WorkspacesText.MenuPermissionsEllipsis, "Files"),
            DefinePanelCommand(FilesRefresh, CommonText.Refresh, "Files"),
            DefinePanelCommand(BrowserReload, WorkspacesText.MenuReloadPage, "Browser"),

            // A local folder moves to the Trash at once; a connection without
            // a Trash deletes for good and asks first.
            DefinePanelCommand(
                FilesDelete,
                WorkspacesText.MenuDeleteEllipsis,
                "Files",
                (CommandStates.MovesToTrash, WorkspacesText.MenuMoveToTrash)),

            // The connection button's menu, then the object list's, which
            // acts on the object the workspace shows.
            DefinePanelCommand(DatabaseReconnect, WorkspacesText.MenuReconnect, "Database"),
            DefinePanelCommand(
                DatabaseToggleConnection,
                CommonText.Connect,
                "Database",
                (CommandStates.IsDatabaseConnected, CommonText.Disconnect)),
            DefinePanelCommand(DatabaseOpenObjectInTab, WorkspacesText.MenuOpenInNewTab, "Database"),
            DefinePanelCommand(DatabaseOpenObjectInPanel, WorkspacesText.MenuOpenInNewPanel, "Database"),
            DefinePanelCommand(DatabaseOpenStructure, WorkspacesText.MenuOpenStructure, "Database"),
            DefinePanelCommand(DatabaseCopyObjectName, CommonText.CopyName, "Database"),

            // The context menu's Copy Row As, Quick Filter and Set Value
            // submenus become single items here, as the menu bar keeps to one
            // submenu level. Quick Filter's items name the cell's value; here
            // each names its comparison with the current cell's value.
            DefinePanelCommand(DatabaseOpenCellEditor, WorkspacesText.MenuOpenCellEditorEllipsis, "Database"),
            DefinePanelCommand(DatabaseCopyRow, WorkspacesText.MenuCopyRow, "Database"),
            DefinePanelCommand(DatabaseCopyCell, WorkspacesText.MenuCopyCellValue, "Database"),
            DefinePanelCommand(DatabaseCopyColumn, WorkspacesText.MenuCopyAllColumnValues, "Database"),
            DefinePanelCommand(DatabaseCopyRowAsJson, WorkspacesText.MenuCopyRowAsJson, "Database"),
            DefinePanelCommand(DatabaseCopyRowAsCsv, WorkspacesText.MenuCopyRowAsCsv, "Database"),
            DefinePanelCommand(DatabaseCopyRowAsInsert, WorkspacesText.MenuCopyRowAsSqlInsert, "Database"),
            DefinePanelCommand(DatabaseFilterEqual, WorkspacesText.MenuFilterByCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterNotEqual, WorkspacesText.MenuFilterExcludingCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterLessThan, WorkspacesText.MenuFilterLessThanCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterLessThanOrEqual, WorkspacesText.MenuFilterLessThanOrEqualToCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterGreaterThan, WorkspacesText.MenuFilterGreaterThanCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterGreaterThanOrEqual, WorkspacesText.MenuFilterGreaterThanOrEqualToCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterContains, WorkspacesText.MenuFilterContainingCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterNotContains, WorkspacesText.MenuFilterNotContainingCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterStartsWith, WorkspacesText.MenuFilterStartingWithCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterEndsWith, WorkspacesText.MenuFilterEndingWithCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterIn, WorkspacesText.MenuFilterWhereColumnInCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterNotIn, WorkspacesText.MenuFilterWhereColumnNotInCellValue, "Database"),
            DefinePanelCommand(DatabaseFilterIsNull, WorkspacesText.MenuFilterWhereColumnIsNull, "Database"),
            DefinePanelCommand(DatabaseFilterIsNotNull, WorkspacesText.MenuFilterWhereColumnIsNotNull, "Database"),
            DefinePanelCommand(DatabaseExportPage, WorkspacesText.MenuExportPageEllipsis, "Database"),
            DefinePanelCommand(DatabaseRefresh, CommonText.Refresh, "Database"),
            DefinePanelCommand(DatabasePaste, CommonText.Paste, "Database"),
            DefinePanelCommand(DatabaseSetEmpty, WorkspacesText.MenuSetValueToEmpty, "Database"),
            DefinePanelCommand(DatabaseSetNull, WorkspacesText.MenuSetValueToNull, "Database"),
            DefinePanelCommand(DatabaseSetDefault, WorkspacesText.MenuSetValueToDefault, "Database"),
            DefinePanelCommand(DatabaseSetFromFile, WorkspacesText.MenuSetValueFromFileEllipsis, "Database"),
            DefinePanelCommand(DatabaseAddRow, WorkspacesText.MenuAddRow, "Database"),
            DefinePanelCommand(DatabaseDuplicateRow, WorkspacesText.MenuDuplicateRow, "Database"),
            DefinePanelCommand(DatabaseImportCsv, WorkspacesText.MenuImportCsvEllipsis, "Database"),
            DefinePanelCommand(
                DatabaseDeleteRow,
                WorkspacesText.MenuDeleteRow,
                "Database",
                (CommandStates.HasMultipleSelection, WorkspacesText.MenuDeleteRows)),

            DefinePanelCommand(ProcessesCopyName, CommonText.CopyName, "Processes"),
            DefinePanelCommand(ProcessesCopyProcessId, WorkspacesText.MenuCopyProcessId, "Processes"),
            DefinePanelCommand(ProcessesRefresh, CommonText.Refresh, "Processes"),

            // The key-value grid's menu. It names the entry by the key's
            // type (Remove Field, Remove Member); the menu bar's one item
            // covers every type.
            DefinePanelCommand(RedisRemoveEntry, WorkspacesText.MenuRemoveEntry, "Redis"),

            // The Git panel's context menus, by the list they act on: the
            // menu bar's Git submenus act on the row selected in that list.
            // The commit menu's Reset submenu becomes three items here, as
            // the menu bar keeps to one submenu level.
            DefinePanelCommand(GitBranchCheckout, WorkspacesText.MenuCheckOutBranch, "Git"),
            DefinePanelCommand(GitBranchCheckoutWorktree, WorkspacesText.MenuCheckOutBranchAsWorktreeEllipsis, "Git"),
            DefinePanelCommand(GitBranchFastForward, WorkspacesText.MenuFastForwardToUpstream, "Git"),
            DefinePanelCommand(GitBranchPush, WorkspacesText.MenuPushBranchEllipsis, "Git"),
            DefinePanelCommand(GitBranchMerge, WorkspacesText.MenuMergeIntoCurrentBranchEllipsis, "Git"),
            DefinePanelCommand(GitBranchRebase, WorkspacesText.MenuRebaseCurrentBranchOntoBranchEllipsis, "Git"),
            DefinePanelCommand(GitBranchNewTag, WorkspacesText.MenuNewTagAtBranchEllipsis, "Git"),
            DefinePanelCommand(GitBranchRename, WorkspacesText.MenuRenameBranchEllipsis, "Git"),
            DefinePanelCommand(GitBranchCopyName, WorkspacesText.MenuCopyBranchName, "Git"),
            DefinePanelCommand(GitBranchDelete, WorkspacesText.MenuDeleteBranchEllipsis, "Git"),
            DefinePanelCommand(GitTagCopyName, WorkspacesText.MenuCopyTagName, "Git"),
            DefinePanelCommand(GitTagDelete, WorkspacesText.MenuDeleteTagEllipsis, "Git"),
            DefinePanelCommand(GitRemoteFetch, WorkspacesText.MenuFetchRemote, "Git"),
            DefinePanelCommand(GitRemoteEdit, WorkspacesText.MenuEditRemoteEllipsis, "Git"),
            DefinePanelCommand(GitRemoteRemove, WorkspacesText.MenuRemoveRemoteEllipsis, "Git"),
            DefinePanelCommand(GitCommitNewBranch, WorkspacesText.MenuNewBranchAtCommitEllipsis, "Git"),
            DefinePanelCommand(GitCommitNewTag, WorkspacesText.MenuNewTagAtCommitEllipsis, "Git"),
            DefinePanelCommand(GitCommitCheckout, WorkspacesText.MenuCheckOutCommitEllipsis, "Git"),
            DefinePanelCommand(
                GitCommitCherryPick,
                WorkspacesText.MenuCherryPickCommitEllipsis,
                "Git",
                (CommandStates.HasMultipleSelection, WorkspacesText.MenuCherryPickCommitsEllipsis)),
            DefinePanelCommand(
                GitCommitRevert,
                WorkspacesText.MenuRevertCommitEllipsis,
                "Git",
                (CommandStates.HasMultipleSelection, WorkspacesText.MenuRevertCommitsEllipsis)),
            DefinePanelCommand(GitCommitInteractiveRebase, WorkspacesText.MenuInteractiveRebaseEllipsis, "Git"),
            DefinePanelCommand(GitCommitCompareLocal, WorkspacesText.MenuCompareWithLocalChanges, "Git"),
            DefinePanelCommand(GitCommitCompare, WorkspacesText.MenuCompareRevisionsEllipsis, "Git"),
            DefinePanelCommand(GitCommitOpenOnHost, WorkspacesText.MenuOpenCommitOnHost, "Git"),
            DefinePanelCommand(GitCommitSavePatch, WorkspacesText.MenuSaveCommitAsPatchEllipsis, "Git"),
            DefinePanelCommand(GitCommitCopySha, WorkspacesText.MenuCopyCommitSha, "Git"),
            DefinePanelCommand(GitCommitResetSoft, WorkspacesText.MenuResetBranchToCommitKeepingStagedChangesEllipsis, "Git"),
            DefinePanelCommand(GitCommitResetMixed, WorkspacesText.MenuResetBranchToCommitKeepingWorkingChangesEllipsis, "Git"),
            DefinePanelCommand(GitCommitResetHard, WorkspacesText.MenuResetBranchToCommitDiscardingTrackedChangesEllipsis, "Git"),
            DefinePanelCommand(GitFileHistory, WorkspacesText.MenuFileHistoryAndBlameEllipsis, "Git"),
            DefinePanelCommand(GitFileExternalDiff, WorkspacesText.MenuCompareInExternalDiffToolEllipsis, "Git"),
            DefinePanelCommand(GitFileCopyPatch, WorkspacesText.MenuCopyPatch, "Git"),
            DefinePanelCommand(GitFileSavePatch, WorkspacesText.MenuSavePatchEllipsis, "Git"),
            DefinePanelCommand(GitFileIgnore, WorkspacesText.MenuIgnoreFileEllipsis, "Git"),
            DefinePanelCommand(GitFileIgnoreExtension, WorkspacesText.MenuIgnoreExtensionEllipsis, "Git"),
            DefinePanelCommand(GitHunkStage, WorkspacesText.MenuStageHunk, "Git"),
            DefinePanelCommand(GitHunkUnstage, WorkspacesText.MenuUnstageHunk, "Git"),
            DefinePanelCommand(GitStashApply, WorkspacesText.MenuApplyStash, "Git"),
            DefinePanelCommand(GitStashPop, WorkspacesText.MenuPopStash, "Git"),
            DefinePanelCommand(GitStashShowPatch, WorkspacesText.MenuShowStashPatchEllipsis, "Git"),
            DefinePanelCommand(GitStashDrop, WorkspacesText.MenuDropStashEllipsis, "Git"),
            DefinePanelCommand(GitWorktreeOpen, WorkspacesText.MenuOpenWorktree, "Git"),
            DefinePanelCommand(GitWorktreeLock, WorkspacesText.MenuLockWorktreeEllipsis, "Git"),
            DefinePanelCommand(GitWorktreeUnlock, WorkspacesText.MenuUnlockWorktreeEllipsis, "Git"),
            DefinePanelCommand(GitWorktreeRemove, WorkspacesText.MenuRemoveWorktreeEllipsis, "Git"),
            DefinePanelCommand(GitSubmoduleOpen, WorkspacesText.MenuOpenSubmodule, "Git"),
            DefinePanelCommand(GitSubmoduleDetails, WorkspacesText.MenuSubmoduleDetailsEllipsis, "Git"),
            DefinePanelCommand(GitSubmoduleUpdate, WorkspacesText.MenuUpdateSubmoduleEllipsis, "Git"),
            DefinePanelCommand(GitSubmoduleSync, WorkspacesText.MenuSyncSubmoduleEllipsis, "Git"),
            DefinePanelCommand(GitSubmoduleRemove, WorkspacesText.MenuRemoveSubmoduleEllipsis, "Git"),

            Define(ShowHelp, WorkspacesText.MenuAsuraHelp, "Help", CommandContext.Global),
            Define(ShowKeyboardShortcuts, WorkspacesText.MenuKeyboardShortcuts, "Help", CommandContext.Global),
            Define(ShowReleaseNotes, WorkspacesText.MenuReleaseNotes, "Help", CommandContext.Global),
            Define(ReportIssue, WorkspacesText.MenuReportAnIssueEllipsis, "Help", CommandContext.Global),
        ]);
    }

    /// <summary>
    /// A command that acts on something the window has in front, such as
    /// its workspace or the agent's conversation, and waits for the window to
    /// say it can run.
    /// </summary>
    private static CommandDefinition DefineSelectionCommand(
        CommandId id,
        string title,
        string category,
        CommandContext contexts) =>
        Define(id, title, category, contexts, state: CommandStates.CanExecute(id));

    private static CommandDefinition DefinePanelCommand(
        CommandId id,
        string title,
        string category,
        (string State, string Title)? stateTitle = null) =>
        Define(id, title, category, CommandContext.Panel, state: CommandStates.CanExecute(id), stateTitle: stateTitle);

    /// <param name="state">
    /// A <see cref="CommandStates"/> fact the host must report before the
    /// command is available, for example a focused field that can undo.
    /// </param>
    private static CommandDefinition Define(
        CommandId id,
        string title,
        string category,
        CommandContext contexts,
        CommandParameterSchema? parameters = null,
        Func<IReadOnlyDictionary<string, string>, string?>? invocationTitle = null,
        string? state = null,
        (string State, string Title)? stateTitle = null)
    {
        var defaults = BuiltInKeymaps.All
            .SelectMany(profile => profile.Bindings)
            .Where(binding => binding.CommandId == id)
            .ToArray();

        return new CommandDefinition(
            id,
            title,
            category,
            contexts,
            parameters,
            defaults,
            state is null ? null : invocation => invocation.HasState(state),
            invocationTitle,
            stateTitle);
    }

    // Positions are stored from zero, as the router reads them; people count
    // tabs and workspaces from one.
    private static string? PositionTitle(
        Func<string, string> title,
        IReadOnlyDictionary<string, string> arguments) =>
        int.TryParse(
            arguments.GetValueOrDefault("position"),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var position)
            ? title((position + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))
            : null;
}
