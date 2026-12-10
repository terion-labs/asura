using System.Collections.Immutable;
using Asura.Core.Vocabulary;

namespace Asura.Core;

/// <summary>
/// A shortcut that something other than the keymap answers first.
/// <paramref name="CommandId"/> names the keymap command that the owner runs,
/// when there is one, so a binding of that same command is not reported.
/// </summary>
public sealed record ReservedShortcut(
    KeyStroke Stroke,
    string Owner,
    CommandId? CommandId = null);

/// <summary>
/// Shortcuts a macOS application must not give to anything else.
///
/// <see cref="System"/> holds Apple's standard and system-wide shortcuts: macOS
/// takes them before Asura sees the key (⇧⌘3 takes a screenshot), or every Mac
/// app means the same thing by them (⌘Q quits). <see cref="Menu"/> holds Asura's
/// own menu-bar key equivalents, which AppKit dispatches before a keymap can.
/// A binding on either list never fires, so the keymap validator and the Quick
/// Terminal hotkey field warn about them.
/// </summary>
public static class MacOsStandardShortcuts
{
    private const KeyModifiers Command = KeyModifiers.Meta;
    private const KeyModifiers ShiftCommand = KeyModifiers.Shift | KeyModifiers.Meta;
    private const KeyModifiers OptionCommand = KeyModifiers.Alt | KeyModifiers.Meta;
    private const KeyModifiers ControlCommand = KeyModifiers.Control | KeyModifiers.Meta;

    public static ImmutableArray<ReservedShortcut> System { get; } =
    [
        Reserved("Q", Command, SettingsText.ShortcutOwnerQuitAsura),
        Reserved("H", Command, SettingsText.ShortcutOwnerHideAsura),
        Reserved("H", OptionCommand, SettingsText.ShortcutOwnerHideOthers),
        Reserved("M", Command, WorkspacesText.MenuMinimize),
        Reserved("M", OptionCommand, SettingsText.ShortcutOwnerMinimizeAll),
        Reserved("F", ControlCommand, WorkspacesText.MenuEnterFullScreen),
        Reserved("GRAVE", Command, SettingsText.ShortcutOwnerNextWindow),
        Reserved("GRAVE", ShiftCommand, SettingsText.ShortcutOwnerPreviousWindow),
        Reserved("TAB", Command, SettingsText.ShortcutOwnerSwitchApps),
        Reserved("TAB", ShiftCommand, SettingsText.ShortcutOwnerSwitchApps),
        Reserved("SPACE", Command, "Spotlight"),
        Reserved("SPACE", OptionCommand, SettingsText.ShortcutOwnerSpotlightInFinder),
        Reserved("SPACE", KeyModifiers.Control, SettingsText.ShortcutOwnerPreviousInputSource),
        Reserved("SPACE", KeyModifiers.Control | KeyModifiers.Alt, SettingsText.ShortcutOwnerNextInputSource),
        Reserved("SPACE", ControlCommand, SettingsText.ShortcutOwnerCharacterViewer),
        Reserved("3", ShiftCommand, SettingsText.ShortcutOwnerScreenshot),
        Reserved("4", ShiftCommand, SettingsText.ShortcutOwnerScreenshotSelection),
        Reserved("5", ShiftCommand, SettingsText.ShortcutOwnerScreenshotOptions),
        Reserved("6", ShiftCommand, SettingsText.ShortcutOwnerScreenshotTouchBar),
        Reserved("3", KeyModifiers.Control | ShiftCommand, SettingsText.ShortcutOwnerScreenshotToClipboard),
        Reserved("4", KeyModifiers.Control | ShiftCommand, SettingsText.ShortcutOwnerSelectionScreenshotToClipboard),
        Reserved("Q", ControlCommand, SettingsText.ShortcutOwnerLockScreen),
        Reserved("Q", ShiftCommand, SettingsText.ShortcutOwnerLogOut),
        Reserved("Q", KeyModifiers.Alt | ShiftCommand, SettingsText.ShortcutOwnerLogOut),
        Reserved("D", OptionCommand, SettingsText.ShortcutOwnerDock),
        Reserved("D", ControlCommand, SettingsText.ShortcutOwnerLookUp),
        Reserved("ESCAPE", OptionCommand, SettingsText.ShortcutOwnerForceQuit),
        Reserved("OEMQUESTION", ShiftCommand, SettingsText.ShortcutOwnerHelp),
        Reserved("ARROWUP", KeyModifiers.Control, "Mission Control"),
        Reserved("ARROWDOWN", KeyModifiers.Control, SettingsText.ShortcutOwnerApplicationWindows),
        Reserved("ARROWLEFT", KeyModifiers.Control, SettingsText.ShortcutOwnerSpaceLeft),
        Reserved("ARROWRIGHT", KeyModifiers.Control, SettingsText.ShortcutOwnerSpaceRight),
        Reserved("F1", KeyModifiers.Control, SettingsText.ShortcutOwnerKeyboardAccess),
        Reserved("F2", KeyModifiers.Control, SettingsText.ShortcutOwnerFocusMenuBar),
        Reserved("F3", KeyModifiers.Control, SettingsText.ShortcutOwnerFocusDock),
        Reserved("F4", KeyModifiers.Control, SettingsText.ShortcutOwnerFocusWindow),
        Reserved("F5", KeyModifiers.Control, SettingsText.ShortcutOwnerFocusToolbar),
        Reserved("F7", KeyModifiers.Control, SettingsText.ShortcutOwnerTabFocusMode),
        Reserved("F8", KeyModifiers.Control, SettingsText.ShortcutOwnerFocusStatusMenus),
    ];

