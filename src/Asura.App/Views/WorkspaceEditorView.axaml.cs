using System.ComponentModel;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views.Components;
using Asura.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Asura.App.Views;

/// <summary>
/// Edits one isolated workspace snapshot and reports host-owned save and close intents.
/// The control applies reversible in-editor operations itself; persistence, discard
/// confirmation, and where it is shown remain the host's.
/// </summary>
public sealed partial class WorkspaceEditorView : UserControl
{
    private WorkspaceEditorViewModel? _observedEditor;
    private WorkspaceEntryEditorViewModel? _draggingEntry;

    public WorkspaceEditorView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ObserveEditor();
        SettingsView.FollowListSelection(
            this.FindControl<ListBox>("OwnConnectionList")!,
            this.FindControl<Button>("DeleteOwnConnectionButton")!);
        SettingsView.FollowListSelection(
            this.FindControl<ListBox>("OwnCredentialList")!,
            this.FindControl<Button>("DeleteOwnCredentialButton")!);
    }

    public WorkspaceEditorView(WorkspaceEditorViewModel editor)
        : this()
    {
        DataContext = editor ?? throw new ArgumentNullException(nameof(editor));
    }

    /// <summary>Raised with a validated, immutable save request. The host owns persistence.</summary>
    public event EventHandler<WorkspaceEditorSaveRequestedEventArgs>? SaveRequested;

    /// <summary>Raised with the view model's close or confirm-discard disposition.</summary>
    public event EventHandler<WorkspaceEditorCancelRequestedEventArgs>? CancelRequested;

    /// <summary>Raised after the original workspace snapshot has been restored.</summary>
    public event EventHandler? ResetRequested;

    /// <summary>
    /// Asks the host to sample a colour from the screen. Screen sampling is a
    /// platform capability, so the editor requests it rather than owning it.
    /// </summary>
    public event EventHandler? PickAccentRequested;

    /// <summary>
    /// Asks the platform host to start its workspace-isolation runtime installation flow.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? InstallWorkspaceIsolationRuntimeRequested;

    public event EventHandler<WorkspaceId>? RecreateWorkspaceIsolationRequested;

    /// <summary>
    /// Asks for the Networking page, where routes and the default route are
    /// kept. Leaving the editor asks about unsaved edits first.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? NetworkingSettingsRequested;

    /// <summary>
    /// Asks the host to show AI settings, where the default a workspace
    /// follows is changed. Leaving the editor asks about unsaved edits first.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? AiSettingsRequested;

    /// <summary>Asks for a new connection that belongs to this workspace.</summary>
    public event EventHandler<WorkspaceId>? AddConnectionRequested;

    /// <summary>
    /// Edit and delete act on the row the sender carries as its data, as the
    /// same requests from Settings › Connections do.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? EditConnectionRequested;

    public event EventHandler<RoutedEventArgs>? DeleteConnectionRequested;

    /// <summary>Asks to hand one of this workspace's connections to every workspace.</summary>
    public event EventHandler<ConnectionMoveRequest>? MoveConnectionRequested;

    /// <summary>
    /// Asks for Settings › Connections, where the shared connections are
    /// kept. Leaving the editor asks about unsaved edits first.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? SharedConnectionsRequested;

    /// <summary>
    /// Asks for this workspace's credentials to be read from the vault. The
    /// Connections tab lists them, and reading the vault can ask the system
    /// for permission, so it waits until that tab is the one on show.
    /// </summary>
    public event EventHandler? CredentialsRequested;

    /// <summary>
    /// Edit and delete act on the credential the sender carries as its data,
    /// as the same requests from Security &amp; Secrets do.
    /// </summary>
    public event EventHandler<RoutedEventArgs>? EditCredentialRequested;

    public event EventHandler<RoutedEventArgs>? DeleteCredentialRequested;

    /// <summary>Asks for a new route that belongs to this workspace.</summary>
    public event EventHandler<WorkspaceId>? AddRouteRequested;

    /// <summary>Edit and delete name one of this workspace's own routes.</summary>
    public event EventHandler<NetworkConnectionId>? EditRouteRequested;

    public event EventHandler<NetworkConnectionId>? DeleteRouteRequested;

    /// <summary>Asks to hand one of this workspace's routes to every workspace.</summary>
    public event EventHandler<NetworkConnectionId>? ShareRouteRequested;

    public WorkspaceEditorViewModel? Editor => DataContext as WorkspaceEditorViewModel;

    public bool FocusInitialControl() =>
        this.FindControl<TextBox>("WorkspaceNameInput")!.Focus();

    private ListBox EntryListControl => this.FindControl<ListBox>("EntryList")!;

    private StackPanel SelectedEntryEditorControl =>
        this.FindControl<StackPanel>("SelectedEntryEditor")!;

    private void OnInstallWorkspaceIsolationRuntimeClick(object? sender, RoutedEventArgs e) =>
        InstallWorkspaceIsolationRuntimeRequested?.Invoke(sender, e);

    private void OnManageRoutesClick(object? sender, RoutedEventArgs e) =>
        NetworkingSettingsRequested?.Invoke(sender, e);

    private void OnAiSettingsClick(object? sender, RoutedEventArgs e) =>
        AiSettingsRequested?.Invoke(sender, e);

    private void OnAddOwnConnectionClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (Editor is { CanHaveOwnConnections: true } editor)
        {
            AddConnectionRequested?.Invoke(sender, editor.Id);
        }
    }

    private void OnEditOwnConnectionClick(object? sender, RoutedEventArgs e) =>
        EditConnectionRequested?.Invoke(sender, e);

    private void OnDeleteOwnConnectionClick(object? sender, RoutedEventArgs e) =>
        DeleteConnectionRequested?.Invoke(sender, e);

    private void OnShareOwnConnectionClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is Control { DataContext: LauncherConnectionViewModel connection })
        {
            MoveConnectionRequested?.Invoke(sender, new(connection, Owner: null));
        }
    }

    private void OnManageSharedConnectionsClick(object? sender, RoutedEventArgs e) =>
        SharedConnectionsRequested?.Invoke(sender, e);

    private void OnEditOwnCredentialClick(object? sender, RoutedEventArgs e) =>
        EditCredentialRequested?.Invoke(sender, e);

    private void OnDeleteOwnCredentialClick(object? sender, RoutedEventArgs e) =>
        DeleteCredentialRequested?.Invoke(sender, e);

    private void OnAddOwnRouteClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (Editor is { CanHaveOwnRoutes: true } editor)
        {
            AddRouteRequested?.Invoke(sender, editor.Id);
        }
    }

    private void OnEditOwnRouteClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (OwnRoute(sender) is { } route)
        {
            EditRouteRequested?.Invoke(sender, route.Id);
        }
    }

    private void OnDeleteOwnRouteClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (OwnRoute(sender) is { } route)
        {
            DeleteRouteRequested?.Invoke(sender, route.Id);
        }
    }

    private void OnShareOwnRouteClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (OwnRoute(sender) is { } route)
        {
            ShareRouteRequested?.Invoke(sender, route.Id);
        }
    }

    /// <summary>A shared route is changed on its own page, so its row has no menu.</summary>
    private void OnRouteMenuOpening(object? sender, CancelEventArgs e)
    {
        if (sender is ContextMenu menu
            && (menu.DataContext ?? menu.PlacementTarget?.DataContext)
                is not NetworkPolicyConnectionOptionViewModel { IsOwn: true })
        {
            e.Cancel = true;
        }
    }

    private static NetworkPolicyConnectionOptionViewModel? OwnRoute(object? sender) =>
        sender is Control { DataContext: NetworkPolicyConnectionOptionViewModel { IsOwn: true } route }
            ? route
            : null;

    /// <summary>A double-click on a row edits it, as Edit… on the row does.</summary>
    private void OnOwnConnectionListDoubleTapped(object? sender, TappedEventArgs e)
    {
        _ = sender;
        if (e.Source is Visual source
            && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: LauncherConnectionViewModel } row)
        {
            EditConnectionRequested?.Invoke(row, new RoutedEventArgs());
        }
    }

    private void OnRecreateWorkspaceIsolationClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (Editor is { } editor)
        {
            RecreateWorkspaceIsolationRequested?.Invoke(this, editor.Id);
        }
    }

    private void ObserveEditor()
    {
        _observedEditor?.PropertyChanged -= OnEditorPropertyChanged;

        _observedEditor = Editor;
        _observedEditor?.PropertyChanged += OnEditorPropertyChanged;

        ConfigurePickers();
        RequestCredentialsWhenShown();
        // After the binding pass, not during DataContextChanged: the entry
        // list's ItemsSource has not delivered the new editor's entries yet, so
        // selecting the first entry now is coerced back to nothing — which is
        // why reopening the editor used to land on the empty state.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            EnsureEntrySelection();
        });
    }

    private void ConfigurePickers()
    {
        var editor = Editor;
        var entryConnectionPicker = this.FindControl<ComboBox>("EntryConnectionPicker")!;
        var entryScreenPicker = this.FindControl<ComboBox>("EntryScreenPicker")!;
        entryConnectionPicker.ItemsSource = editor?.ConnectionOptions;
        entryScreenPicker.ItemsSource = editor?.ScreenOptions;
    }

    /// <summary>
    /// Asks what the tab opens, then adds it. The dialog owns the choice and
    /// this owns applying it, so a cancelled dialog leaves the workspace
    /// untouched rather than half-added.
    /// </summary>
    private async void OnAddTabClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (Editor is not { } editor
            || TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var dialog = new AddWorkspaceTabDialog(
            editor.ConnectionOptions,
            editor.ScreenOptions,
            editor.LayoutOptions);
        if (await dialog.ShowDialog<WorkspaceTabSource?>(owner) is not { } source)
        {
            return;
        }

        CompleteAdd(source switch
        {
            WorkspaceTabSource.Connection connection => editor.AddConnection(connection.Id),
            WorkspaceTabSource.LinkedScreen screen => editor.AddSavedScreen(screen.Id),
            WorkspaceTabSource.CopiedScreen screen => editor.AddWorkspaceTabFromScreen(screen.Id),
            WorkspaceTabSource.NewScreen screen =>
                editor.AddWorkspaceTab(screen.LayoutId, screen.Name),
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        });
    }

    /// <summary>
    /// Which picker asked the host to sample the screen. Screen sampling is a
    /// round trip through the window, and by the time the colour comes back the
    /// only thing that can say where it belongs is what asked for it.
    /// </summary>
    private SwatchPicker? _samplingPicker;

    private void OnIconChosen(object? sender, string icon)
    {
        _ = sender;
        if (Editor is { } editor)
        {
            editor.Icon = icon;
        }
    }

    private void OnSampleColorRequested(object? sender, EventArgs e)
    {
        _samplingPicker = sender as SwatchPicker;
        PickAccentRequested?.Invoke(this, e);
    }

    /// <summary>
    /// Applies a colour the host sampled from the screen to whichever picker
    /// asked for it.
    /// </summary>
    public void ApplySampledColor(Color color) => _samplingPicker?.ApplySampled(color);

    private void OnAddIsolationMountClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Editor?.AddIsolationMount();
    }

    private void OnRemoveIsolationMountClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (Editor is { } editor
            && sender is Control { DataContext: WorkspaceIsolationMountEditorViewModel mount })
        {
            editor.RemoveIsolationMount(mount);
        }
    }

    /// <summary>
    /// The host path is a folder on this machine, so the platform's folder
    /// picker names it — typing an absolute path is the fallback, not the way.
    /// </summary>
    private async void OnBrowseIsolationMountHostPathClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not Control { DataContext: WorkspaceIsolationMountEditorViewModel mount }
            || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanPickFolder: true } storage)
        {
            return;
        }

        var picked = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose a Host Folder",
            AllowMultiple = false,
        });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
        {
            mount.HostPath = path;
        }
    }

    /// <summary>
    /// Keeps the selection pointing at a row that still exists, and at nothing
    /// otherwise. Opening the editor selects nothing on purpose: a tab's panels
    /// are a second screenful, and unfolding them before being asked buries the
    /// list they belong to.
    /// </summary>
    private void EnsureEntrySelection()
    {
        var editor = Editor;
        if (EntryListControl.SelectedItem is not WorkspaceEntryEditorViewModel selected
            || editor is null
            || !editor.Entries.Contains(selected))
        {
            EntryListControl.SelectedItem = null;
        }

        ShowSelectedEntry(EntryListControl.SelectedItem as WorkspaceEntryEditorViewModel);
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _ = sender;
        if (string.Equals(e.PropertyName, nameof(WorkspaceEditorViewModel.Entries), StringComparison.Ordinal))
        {
            EnsureEntrySelection();
        }
        else if (string.Equals(e.PropertyName, nameof(WorkspaceEditorViewModel.SelectedSection), StringComparison.Ordinal))
        {
            // Each tab opens at its top, wherever the one before it was left.
            this.FindControl<ScrollViewer>("DetailScroll")!.Offset = default;
            RequestCredentialsWhenShown();
        }
    }

    private void RequestCredentialsWhenShown()
    {
        if (Editor is { IsConnectionsSection: true, CanHaveOwnConnections: true })
        {
            CredentialsRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnShowProblemClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        Editor?.ShowProblem();
    }

    private void OnEntrySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _ = e;
        ShowSelectedEntry((sender as ListBox)?.SelectedItem as WorkspaceEntryEditorViewModel);
    }

    private void ShowSelectedEntry(WorkspaceEntryEditorViewModel? entry)
    {
        SelectedEntryEditorControl.DataContext = entry;
        SelectedEntryEditorControl.IsVisible = entry is not null;
        // The prompt and the editor are the same slot: one of them is always
        // the answer to "what does clicking a row do".
        this.FindControl<TextBlock>("SelectTabPrompt")!.IsVisible =
            entry is null && Editor?.HasNoEntries == false;
    }

    /// <summary>
    /// Reordering is a drag on the handle, not a pair of arrows: the order is
    /// launch order, and dragging is how a list of things that happen in sequence
    /// is rearranged everywhere else. The move is applied continuously so the row
    /// under the cursor is the row that will be there when the drag ends.
    /// </summary>
    private void OnEntryDragHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: WorkspaceEntryEditorViewModel entry })
        {
            return;
        }

        _draggingEntry = entry;
        e.Pointer.Capture(sender as IInputElement);
        EntryListControl.SelectedItem = entry;
        e.Handled = true;
    }

    private void OnEntryDragHandleMoved(object? sender, PointerEventArgs e)
    {
        _ = sender;
        if (_draggingEntry is not { } entry || Editor is not { } editor)
        {
            return;
        }

        var target = EntryIndexAt(e.GetPosition(EntryListControl));
        if (target < 0 || target == editor.Entries.IndexOf(entry))
        {
            return;
        }

        _ = editor.MoveEntry(entry.Id, target);
        EntryListControl.SelectedItem = entry;
    }

    private void OnEntryDragHandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        _ = sender;
        _draggingEntry = null;
        e.Pointer.Capture(null);
    }

    /// <summary>
    /// Which row a point in the list belongs to. Containers are asked for their
    /// own bounds rather than the point being hit-tested, because the pointer is
    /// captured by the handle while dragging and hit-testing would only ever
    /// return the handle.
    /// </summary>
    private int EntryIndexAt(Point position)
    {
        for (var index = 0; index < EntryListControl.ItemCount; index++)
        {
            if (EntryListControl.ContainerFromIndex(index) is not Control container
                || container.TranslatePoint(default, EntryListControl) is not { } origin)
            {
                continue;
            }

            if (position.Y >= origin.Y && position.Y <= origin.Y + container.Bounds.Height)
            {
                return index;
            }
        }

        return -1;
    }





    private void CompleteAdd(WorkspaceEditorOperationResult result)
    {
        if (!result.IsSuccess || result.EntryId is not { } entryId || Editor is not { } editor)
        {
            ShowInteractionError(result.Error ?? "The item couldn’t be added to the workspace.");
            return;
        }
        EntryListControl.SelectedItem = editor.Entries.Single(entry => entry.Id == entryId);
        EntryListControl.ScrollIntoView(EntryListControl.SelectedItem!);
    }

    private void OnRemoveEntryClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not Control { DataContext: WorkspaceEntryEditorViewModel entry }
            || Editor is not { } editor)
        {
            return;
        }

        var index = editor.Entries.IndexOf(entry);
        var result = editor.RemoveEntry(entry.Id);
        if (!result.IsSuccess)
        {
            ShowInteractionError(result.Error ?? "The item couldn’t be removed from the workspace.");
            return;
        }
        EntryListControl.SelectedIndex = Math.Min(index, editor.Entries.Count - 1);
        EnsureEntrySelection();
    }

    private void OnAddTerminalPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Terminal);

    private void OnAddFilePanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.FileViewer);

    private void OnAddBrowserPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Browser);

    private void OnAddStatisticsPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Statistics);

    private void OnAddProcessMonitorPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.ProcessMonitor);

    private void OnAddDatabasePanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.DatabaseViewer);

    private void OnAddDockerPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Docker);

    private void OnAddKubernetesPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Kubernetes);

    private void OnAddGitPanelClick(object? sender, RoutedEventArgs e) =>
        AddPanel(sender, e, ScreenPanelKind.Git);

    private void AddPanel(object? sender, RoutedEventArgs e, ScreenPanelKind kind)
    {
        _ = e;
        if (sender is not Control { DataContext: WorkspaceTabEditorViewModel tab })
        {
            return;
        }

        if (!tab.AddPanel(kind))
        {
            ShowInteractionError("The selected layout has no unused slot for another panel.");
            return;
        }
    }

    private void OnMovePanelEarlierClick(object? sender, RoutedEventArgs e) =>
        MovePanel(sender, e, -1);

    private void OnMovePanelLaterClick(object? sender, RoutedEventArgs e) =>
        MovePanel(sender, e, 1);

    private void MovePanel(object? sender, RoutedEventArgs e, int offset)
    {
        _ = e;
        if (sender is not Control { DataContext: WorkspaceTabPanelEditorViewModel panel }
            || EntryListControl.SelectedItem is not WorkspaceEntryEditorViewModel { Tab: { } tab })
        {
            return;
        }

        var destination = tab.Panels.IndexOf(panel) + offset;
        if (!tab.MovePanel(panel.Id, destination))
        {
            ShowInteractionError(offset < 0
                ? "The panel is already first."
                : "The panel is already last.");
            return;
        }
    }

    private void OnRemovePanelClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not Control { DataContext: WorkspaceTabPanelEditorViewModel panel }
            || EntryListControl.SelectedItem is not WorkspaceEntryEditorViewModel { Tab: { } tab })
        {
            return;
        }

        if (!tab.RemovePanel(panel.Id))
        {
            ShowInteractionError("The panel is no longer part of this tab.");
            return;
        }
    }

    private void OnResetClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (Editor is not { } editor)
        {
            return;
        }

        editor.Reset();
        EnsureEntrySelection();
        ResetRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (Editor is { } editor)
        {
            CancelRequested?.Invoke(
                this,
                new WorkspaceEditorCancelRequestedEventArgs(editor.RequestCancel()));
        }
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (Editor is not { } editor)
        {
            return;
        }

        try
        {
            var request = editor.CreateSaveRequest();
            SaveRequested?.Invoke(this, new WorkspaceEditorSaveRequestedEventArgs(request));
        }
        catch (InvalidOperationException exception)
        {
            ShowInteractionError(ShellFailureText.WorkspaceSave(exception));
        }
    }

    private void ShowInteractionError(string message) => Editor?.ErrorNotices.Report(message);
}
