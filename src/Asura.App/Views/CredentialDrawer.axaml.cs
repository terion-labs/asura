using System.Text;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Common;

namespace Asura.App.Views;

internal abstract record CredentialListItem(string Label, string Caption, bool ShowChevron,
    bool Linked, bool Starred, CredentialFieldProvider? Provider, bool Web)
{
    public Symbol Icon => ShowChevron ? CredentialStoreRow.ProviderIcon(Provider) : Web ? Symbol.Globe : Symbol.Database;
    /// <summary>The password manager it comes from, for the tooltip and a screen reader. The picker shows only its icon.</summary>
    public string Source { get; init; } = string.Empty;
    public string Summary => ToString();
    public sealed override string ToString() => string.Join(" · ", new[]
    {
        Label, Caption, Caption.Contains(Source, StringComparison.CurrentCulture) ? string.Empty : Source, Starred ? WorkspacesText.CredentialFavorite : string.Empty, Linked ? WorkspacesText.CredentialInUse : string.Empty,
    }.Where(part => part.Length > 0));
}

internal sealed record CredentialRow(WorkspaceCredential Entry, string Caption, bool ShowChevron, bool InUse)
    : CredentialListItem(Entry.Registration.Label, Caption, ShowChevron, !ShowChevron && InUse,
        Entry.Registration.Favorite, Entry.Registration.Provider, Entry.Registration.Destination.Profile is null);

internal sealed record VaultLoginRow(CredentialCandidate Login, string Caption, bool ShowChevron)
    : CredentialListItem(Login.Label, Caption, ShowChevron, false, false, CredentialFieldProvider.Bitwarden, true);

internal sealed record CredentialFolder(string Name, int Count, bool Selected);

internal sealed record CredentialStoreRow(CredentialStore? Store, string Name, string Scope, int Count, bool Locked = false)
{
    public Symbol Icon => ProviderIcon(Store?.Provider);
    public bool File => Store?.Provider == CredentialFieldProvider.KeePassXc;
    public bool Local => Store?.Provider is null;
    public bool Bitwarden => Store?.Provider == CredentialFieldProvider.Bitwarden && BitwardenAccount.TryParse(Store.Source, out _, out _);
    public int? VaultCount { get; init; }
    public int VisibleCount => VaultCount ?? Count;
    public bool HasAccess { get; init; }
    // The same rule as the picker's cards: a password that opens this one is still needed.
    public bool ShowLock => Locked || (Bitwarden || File) && VaultCount is null && !HasAccess;
    public bool ShowCount => !ShowLock || Count > 0;
    public bool Cloud => !Local && !File;
    /// <summary>
    /// Locked, when nothing of it can be seen. Logins that were added from it
    /// stay listed, and then only using one asks for its password.
    /// </summary>
    public string LockState => Locked || Count == 0 ? WorkspacesText.CredentialLocked : WorkspacesText.CredentialUnlocksOnUse;
    public string State => ShowLock ? LockState : string.Empty;
    public CredentialFolder[] Folders { get; init; } = [];
    public bool Expanded => Folders.Length > 0;
    public string Summary => Name + " · " + Scope + (ShowLock ? " · " + LockState : string.Empty);
    public static Symbol ProviderIcon(CredentialFieldProvider? provider) => provider switch
    {
        CredentialFieldProvider.KeePassXc => Symbol.DocumentKey,
        CredentialFieldProvider.KeePassBrowser => Symbol.PuzzlePiece,
        CredentialFieldProvider.OnePassword => Symbol.Vault,
        null => Symbol.Key,
        _ => Symbol.Shield,
    };

    public override string ToString() => Scope.Length == 0 ? Name : Name + " · " + Scope;
}