    /// <summary>
    /// Asura's menu-bar key equivalents. The menu runs its own command for these
    /// keys, so a keymap binding of a different command is shadowed.
    /// </summary>
    public static ImmutableArray<ReservedShortcut> Menu { get; } = CreateMenu();

    /// <summary>
    /// Every shortcut that answers before an Asura keymap on macOS: the
    /// system's own, then Asura's menu bar.
    /// </summary>
    public static ImmutableArray<ReservedShortcut> All { get; } = [.. System, .. Menu];

    public static bool TryFindSystem(KeyStroke stroke, out ReservedShortcut reserved) =>
        TryFind(System, stroke, out reserved);

    public static bool TryFindMenu(KeyStroke stroke, out ReservedShortcut reserved) =>
        TryFind(Menu, stroke, out reserved);

    private static ImmutableArray<ReservedShortcut> CreateMenu()
    {
        var builder = new List<ReservedShortcut>
        {
            Reserved(",", Command, WorkspacesText.MenuSettingsEllipsis),
            Reserved("N", Command, CommonText.NewWindow),
            Reserved("T", Command, WorkspacesText.MenuNewTerminalTab),
            Reserved("T", OptionCommand, WorkspacesText.MenuNewTabEllipsis, BuiltInCommands.NewTab),
            Reserved("T", ShiftCommand, WorkspacesText.MenuReopenClosedTab),
            Reserved("W", Command, WorkspacesText.MenuCloseTab, BuiltInCommands.CloseTab),
            Reserved("W", ShiftCommand, WorkspacesText.MenuCloseWindow),
            Reserved("W", OptionCommand, WorkspacesText.MenuClosePanel, BuiltInCommands.ClosePanel),
            Reserved("S", ControlCommand, WorkspacesText.MenuShowSidebar),
            Reserved("A", ControlCommand, WorkspacesText.MenuShowAgentPanel),
            Reserved("Z", Command, CommonText.Undo),
            Reserved("Z", ShiftCommand, WorkspacesText.MenuRedo),
            Reserved("X", Command, CommonText.Cut),
            Reserved("C", Command, CommonText.Copy, BuiltInCommands.Copy),
            Reserved("V", Command, CommonText.Paste, BuiltInCommands.Paste),
            Reserved("V", KeyModifiers.Alt | ShiftCommand, WorkspacesText.MenuPasteAndMatchStyle),
            Reserved("A", Command, CommonText.SelectAll, BuiltInCommands.SelectAll),
            Reserved("F", Command, WorkspacesText.MenuFindEllipsis, BuiltInCommands.Find),
            Reserved("G", Command, WorkspacesText.MenuFindNext),
            Reserved("G", ShiftCommand, WorkspacesText.MenuFindPrevious),
            Reserved("E", Command, WorkspacesText.MenuUseSelectionForFind),
            Reserved("J", Command, WorkspacesText.MenuJumpToSelection),
            Reserved("F", OptionCommand, WorkspacesText.MenuSearchInPanel),
            Reserved("K", Command, WorkspacesText.MenuCommandPaletteEllipsis),
            Reserved("+", Command, WorkspacesText.MenuBigger, BuiltInCommands.IncreaseFontSize),
            Reserved("=", Command, WorkspacesText.MenuBigger, BuiltInCommands.IncreaseFontSize),
            Reserved("-", Command, WorkspacesText.MenuSmaller, BuiltInCommands.DecreaseFontSize),
            Reserved("0", Command, WorkspacesText.MenuActualSize, BuiltInCommands.ResetFontSize),
            Reserved("K", ShiftCommand, WorkspacesText.MenuClearScrollback, BuiltInCommands.ClearScrollback),
            Reserved("D", ShiftCommand, WorkspacesText.MenuAddPanelEllipsis),
            Reserved("L", ShiftCommand, WorkspacesText.MenuLayoutDesignerEllipsis),
            Reserved("ARROWDOWN", Command, SettingsText.ShortcutOwnerFilesOpen, BuiltInCommands.FilesOpen),
            Reserved("N", ShiftCommand, SettingsText.ShortcutOwnerFilesNewFolder, BuiltInCommands.FilesNewFolder),
            Reserved("BACKSPACE", Command, SettingsText.ShortcutOwnerFilesMoveToTrash, BuiltInCommands.FilesDelete),
            Reserved("ENTER", Command, SettingsText.ShortcutOwnerDatabaseCellEditor, BuiltInCommands.DatabaseOpenCellEditor),
            Reserved("C", ShiftCommand, SettingsText.ShortcutOwnerDatabaseCopyCell, BuiltInCommands.DatabaseCopyCell),
            Reserved("R", OptionCommand, SettingsText.ShortcutOwnerDatabaseRefresh, BuiltInCommands.DatabaseRefresh),
            Reserved("R", Command, SettingsText.ShortcutOwnerBrowserReload, BuiltInCommands.BrowserReload),
            Reserved("N", OptionCommand, SettingsText.ShortcutOwnerDatabaseAddRow, BuiltInCommands.DatabaseAddRow),
            Reserved("OEMOPENBRACKETS", ShiftCommand, WorkspacesText.MenuShowPreviousTab, BuiltInCommands.PreviousTab),
            Reserved("OEMCLOSEBRACKETS", ShiftCommand, WorkspacesText.MenuShowNextTab, BuiltInCommands.NextTab),
            Reserved("F6", KeyModifiers.Control, WorkspacesText.MenuMoveFocusToNextArea, BuiltInCommands.FocusNextArea),
            Reserved(
                "F6",
                KeyModifiers.Control | KeyModifiers.Shift,
                WorkspacesText.MenuMoveFocusToPreviousArea,
                BuiltInCommands.FocusPreviousArea),
        };

        for (var position = 1; position <= 9; position++)
        {
            var key = position.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
            builder.Add(Reserved(key, Command, WorkspacesText.MenuGoToWorkspace(key), BuiltInCommands.SelectWorkspace));
            builder.Add(Reserved(
                key,
                ControlCommand,
                WorkspacesText.CommandMoveTabToWorkspaceAt(key),
                BuiltInCommands.MoveTabToWorkspace));
            builder.Add(Reserved(
                key,
                OptionCommand,
                WorkspacesText.CommandMovePanelToWorkspaceAt(key),
                BuiltInCommands.MovePanelToWorkspace));
        }

        return [.. builder];
    }

    private static bool TryFind(
        ImmutableArray<ReservedShortcut> shortcuts,
        KeyStroke stroke,
        out ReservedShortcut reserved)
    {
        reserved = shortcuts.FirstOrDefault(item => ShortcutText.AreEquivalent(item.Stroke, stroke))!;
        return reserved is not null;
    }

    private static ReservedShortcut Reserved(
        string key,
        KeyModifiers modifiers,
        string owner,
        CommandId? commandId = null) =>
        new(new KeyStroke(key, modifiers), owner, commandId);
}
