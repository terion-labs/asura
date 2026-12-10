using System.Windows.Input;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Input;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

/// <summary>
/// One file action, dressed for showing.
///
/// The same instances are handed to the toolbar, to the overflow menu and to
/// the right-click menu. That is the point: an action that a connection cannot
/// perform disappears from all three at once, and one that is momentarily
/// impossible greys out in all three, without any of them knowing the rules.
/// </summary>
public sealed class FileActionViewModel
{
    public FileActionViewModel(
        FilePanelActionState state,
        string label,
        string description,
        Symbol symbol,
        KeyGesture? gesture,
        bool startsGroup,
        Action<FilePanelAction> request,
        bool isDestructive = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(request);
        Command = new FileActionCommand(state, request);
        Action = state.Action;
        Group = state.Group;
        Scope = state.Scope;
        IsEnabled = state.IsEnabled;
        Label = label;
        Description = description;
        Symbol = symbol;
        Gesture = gesture;
        StartsGroup = startsGroup;
        Band = FilePanelActionPresentation.Band(state.Action);
        IsDestructive = isDestructive;
    }

    public FilePanelAction Action { get; }

    public FilePanelActionGroup Group { get; }

    /// <summary>The band of the menu it is shown in; a rule separates bands.</summary>
    public FileMenuBand Band { get; }

    /// <summary>Whether it acts on what is selected or on the folder shown.</summary>
    public FilePanelActionScope Scope { get; }

    public bool IsEnabled { get; }

    /// <summary>What the action is called, in a menu.</summary>
    public string Label { get; }

    /// <summary>
    /// What it will do, for the tooltip and for the screen reader — which is
    /// all a toolbar button has, since it shows only a symbol.
    /// </summary>
    public string Description { get; }

    public Symbol Symbol { get; }

    /// <summary>The keystroke that does the same thing, shown beside it.</summary>
    public KeyGesture? Gesture { get; }

    /// <summary>
    /// This action opens a new band of the menu, so a rule is drawn above it.
    /// Computed once when the list is built, because whether a rule belongs
    /// there depends on which actions before it survived.
    /// </summary>
    public bool StartsGroup { get; }

    /// <summary>
    /// Whether this deletes for good rather than moving to the Trash. Not a
    /// colour: a toolbar glyph and a menu row stay monochrome, as Finder's do,
    /// and the red belongs to the confirmation that asks before it happens.
    /// </summary>
    public bool IsDestructive { get; }

    /// <summary>
    /// What a button or a menu row invokes. A command rather than a click
    /// handler because a menu opens in a window of its own, where a routed
    /// event never reaches the panel that owns the menu.
    /// </summary>
    public ICommand Command { get; }

    private sealed class FileActionCommand(
        FilePanelActionState state,
        Action<FilePanelAction> request) : ICommand
    {
        // The list is rebuilt whenever anything could change the answer, so
        // this instance's answer never does.
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => state.IsEnabled;

        public void Execute(object? parameter)
        {
            if (state.IsEnabled)
            {
                request(state.Action);
            }
        }
    }
}

/// <summary>
/// The bands a file menu is drawn in, top to bottom. A menu keeps to a few
/// groups and puts what destroys data last, behind its own rule, where it is
/// hardest to choose by accident.
/// </summary>
public enum FileMenuBand
{
    /// <summary>Reaching what is selected.</summary>
    Open,

    /// <summary>Moving bytes: transfers and the transfer clipboard.</summary>
    Move,

    /// <summary>Making, naming, describing and rereading.</summary>
    Organize,

    /// <summary>Taking it away.</summary>
    Remove,
}

