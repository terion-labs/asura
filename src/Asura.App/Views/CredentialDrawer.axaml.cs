using System.Text;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Common;

namespace Asura.App.Views;

internal abstract record CredentialListItem(string Label, string Caption, string Scope, bool ShowScope, bool ShowChevron,
    bool Linked, bool Starred, CredentialFieldProvider? Provider, bool Web)
{
    public bool Orange => !ShowChevron && Web;
    public bool Green => ShowChevron && Provider == CredentialFieldProvider.KeePassXc;
    public bool Blue => !Green && !Orange;
    public Symbol Icon => ShowChevron ? CredentialStoreRow.ProviderIcon(Provider) : Web ? Symbol.Globe : Symbol.Database;
    public sealed override string ToString() => Label + " · " + Caption;
}

internal sealed record CredentialRow(WorkspaceCredential Entry, string Caption, string Scope, bool ShowScope, bool ShowChevron, bool InUse)
    : CredentialListItem(Entry.Registration.Label, Caption, Scope, ShowScope, ShowChevron, !ShowChevron && InUse,
        Entry.Registration.Favorite, Entry.Registration.Provider, Entry.Registration.Destination.Profile is null);

internal sealed record VaultLoginRow(CredentialCandidate Login, string Caption, bool ShowChevron)
    : CredentialListItem(Login.Label, Caption, string.Empty, false, ShowChevron, false, false, CredentialFieldProvider.Bitwarden, true);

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
    public bool ShowLock => Locked || Bitwarden && VaultCount is null && !HasAccess;
    public bool Cloud => !Local && !File;
    public string Description => Locked ? Scope + " · " + WorkspacesText.CredentialLocked
        : File ? FilesText.PrivilegeReadOnly + " · " + Scope : Scope;
    public CredentialFolder[] Folders { get; init; } = [];
    public bool Expanded => Folders.Length > 0;
    public static Symbol ProviderIcon(CredentialFieldProvider? provider) => provider switch
    {
        CredentialFieldProvider.KeePassXc or CredentialFieldProvider.KeePassBrowser => Symbol.Database,
        null => Symbol.Key,
        _ => Symbol.Shield,
    };

    public override string ToString() => Scope.Length == 0 ? Name : Name + " · " + Scope;
}