public sealed partial class CredentialDrawer : UserControl
{
    private CredentialPanelRequest? _request;
    private WorkspaceCredentials? _stores;
    private IReadOnlyList<WorkspaceCredential> _entries = [];
    private CredentialStoreRow[] _sources = [];
    private WorkspaceCredential? _selected;
    private Control? _invoker;
    private BrowserCredentialActions? _actions;
    private CredentialStoreRow? _filter;
    private string _workspace = string.Empty;
    private readonly DispatcherTimer _countdown = new() { Interval = TimeSpan.FromSeconds(1) };
    private IReadOnlyList<CredentialConnectionLink> _links = [];
    private string? _folder;
    private bool _returnToViewer;
    private bool _inUse;
    private bool _favorites;
    private bool _manage;
    private bool _wide;
    private string _searched = string.Empty;
    private bool _passkey;
    private bool _busy;
    private bool _rendering;
    private bool _editing;
    private bool _indirect;
    private bool _about;
    private bool _unlocking;
    private int _listed;
    private string? _title;
    private NavigationMethod _navigation;

    public CredentialDrawer()
    {
        InitializeComponent();
        KeePassFileOption.Content = ProviderName(CredentialFieldProvider.KeePassXc);
        BrowserPairOption.Content = ProviderName(CredentialFieldProvider.KeePassBrowser);
        Server.ItemsSource = new[] { BitwardenAccount.UnitedStates, BitwardenAccount.Europe };
        SearchShortcut.Text = ShortcutText.Format(new KeyStroke(nameof(Key.F), OperatingSystem.IsMacOS()
            ? Asura.Core.KeyModifiers.Meta : Asura.Core.KeyModifiers.Control), HostPlatform.Current);
        VaultQuick.Submitted += (_, _) => OnBrowseVault(BrowseVault, new RoutedEventArgs());
        DirectoryQuick.Submitted += (_, _) => OnLookup(FindItems, new RoutedEventArgs());
        EnrollmentQuick.Submitted += (_, _) => OnSaveStore(SaveStore, new RoutedEventArgs());
        ReviewQuick.Submitted += (_, _) => OnUse(Use, new RoutedEventArgs());
        ListScroll.SizeChanged += (_, _) => SizeVaultList();
        _countdown.Tick += (_, _) => UpdateCountdown();
        AddHandler(KeyDownEvent, OnDrawerKey, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnSubmitKey);
        AddHandler(PointerWheelChangedEvent, (_, _) => RestartTimer(), RoutingStrategies.Tunnel, handledEventsToo: true);
        // Return can go down anywhere in the window while a password manager
        // answers, and up after its control was disabled or left the drawer.
        AttachedToVisualTree += (_, _) =>
        {
            var window = TopLevel.GetTopLevel(this);
            // After the drawer's own handler, which has to see the first press as the first.
            window?.AddHandler(KeyDownEvent, OnWindowKey, RoutingStrategies.Bubble, handledEventsToo: true);
            window?.AddHandler(KeyUpEvent, OnKeyReleased, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        };
        AddHandler(PointerPressedEvent, (_, args) =>
        {
            _navigation = NavigationMethod.Pointer;
            _enterDown = false;
            RestartTimer();
            // The second half of a double-click is never an approval of its own.
            args.Handled |= args.ClickCount > 1 && args.Source is Visual pressed && (ReferenceEquals(pressed, Use) || Use.IsVisualAncestorOf(pressed));
        }, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, args) =>
        {
            var window = args.RootVisual as Interactive;
            window?.RemoveHandler(KeyDownEvent, OnWindowKey);
            window?.RemoveHandler(KeyUpEvent, OnKeyReleased);
            Dismiss(restoreFocus: false);
        };
        _timeout.Tick += (_, _) => CheckIdle();
        _waitingDelay.Tick += (_, _) =>
        {
            _waitingDelay.Stop();
            UpdateWaiting();
        };
        DataContextChanged += (_, _) => Dismiss(restoreFocus: false);
    }

    internal void Show(Control invoker, RuntimePanelViewModel? source = null)
    {
        if (DataContext is not MainWindowViewModel host || source is not null && !ReferenceEquals(host.ActivePanel, source))
        {
            return;
        }

        // A second press on the key must not cancel a sign-in that waits for its code.
        if (_challenge is not null && _request is { IsCurrent: true })
        {
            FocusView();
            return;
        }

        Dismiss(restoreFocus: false);
        (host.ActivePanel as BrowserRuntimePanelViewModel)?.CredentialNotice = string.Empty;
        _invoker = invoker;
        _navigation = invoker.Classes.Contains(":focus-visible") ? NavigationMethod.Tab : NavigationMethod.Unspecified;
        _stores = host.Credentials;
        _workspace = host.RuntimeWorkspace?.Name ?? WorkspacesText.CredentialThisWorkspace;
        IsVisible = true;
        Body.IsVisible = host.CanShowCredentials;
        // The first opening builds the view. Nothing in it can take focus before
        // that, and Escape and Return would do nothing until a click.
        UpdateLayout();
        // A field joins its row when the row is first measured. Until then a
        // password field in a row not shown yet would count as visible.
        foreach (var field in this.GetLogicalDescendants().OfType<LabeledField>())
        {
            field.ApplyTemplate();
            field.GetVisualDescendants().OfType<ContentPresenter>().First().UpdateChild();
        }
        RestartTimer();
        if (Parent is Grid parent)
        {
            parent.SizeChanged += OnHostSizeChanged;
        }

        this.FindAncestorOfType<WorkspaceView>()?.FindControl<Button>("WorkspaceCredentialsButton")?.Classes.Set("active", true);
        SetBusy(false);
        if (!host.CanShowCredentials)
        {
            Back.IsVisible = LockAll.IsVisible = false;
            ArrangePanes();
            ShowBlocked(host);
            CloseDrawer.Focus(_navigation);
            return;
        }

        _stores?.Locked += OnLocked;

        var request = new CredentialPanelRequest(host);
        _request = request;
        request.Invalidated += (_, _) => Dismiss(restoreFocus: false);
        _indirect = request.Destination is null && !host.HasDirectCredentialRoute
            && host.ActivePanel is BrowserRuntimePanelViewModel or DatabaseRuntimePanelViewModel;
        ScopeWorkspace.Content = StoreScopeWorkspace.Content = _workspace;
        ScopeWorkspace.IsEnabled = StoreScopeWorkspace.IsEnabled = request.Owner.HasValue;
        var database = request.Destination?.Profile is not null;
        TargetTile.Symbol = database ? Symbol.Database : Symbol.Globe;
        PanelTitle.Text = string.Join(" · ", database ? WorkspacesText.CredentialDatabasePanel : WorkspacesText.CredentialBrowserPanel, _workspace);
        Target.Text = request.Destination is { } target ? Describe(target) : string.Empty;
        ShowLibrary();
        if (_stores?.IsLocked != true)
        {
            _ = RunAsync(RefreshAndInspectAsync);
        }
    }

    private async Task RefreshAndInspectAsync(CredentialPanelRequest request)
    {
        await RefreshAsync(request);
        if (request.IsCurrent)
        {
            var actions = await request.InspectAsync();
            if (request.IsCurrent)
            {
                _actions = actions;
                RenderRows();
                await LoadOpenStoresAsync(request);
            }
        }
    }

    internal void Dismiss(bool restoreFocus = true)
    {
        _timeout.Stop();
        _waitingDelay.Stop();
        StopWatching();
        Blocked.IsVisible = false;
        ShowIdleNotice(null);
        ForgetAccess();
        if (Parent is Grid parent)
        {
            parent.SizeChanged -= OnHostSizeChanged;
        }

        this.FindAncestorOfType<WorkspaceView>()?.FindControl<Button>("WorkspaceCredentialsButton")?.Classes.Set("active", false);
        _stores?.Locked -= OnLocked;

        _request?.Dispose();
        _request = null;
        _stores = null;
        _busy = _manage = _favorites = _inUse = _returnToViewer = _indirect = _unlocking = false;
        Wait(null);
        SetVeil(false);
        _filledAt = null;
        _focusNext = null;
        _folder = null;
        _links = [];
        ClearPickerSources();
        IsVisible = false;
        _entries = [];
        VaultPrompt.IsVisible = false;
        VaultPassword.Clear();
        VaultQuick.Reset();
        VaultServer.Text = VaultWorkspace.Text = string.Empty;
        _sources = [];
        _actions = null;
        _filter = null;
        _workspace = string.Empty;
        _rendering = true;
        ClearDetail();
        Entries.ItemsSource = StoreList.ItemsSource = Filter.ItemsSource = null;
        Search.Clear();
        ListTitle.Text = SourceNote.Text = string.Empty;
        _rendering = false;
        Target.Text = Hint.Text = PanelTitle.Text = string.Empty;
        // ComboBox keeps its displayed selection until the index changes.
        Scope.SelectedIndex = StoreScope.SelectedIndex = -1;
        ScopeWorkspace.Content = StoreScopeWorkspace.Content = null;
        Message(string.Empty);
        if (restoreFocus)
        {
            _invoker?.Focus(_navigation);
        }

        _invoker = null;
    }

    private void ClearDetail()
    {
        CloseConfirmation();
        FieldValidation.Clear(this);
        _found = null;
        _draft = [];
        CollapsePickerForms();
        ClearDirectory();
        ShowTool(null);
        _about = false;
        EnrollmentQuick.Reset();
        DirectoryQuick.Reset();
        ReviewQuick.Reset();
        _previewLogin = null;
        VaultWebsiteRow.IsVisible = VaultLoginActions.IsVisible = false;
        VaultWebsite.Text = string.Empty;
        _countdown.Stop();
        TimeLeft.IsVisible = false;
        Favorite.IsVisible = LockSource.IsVisible = false;
        _selected = null;
        ConnectionReview.IsVisible = false;
        Profiles.ItemsSource = null;
        _pendingLink = null;
        LinkChoices.Items.Clear();
        LinkTitle.Text = Endpoint.Text = ConnectionHint.Text = string.Empty;
        Breadcrumb.Text = SummaryLabel.Text = ReviewPanel.Text = SiteTitle.Text = string.Empty;
        _title = null;
        _editing = _passkey = false;
        TryForm.IsVisible = false;
        Editor.IsVisible = StoreEditor.IsVisible = StoreInfo.IsVisible = Review.IsVisible = false;
        FillBlock.IsVisible = ReviewCaution.IsVisible = Approval.IsVisible = false;
        foreach (var field in new[] { LabelInput, Username, Notes, Address, SourceInput, ItemInput, StoreName,
            NewPassword, SetupKey, ManualAccount, Unlock })
        {
            field.Clear();
        }

        LoginStore.ItemsSource = Field.ItemsSource = null;
        RemoveCode.IsChecked = false;
        CodeOptions.IsExpanded = false;
        ReviewLabel.Text = ReviewDetails.Text = SourceFile.Text = SourceEntry.Text = ReviewNotes.Text = ReviewSite.Text = string.Empty;
        OnlyStore.Text = StoreTitle.Text = StoreDescription.Text = SavedStore.Text = FillAccount.Text = Account.Text = Site.Text = string.Empty;
        DetailScroll.ScrollToHome();
        Message(string.Empty);
    }

    // A message shows beside the control that caused it, so one opened form or
    // review never answers for another.
    private void Message(string text, TextBlock? beside = null)
    {
        var target = beside ?? (StoreEditor.IsVisible ? EnrollmentStatus : DirectoryPanel.IsVisible ? DirectoryStatus
            : Editor.IsVisible ? EditorStatus : ConnectionReview.IsVisible ? LinkStatus
            : Review.IsVisible ? ReviewStatus : _about ? StoreStatus : VaultPrompt.IsVisible ? VaultStatus
            : StoreInfo.IsVisible ? StoreStatus : Status);
        foreach (var label in new[] { Status, EnrollmentStatus, DirectoryStatus, VaultStatus, StoreStatus, EditorStatus, LinkStatus, ReviewStatus })
        {
            label.IsVisible = ReferenceEquals(label, target) && text.Length > 0;
            label.Text = label.IsVisible ? text : string.Empty;
        }
    }

    private void OnHostSizeChanged(object? sender, SizeChangedEventArgs args) => ArrangePanes();

    private void SetVeil(bool active)
    {
        if (this.FindAncestorOfType<WorkspaceView>()?.FindControl<Border>("CredentialVeil") is { } veil)
        {
            veil.IsVisible = active;
        }
    }

    private void ArrangePanes()
    {
        var width = (Parent as Grid)?.Bounds.Width ?? 0;
        // The widths hold text, so they grow with it. The picker stops at half
        // again its width: the page being signed in to has to stay in view.
        var picker = Math.Min(Scaled(373), 560);
        _wide = _manage && width >= Scaled(960);
        SetVeil(_manage);
        PickerHeader.IsVisible = !_wide;
        Body.Classes.Set("wide", _wide);
        ViewerBar.IsVisible = ListCaption.IsVisible = _wide;
        SourceFooter.IsVisible = _wide && (VaultActions.IsVisible || !string.IsNullOrEmpty(SourceNote.Text));
        SearchShortcut.IsVisible = _wide && string.IsNullOrEmpty(Search.Text);
        // The picker drops down from the toolbar over the canvas, as the
        // unpinned agent panel does: as tall as what it shows, and the page
        // keeps its width.
        var room = (Parent as Grid)?.Bounds.Height ?? 0;
        HorizontalAlignment = _manage ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        VerticalAlignment = _manage ? VerticalAlignment.Center : VerticalAlignment.Top;
        Width = Math.Min(_manage ? Scaled(1180) : picker, Math.Max(0, width - (_wide ? 64 : Margin.Left + Margin.Right)));
        Height = _manage ? Math.Max(0, Math.Min(Math.Min(830, room * 0.86), room - 32)) : double.NaN;
        MaxHeight = _manage ? double.PositiveInfinity : Scaled(680);
        Classes.Set("dropdown", !_manage);
        MinHeight = _manage ? 0 : Math.Min(Scaled(280), Math.Max(0, room - 160));
        var locked = _stores?.IsLocked == true;
        var editing = IsEditing;
        var details = Review.IsVisible || editing || _about;
        PlaceVaultPrompt();
        // With nothing listed yet, the unlock step stands alone beside the sidebar.
        var solo = _wide && VaultPrompt.IsVisible && _listed == 0;
        DetailContent.VerticalAlignment = solo ? VerticalAlignment.Center : VerticalAlignment.Top;
        Sidebar.IsVisible = _wide;
        Sidebar.IsEnabled = !_busy && !editing;
        Sidebar.Classes.Set("inactive", editing);
        Library.Classes.Set("inactive", editing);
        Library.IsVisible = _wide ? !solo : !details;
        PickerAdd.IsVisible = !_manage && !details && PickerAdd.IsVisible;
        Library.IsEnabled = !_busy && !editing;
        DetailsPane.IsVisible = _wide || details;
        Body.ColumnDefinitions[1].Width = solo ? new GridLength(0) : _wide ? new GridLength(Math.Clamp(Width * 0.29, Scaled(300), Scaled(340))) : details ? new GridLength(0) : GridLength.Star;
        Body.ColumnDefinitions[2].Width = DetailsPane.IsVisible ? GridLength.Star : new GridLength(0);
        Heading.Text = _title ?? (_manage ? WorkspacesText.CredentialLibraryTitle : WorkspacesText.CredentialTitle);
        Breadcrumb.Classes.Set("title", editing);
        if (editing)
        {
            Breadcrumb.Text = Heading.Text;
        }
        Back.IsVisible = _challenge is null && (_manage || details);
        FooterLock.IsVisible = LockAll.IsVisible = !locked && _sources.Length > 0;
        CompactUnlock.IsVisible = _manage && !_wide && _filter?.Locked == true;
        Footer.IsVisible = !_manage && !locked;
        Filter.IsVisible = _manage && !_wide;
        ViewerMore.IsVisible = _wide && !editing && _filter?.Store is not null;
        CompactMore.IsVisible = _manage && !_wide && !editing && !locked;
        StoreInfo.IsVisible = _about || !details && _wide && !VaultPrompt.IsVisible && _filter?.Store is not null;
    }

    private bool IsEditing => Editor.IsVisible || StoreEditor.IsVisible || ConnectionReview.IsVisible || DirectoryPanel.IsVisible;

    // The unlock step belongs to the list in a narrow window and to the detail column in a wide one.
    private void PlaceVaultPrompt()
    {
        Panel home = _wide ? DetailContent : ListContent;
        if (!ReferenceEquals(VaultPrompt.Parent, home))
        {
            (VaultPrompt.Parent as Panel)?.Children.Remove(VaultPrompt);
            home.Children.Insert(0, VaultPrompt);
        }

        // In a narrow window the whole list makes way instead, and the step goes with it.
        var covered = Review.IsVisible || IsEditing || _about;
        VaultPrompt.IsVisible = _unlocking && !(_wide && covered);
        if (!VaultPrompt.IsVisible || covered)
        {
            VaultPassword.Clear();
            VaultQuick.ClearInput();
        }
    }

    private double Scaled(double length) =>
        TextScaledExtension.Scale(length, this.TryFindResource("ShellTextScaleReferenceSize", out var size) ? size : null);

    /// <summary>Names the open form or review, in whichever bar the current layout shows.</summary>
    private void SetTitle(string? text)
    {
        _title = Heading.Text = text;
        if (!Review.IsVisible)
        {
            Breadcrumb.Text = text;
        }
    }

    private void OnClose(object? sender, RoutedEventArgs args) => Dismiss();

    private void OnLock(object? sender, RoutedEventArgs args) => _stores?.Lock();

    private void OnLocked(object? sender, EventArgs args)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnLocked(sender, args));
            return;
        }

        if (ReferenceEquals(_stores, sender))
        {
            Dismiss(restoreFocus: !FocusIsElsewhere);
        }
    }

    private async void OnUnlock(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_stores is { } stores && await stores.UnlockAsync(request.Token) && request.IsCurrent)
        {
            await RefreshAndInspectAsync(request);
            if (request.IsCurrent)
            {
                ShowLibrary();
            }
        }
        else if (request.IsCurrent)
        {
            Message(WorkspacesText.CredentialStillLocked);
        }
    });

    private static SecretMaterial? TakeSecret(TextBox field)
    {
        var value = field.Text;
        field.Clear();
        return string.IsNullOrEmpty(value) ? null : SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(value));
    }

    private void SetBusy(bool busy)
    {
        // Leave the dismiss button in either header operable during a slow
        // provider request. Closing the drawer also cancels the child process.
        _busy = busy;
        DetailContent.IsEnabled = Approval.IsEnabled = Back.IsEnabled = CompactMore.IsEnabled = Favorite.IsEnabled = LockSource.IsEnabled = !busy;
        Sidebar.IsEnabled = Library.IsEnabled = !busy && !Editor.IsVisible && !StoreEditor.IsVisible
            && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible;
        if (!busy)
        {
            _waitingDelay.Stop();
            Wait(null);
        }
    }

    private async Task RunAsync(Func<CredentialPanelRequest, Task> action)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        var view = CurrentView;
        var focused = FocusIsElsewhere ? null : FocusedControl;
        SetBusy(true);
        BeginStep(request);
        _waiting = null;
        _waitingDelay.Start();
        Message(string.Empty);
        ShowTool(null);
        FieldValidation.Clear(this);
        try
        {
            await action(request);
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested || Work.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            // Provider errors may contain paths, selectors or returned material.
            if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialUnexpected);
            }
        }
        finally
        {
            if (ReferenceEquals(request, _request))
            {
                if (_challenge is not null)
                {
                    ClearChallenge();
                    MasterRow.IsVisible = SetupHint.IsVisible = true;
                }

                var canceled = Work.IsCancellationRequested;
                SetBusy(false);
                if (canceled)
                {
                    // Whatever the stopped work said about itself is not news to who stopped it.
                    Message(string.Empty);
                    foreach (var card in Cards)
                    {
                        card.Report(string.Empty);
                    }
                }

                var next = _focusNext;
                _focusNext = null;
                if (!FocusIsElsewhere && next?.Focus(_navigation) != true && !LabeledField.FocusFirstError(this)
                    && !(view == CurrentView && focused is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && focused.Focus(_navigation)))
                {
                    FocusView();
                }
            }
        }
    }
}
