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

internal sealed record CredentialRow(WorkspaceCredential Entry, string Caption, string Scope, bool ShowScope, bool ShowChevron)
{
    public string Label => Entry.Registration.Label;
    public bool Starred => Entry.Registration.Favorite;
    public Symbol Icon => Entry.Registration.Destination.Profile is null ? Symbol.Globe : Symbol.Database;
    public override string ToString() => Label + " · " + Caption;
}

internal sealed record CredentialStoreRow(CredentialStore? Store, string Name, string Scope, int Count)
{
    public Symbol Icon => Store?.Provider switch
    {
        CredentialFieldProvider.KeePassXc => Symbol.Database,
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
        Body.IsEnabled = Back.IsEnabled = true;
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
            }
        }
    }

    internal void Dismiss(bool restoreFocus = true)
    {
        _timeout.Stop();
        if (Parent is Grid parent)
        {
            parent.SizeChanged -= OnHostSizeChanged;
        }

        this.FindAncestorOfType<WorkspaceView>()?.FindControl<Button>("WorkspaceCredentialsButton")?.Classes.Set("active", false);
        _stores?.Locked -= OnLocked;

        _request?.Dispose();
        _request = null;
        _stores = null;
        _busy = _manage = _favorites = false;
        IsVisible = false;
        _entries = [];
        _sources = [];
        _actions = null;
        _filter = null;
        _workspace = string.Empty;
        _rendering = true;
        ClearDetail();
        Entries.ItemsSource = StoreList.ItemsSource = Filter.ItemsSource = null;
        Search.Clear();
        _rendering = false;
        Target.Text = Hint.Text = PanelTitle.Text = string.Empty;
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
        _selected = null;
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
        OnlyStore.Text = StoreTitle.Text = StoreDescription.Text = SavedScope.Text = SavedStore.Text = Account.Text = Site.Text = string.Empty;
        DetailScroll.ScrollToHome();
        Message(string.Empty);
    }

    private void Message(string text)
    {
        Status.Text = text;
        Status.IsVisible = !string.IsNullOrEmpty(text);
    }

    private void OnHostSizeChanged(object? sender, SizeChangedEventArgs args) => ArrangePanes();

    private void ArrangePanes()
    {
        var width = (Parent as Grid)?.Bounds.Width ?? 0;
        var docked = !_manage && width >= 1040;
        _wide = _manage && width >= 960;
        Grid.SetColumn(this, docked ? 1 : 0);
        Grid.SetColumnSpan(this, docked ? 1 : 2);
        HorizontalAlignment = _manage ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        VerticalAlignment = _manage ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        Width = Math.Min(_manage ? 1100 : 378, Math.Max(0, width - Margin.Left - Margin.Right));
        Height = _manage && Parent is Grid host ? Math.Max(0, Math.Min(690, host.Bounds.Height - 72)) : double.NaN;
        var details = Review.IsVisible || Editor.IsVisible || StoreEditor.IsVisible;
        var locked = _stores?.IsLocked == true;
        var editing = Editor.IsVisible || StoreEditor.IsVisible;
        Sidebar.IsVisible = _wide;
        Sidebar.IsEnabled = !editing;
        Library.IsVisible = _wide || !details;
        Library.IsEnabled = !editing;
        DetailsPane.IsVisible = _wide || details;
        Body.ColumnDefinitions[1].Width = _wide ? new GridLength(310) : details ? new GridLength(0) : GridLength.Star;
        Body.ColumnDefinitions[2].Width = DetailsPane.IsVisible ? GridLength.Star : new GridLength(0);
        Heading.Text = _manage ? WorkspacesText.CredentialLibrary : WorkspacesText.EditorCredentialsHeading;
        Back.IsVisible = _manage || details;
        LockAll.IsVisible = !locked && _sources.Length > 0;
        Footer.IsVisible = !_manage && !locked;
        Filter.IsVisible = _manage && !_wide;
        AddStore.IsVisible = !_wide && !locked && (_manage || _sources.Length == 0);
        CompactRemoveStore.IsVisible = _manage && !_wide && _filter is { Count: 0, Store.IsImplicit: false };
        CompactRemoveStore.Content = WorkspacesText.CredentialRemoveStore;
        StoreInfo.IsVisible = !details && _wide;
    }

    private void OnClose(object? sender, RoutedEventArgs args) => Dismiss();

    private void OnBack(object? sender, RoutedEventArgs args)
    {
        if ((_editing || _confirmRemoval) && _selected is { } selected)
        {
            StartReview(selected);
            return;
        }

        if (!Editor.IsVisible && !StoreEditor.IsVisible && (!Review.IsVisible || _wide))
        {
            _manage = false;
            _filter = null;
            _favorites = false;
            Search.Clear();
        }

        ShowLibrary();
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
            if (Search.IsFocused && args.Key is Key.Down or Key.Enter && Entries.ItemCount > 0)
            {
                args.Handled = true;
                Entries.SelectedIndex = 0;
                Entries.Focus();
            }

            if (args.Key == Key.Enter && (Entries.IsKeyboardFocusWithin || Search.IsFocused)
                && Entries.SelectedItem is CredentialRow row)
            {
                args.Handled = true;
                StartReview(row.Entry);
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

    private async Task RunAsync(Func<CredentialPanelRequest, Task> action)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        _busy = true;
        Body.IsEnabled = Back.IsEnabled = false;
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
                _busy = false;
                Body.IsEnabled = Back.IsEnabled = true;
                if (string.Equals(Status.Text, CommonText.LoadingEllipsis, StringComparison.Ordinal))
                {
                    Message(string.Empty);
                }

                if (Editor.IsVisible)
                {
                    LabelInput.Focus();
                }
                else if (StoreEditor.IsVisible)
                {
                    StoreName.Focus();
                }
                else if (Review.IsVisible)
                {
                    FocusReview();
                }
                else if (SearchBar.IsVisible)
                {
                    Search.Focus();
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