public sealed partial class CredentialDrawer : UserControl
{
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromMinutes(3) };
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
    private bool _passkey;
    private bool _confirmRemoval;
    private bool _busy;
    private bool _rendering;
    private bool _editing;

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
        AddHandler(PointerPressedEvent, (_, _) => RestartTimer(), RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => Dismiss(restoreFocus: false);
        _timeout.Tick += (_, _) => Dismiss();
        DataContextChanged += (_, _) => Dismiss(restoreFocus: false);
    }

    private void RestartTimer()
    {
        _timeout.Stop();
        if (IsVisible)
        {
            _timeout.Start();
        }
    }

    internal void Show(Control invoker, RuntimePanelViewModel? source = null)
    {
        if (DataContext is not MainWindowViewModel host || source is not null && !ReferenceEquals(host.ActivePanel, source))
        {
            return;
        }

        Dismiss(restoreFocus: false);
        _invoker = invoker;
        _stores = host.Credentials;
        _workspace = host.RuntimeWorkspace?.Name ?? CommonText.Workspace;
        IsVisible = true;
        RestartTimer();
        if (Parent is Grid parent)
        {
            parent.SizeChanged += OnHostSizeChanged;
        }

        this.FindAncestorOfType<WorkspaceView>()?.FindControl<Button>("WorkspaceCredentialsButton")?.Classes.Set("active", true);
        SetBusy(false);
        Body.IsVisible = host.CanShowCredentials;
        if (!host.CanShowCredentials)
        {
            Heading.Text = WorkspacesText.EditorCredentialsHeading;
            Back.IsVisible = LockAll.IsVisible = false;
            ArrangePanes();
            Message(CommonText.Unavailable);
            return;
        }

        _stores?.Locked += OnLocked;

        var request = new CredentialPanelRequest(host);
        _request = request;
        request.Invalidated += (_, _) => Dismiss(restoreFocus: false);
        ScopeWorkspace.Content = StoreScopeWorkspace.Content = _workspace;
        ScopeWorkspace.IsEnabled = StoreScopeWorkspace.IsEnabled = request.Owner.HasValue;
        var database = request.Destination?.Profile is not null;
        TargetTile.Symbol = database ? Symbol.Database : Symbol.Globe;
        PanelTitle.Text = string.Join(" · ", database ? ShellText.MainDatabaseTitle : ShellText.MainBrowserTitle, _workspace);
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
        _busy = _manage = _favorites = _inUse = _returnToViewer = false;
        SetVeil(false);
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
        ScopeWorkspace.Content = StoreScopeWorkspace.Content = CommonText.Workspace;
        Message(string.Empty);
        if (restoreFocus)
        {
            _invoker?.Focus();
        }

        _invoker = null;
    }

    private void ClearDetail()
    {
        CollapsePickerForms();
        ClearDirectory();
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
        LinkChoices.Children.Clear();
        LinkTitle.Text = Endpoint.Text = ConnectionHint.Text = string.Empty;
        Breadcrumb.Text = SummaryLabel.Text = ReviewPanel.Text = SiteTitle.Text = string.Empty;
        _editing = _passkey = _confirmRemoval = false;
        Editor.IsVisible = StoreEditor.IsVisible = StoreInfo.IsVisible = Review.IsVisible = false;
        OtherActions.IsVisible = false;
        foreach (var field in new[] { LabelInput, Username, Notes, Address, SourceInput, ItemInput, StoreName,
            NewPassword, SetupKey, ManualAccount, Unlock })
        {
            field.Clear();
        }

        LoginStore.ItemsSource = Field.ItemsSource = null;
        RemoveCode.IsChecked = false;
        CodeOptions.IsExpanded = false;
        ReviewLabel.Text = ReviewDetails.Text = ReviewSource.Text = ReviewNotes.Text = ReviewSite.Text = string.Empty;
        OnlyStore.Text = StoreTitle.Text = StoreDescription.Text = SavedStore.Text = Account.Text = Site.Text = string.Empty;
        DetailScroll.ScrollToHome();
        Message(string.Empty);
    }

    private void Message(string text)
    {
        var target = StoreEditor.IsVisible ? EnrollmentStatus : DirectoryPanel.IsVisible ? DirectoryStatus
            : StoreInfo.IsVisible && _confirmRemoval ? StoreStatus
            : VaultPrompt.IsVisible && !Editor.IsVisible && !ConnectionReview.IsVisible && (_wide || !Review.IsVisible)
                ? VaultStatus : Status;
        foreach (var label in new[] { Status, EnrollmentStatus, DirectoryStatus, VaultStatus, StoreStatus })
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
        var docked = !_manage && width >= 1040;
        _wide = _manage && width >= 960;
        SetVeil(_manage);
        PickerHeader.IsVisible = !_wide;
        Body.Classes.Set("wide", _wide);
        ViewerBar.IsVisible = SourceFooter.IsVisible = ListCaption.IsVisible = _wide;
        SearchShortcut.IsVisible = _wide;
        Grid.SetColumn(this, docked ? 1 : 0);
        Grid.SetColumnSpan(this, docked ? 1 : 2);
        HorizontalAlignment = _manage ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        VerticalAlignment = _manage ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        Width = Math.Min(_manage ? 1240 : 373, Math.Max(0, width - (_wide ? 64 : Margin.Left + Margin.Right)));
        Height = _manage && Parent is Grid host ? Math.Max(0, Math.Min(Math.Min(830, host.Bounds.Height * 0.86), host.Bounds.Height - 32)) : double.NaN;
        var details = Review.IsVisible || Editor.IsVisible || StoreEditor.IsVisible || ConnectionReview.IsVisible || DirectoryPanel.IsVisible;
        var locked = _stores?.IsLocked == true;
        var editing = Editor.IsVisible || StoreEditor.IsVisible || ConnectionReview.IsVisible || DirectoryPanel.IsVisible;
        Sidebar.IsVisible = _wide;
        Sidebar.IsEnabled = !_busy && !editing;
        Library.IsVisible = _wide || !details;
        PickerAdd.IsVisible = !_manage && !details && PickerAdd.IsVisible;
        Library.IsEnabled = !_busy && !editing;
        DetailsPane.IsVisible = _wide || details;
        Body.ColumnDefinitions[1].Width = _wide ? new GridLength(0.84, GridUnitType.Star) : details ? new GridLength(0) : GridLength.Star;
        Body.ColumnDefinitions[2].Width = DetailsPane.IsVisible ? new GridLength(1.25, GridUnitType.Star) : new GridLength(0);
        Heading.Text = _manage ? WorkspacesText.CredentialLibrary : WorkspacesText.EditorCredentialsHeading;
        Back.IsVisible = _challenge is null && (_manage || details);
        FooterLock.IsVisible = LockAll.IsVisible = !locked && _sources.Length > 0;
        CompactUnlock.IsVisible = _manage && !_wide && _filter?.Locked == true;
        Footer.IsVisible = !_manage && !locked;
        Filter.IsVisible = _manage && !_wide;
        AddStore.IsVisible = !_wide && !locked && (_manage || _sources.Length == 0);
        CompactRemoveStore.IsVisible = _manage && !_wide && _filter is { Count: 0, Store.IsImplicit: false, Locked: false };
        CompactRemoveStore.Content = WorkspacesText.CredentialRemoveStore;
        StoreInfo.IsVisible = !details && _wide;
    }

    private void OnClose(object? sender, RoutedEventArgs args) => Dismiss();

    private void OnBack(object? sender, RoutedEventArgs args)
    {
        if (_challenge is { } challenge)
        {
            _cancelCode = challenge.TrySetResult(null);
            DetailContent.IsEnabled = false;
            return;
        }

        if (_returnToViewer && Review.IsVisible)
        {
            _returnToViewer = false;
            _manage = true;
            SelectEntry(_selected?.Id);
            return;
        }

        if (DirectoryPanel.IsVisible || StoreEditor.IsVisible)
        {
            ShowLibrary();
            return;
        }

        if (ConnectionReview.IsVisible)
        {
            SelectEntry(_selected?.Id);
            return;
        }

        if ((_editing || _confirmRemoval) && _selected is { } selected)
        {
            StartReview(selected);
            return;
        }

        if (!Editor.IsVisible && !StoreEditor.IsVisible && (!Review.IsVisible || _wide))
        {
            _manage = false;
            _filter = null;
            _folder = null;
            _favorites = _inUse = false;
            Search.Clear();
        }

        ShowLibrary();
        if (!_manage && NeedsLookup)
        {
            _ = RunAsync(LoadOpenStoresAsync);
        }
    }

    private void OnDrawerKey(object? sender, KeyEventArgs args)
    {
        RestartTimer();
        if (args.Key == Key.Escape)
        {
            args.Handled = true;
            Dismiss();
        }
        else if (!_busy && Library.IsEffectivelyVisible && Library.IsEffectivelyEnabled)
        {
            if (args.Key == Key.F && args.KeyModifiers == (OperatingSystem.IsMacOS()
                ? Avalonia.Input.KeyModifiers.Meta : Avalonia.Input.KeyModifiers.Control) && SearchBar.IsVisible)
            {
                args.Handled = true;
                Search.Focus();
                Search.SelectAll();
                return;
            }

            if (Search.IsFocused && args.Key is Key.Down or Key.Enter && Entries.ItemCount > 0)
            {
                args.Handled = true;
                Entries.SelectedIndex = 0;
                Entries.Focus();
            }

            if (args.Key == Key.Enter && (Entries.IsKeyboardFocusWithin || Search.IsFocused)
                && Entries.SelectedItem is CredentialListItem row)
            {
                args.Handled = true;
                InspectRow(row);
            }
        }
    }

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
            Dismiss();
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
            Message(CommonText.Unavailable);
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
        DetailContent.IsEnabled = Back.IsEnabled = Favorite.IsEnabled = LockSource.IsEnabled = !busy;
        Sidebar.IsEnabled = Library.IsEnabled = !busy && !Editor.IsVisible && !StoreEditor.IsVisible
            && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible;
    }

    private async Task RunAsync(Func<CredentialPanelRequest, Task> action)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        SetBusy(true);
        Message(CommonText.LoadingEllipsis);
        try
        {
            await action(request);
        }
        catch (OperationCanceledException) when (request.Token.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            // Provider errors may contain paths, selectors or returned material.
            if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialFailed);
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

                SetBusy(false);
                if (new[] { Status, EnrollmentStatus, DirectoryStatus, VaultStatus, StoreStatus }.Any(label =>
                    string.Equals(label.Text, CommonText.LoadingEllipsis, StringComparison.Ordinal)))
                {
                    Message(string.Empty);
                }

                if (Editor.IsVisible)
                {
                    LabelInput.Focus();
                }
                else if (StoreEditor.IsVisible)
                {
                    if (VerificationRow.IsVisible)
                    {
                        Verification.Focus();
                    }
                    else if (MasterRow.IsVisible)
                    {
                        Master.Focus();
                    }
                    else
                    {
                        StoreName.Focus();
                    }
                }
                else if (DirectoryPanel.IsVisible)
                {
                    FocusDirectory();
                }
                else if (Review.IsVisible)
                {
                    if (_wide)
                    {
                        Search.Focus();
                    }
                    else
                    {
                        FocusReview();
                    }
                }
                else if (!_manage && Cards.FirstOrDefault(card => card.Expanded) is { } expanded)
                {
                    expanded.FocusInput();
                }
                else if (VaultQuick.IsEffectivelyVisible && VaultQuick.Active != QuickUnlockMethod.Off)
                {
                    VaultQuick.FocusUnlock(BrowseVault);
                }
                else if (VaultPassword.IsEffectivelyVisible)
                {
                    VaultPassword.Focus();
                }
                else if (SearchBar.IsVisible)
                {
                    Search.Focus();
                }
                else if (Entries.IsVisible)
                {
                    Entries.Focus();
                }
                else if (PickerSources.IsVisible)
                {
                    FocusPickerAction();
                }
                else if (UnlockStores.IsVisible)
                {
                    UnlockStores.Focus();
                }
                else
                {
                    Add.Focus();
                }
            }
        }
    }
}