/// <summary>
/// What each action is called and what it looks like. Kept apart from the rules
/// that decide whether it is possible: one is a matter of language, the other of
/// what the connection can do.
///
/// Labels are title case, as menu items are, and carry an ellipsis when the
/// action asks for more before it acts.
/// </summary>
internal static class FilePanelActionPresentation
{
    public static string Label(FilePanelAction action, bool movesToTrash = false) => action switch
    {
        FilePanelAction.Open => CommonText.Open,
        FilePanelAction.OpenExternally => FilesText.ActionOpenExternally,
        FilePanelAction.Download => FilesText.ActionDownload,
        FilePanelAction.Upload => FilesText.ActionUpload,
        FilePanelAction.Transfer => FilesText.ActionTransfer,
        FilePanelAction.Copy => CommonText.Copy,
        FilePanelAction.Cut => CommonText.Cut,
        FilePanelAction.Paste => CommonText.Paste,
        FilePanelAction.NewFolder => FilesText.ActionNewFolder,
        FilePanelAction.Rename => FilesText.ActionRename,
        // Moving to the Trash acts at once; a permanent delete asks first.
        FilePanelAction.Delete => movesToTrash ? FilesText.ActionMoveToTrash : FilesText.ActionDelete,
        FilePanelAction.CopyName => CommonText.CopyName,
        FilePanelAction.CopyPath => FilesText.ActionCopyPath,
        FilePanelAction.AccessControl => FilesText.ActionPermissions,
        FilePanelAction.Refresh => CommonText.Refresh,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    public static FileMenuBand Band(FilePanelAction action) => action switch
    {
        FilePanelAction.Open or FilePanelAction.OpenExternally => FileMenuBand.Open,
        FilePanelAction.Download
            or FilePanelAction.Upload
            or FilePanelAction.Transfer
            or FilePanelAction.Copy
            or FilePanelAction.Cut
            or FilePanelAction.Paste => FileMenuBand.Move,
        FilePanelAction.Delete => FileMenuBand.Remove,
        _ => FileMenuBand.Organize,
    };

    public static Symbol Glyph(FilePanelAction action) => action switch
    {
        FilePanelAction.Open => Symbol.Open,
        FilePanelAction.OpenExternally => Symbol.OpenFolder,
        FilePanelAction.Download => Symbol.DocumentArrowDown,
        FilePanelAction.Upload => Symbol.ArrowUpload,
        FilePanelAction.Transfer => Symbol.ArrowSwap,
        FilePanelAction.Copy => Symbol.Copy,
        FilePanelAction.Cut => Symbol.Cut,
        FilePanelAction.Paste => Symbol.ClipboardPaste,
        FilePanelAction.NewFolder => Symbol.FolderAdd,
        FilePanelAction.Rename => Symbol.Edit,
        FilePanelAction.Delete => Symbol.Delete,
        FilePanelAction.CopyName => Symbol.TextT,
        FilePanelAction.CopyPath => Symbol.Link,
        FilePanelAction.AccessControl => Symbol.LockClosed,
        FilePanelAction.Refresh => Symbol.ArrowClockwise,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    /// <summary>
    /// The keystroke a menu shows beside the action, where there is one: the
    /// Finder's keys on a Mac — Command-Down opens, Shift-Command-N makes a
    /// folder, Command-Delete moves to the Trash — and their Control
    /// equivalents elsewhere. The panel answers every one of them.
    /// </summary>
    public static KeyGesture? Gesture(FilePanelAction action) => action switch
    {
        FilePanelAction.Open => new KeyGesture(Key.Down, Accelerator),
        FilePanelAction.Copy => new KeyGesture(Key.C, Accelerator),
        FilePanelAction.Cut => new KeyGesture(Key.X, Accelerator),
        FilePanelAction.Paste => new KeyGesture(Key.V, Accelerator),
        FilePanelAction.NewFolder => new KeyGesture(Key.N, Accelerator | KeyModifiers.Shift),
        FilePanelAction.Delete => OperatingSystem.IsMacOS()
            ? new KeyGesture(Key.Back, KeyModifiers.Meta)
            : new KeyGesture(Key.Delete),
        _ => null,
    };

    /// <summary>
    /// The platform's command modifier. A menu that says Ctrl on a Mac is a
    /// menu nobody trusts, and a Mac list that answers Control-C as if it were
    /// Command-C takes a key that belongs to something else.
    /// </summary>
    internal static KeyModifiers Accelerator => OperatingSystem.IsMacOS()
        ? KeyModifiers.Meta
        : KeyModifiers.Control;

    public static string Description(FilePanelAction action, bool movesToTrash = false) => action switch
    {
        FilePanelAction.Open => FilesText.ActionOpenDescription,
        FilePanelAction.OpenExternally => FilesText.ActionOpenExternallyDescription,
        FilePanelAction.Download => FilesText.ActionDownloadDescription,
        FilePanelAction.Upload => FilesText.ActionUploadDescription,
        FilePanelAction.Transfer => FilesText.ActionTransferDescription,
        FilePanelAction.NewFolder => FilesText.ActionNewFolderDescription,
        FilePanelAction.Rename => FilesText.ActionRenameDescription,
        FilePanelAction.Delete => movesToTrash
            ? FilesText.ActionMoveToTrashDescription
            : FilesText.ActionDeleteDescription,
        FilePanelAction.Copy => FilesText.ActionCopyDescription,
        FilePanelAction.Cut => FilesText.ActionCutDescription,
        FilePanelAction.Paste => FilesText.ActionPasteDescription,
        FilePanelAction.CopyName => FilesText.ActionCopyNameDescription,
        FilePanelAction.CopyPath => FilesText.ActionCopyPathDescription,
        FilePanelAction.AccessControl =>
            FilesText.ActionPermissionsDescription,
        FilePanelAction.Refresh => FilesText.ActionRefreshDescription,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };
}
