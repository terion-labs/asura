using System.Text;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Asura.App.Views;

internal sealed record CredentialRow(WorkspaceCredential Entry, string Label, string Caption)
{
    public override string ToString() => Label + " · " + Caption;
}

public sealed partial class CredentialDrawer : UserControl
{
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromMinutes(3) };
    private CredentialPanelRequest? _request;
    private WorkspaceCredentials? _stores;
    private IReadOnlyList<WorkspaceCredential> _entries = [];
    private WorkspaceCredential? _selected;
    private Control? _invoker;
    private bool _passkey;
    private bool _confirmRemoval;
    private bool _busy;

    public CredentialDrawer()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnDrawerKey, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => Dismiss(restoreFocus: false);
        _timeout.Tick += (_, _) => Dismiss();
        DataContextChanged += (_, _) => Dismiss(restoreFocus: false);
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
        IsVisible = true;
        _timeout.Start();
        Body.IsEnabled = true;
        if (!host.CanShowCredentials)
        {
            Body.IsVisible = false;
            Status.Text = CommonText.Unavailable;
            return;
        }

        Body.IsVisible = true;
        var request = new CredentialPanelRequest(host);
        _request = request;
        request.Invalidated += (_, _) => Dismiss(restoreFocus: false);
        CurrentScope.Content = host.RuntimeWorkspace?.Name ?? CommonText.Workspace;
        CurrentScope.IsEnabled = request.Owner.HasValue;
        Target.Text = request.Destination is { } target ? Describe(target) : host.RuntimeWorkspace?.Name ?? CommonText.Workspace;
        Hint.Text = request.Destination?.Profile is not null ? WorkspacesText.CredentialDatabaseHint
            : request.CanUse ? WorkspacesText.CredentialBrowserHint : WorkspacesText.CredentialHint;
        Manual.IsVisible = request.CanUse;
        Passkey.IsVisible = request.Destination is { Profile: null };
        Add.IsEnabled = _stores is not null;
        Sources.Text = string.Join(" · ", PlatformTerms.SecretStore, WorkspacesText.CredentialKeePass, WorkspacesText.CredentialOnePassword, WorkspacesText.CredentialBitwarden);
        ShowLibrary();
        _ = RunAsync(RefreshAsync);
    }

    internal void Dismiss(bool restoreFocus = true)
    {
        _timeout.Stop();
        _request?.Dispose();
        _request = null;
        _stores = null;
        _busy = false;
        IsVisible = false;
        _entries = [];
        _selected = null;
        Entries.ItemsSource = null;
        Search.Clear();
        ClearInput();
        Status.Text = Target.Text = Hint.Text = ReviewLabel.Text = ReviewDetails.Text = string.Empty;
        CurrentScope.Content = CommonText.Workspace;
        if (restoreFocus)
        {
            _invoker?.Focus();
        }

        _invoker = null;
    }

    private void ClearInput()
    {
        LabelInput.Clear();
        Address.Clear();
        SourceInput.Clear();
        ItemInput.Clear();
        NewPassword.Clear();
        Unlock.Clear();
    }

    private static string Describe(CredentialDestination target) => target.Profile is null ? target.Authority :
        string.Join(" · ", WorkspacesText.CredentialDatabase, target.Authority, target.Database, target.Username);

    private static string ProviderName(CredentialFieldProvider? provider) => provider switch
    {
        CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeePass,
        CredentialFieldProvider.OnePassword => WorkspacesText.CredentialOnePassword,
        CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialBitwarden,
        _ => PlatformTerms.SecretStore,
    };

    private CredentialFieldProvider? Manager => Provider.SelectedIndex switch
    {
        1 => CredentialFieldProvider.KeePassXc,
        2 => CredentialFieldProvider.OnePassword,
        3 => CredentialFieldProvider.Bitwarden,
        _ => null,
    };

    private void OnClose(object? sender, RoutedEventArgs args) => Dismiss();

    private void OnSettings(object? sender, RoutedEventArgs args)
    {
        Dismiss();
        (TopLevel.GetTopLevel(this) as MainWindow)?.NavigateToSettings(SettingsPage.Secrets);
    }

    private void OnDrawerKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Escape)
        {
            args.Handled = true;
            Dismiss();
        }
        else if (Library.IsVisible && !_busy && Entries.ItemCount > 0)
        {
            if (Search.IsFocused && args.Key is Key.Down or Key.Enter)
            {
                args.Handled = true;
                Entries.SelectedIndex = 0;
                Entries.Focus();
            }

            if (args.Key == Key.Enter && Entries.SelectedItem is CredentialRow row)
            {
                args.Handled = true;
                StartReview(row.Entry, passkey: false);
            }
        }
    }

    private void OnBack(object? sender, RoutedEventArgs args)
    {
        Status.Text = string.Empty;
        ShowLibrary();
    }

    private void ShowLibrary()
    {
        ClearInput();
        _selected = null;
        _passkey = false;
        _confirmRemoval = false;
        Editor.IsVisible = Review.IsVisible = false;
        Library.IsVisible = true;
        Entries.SelectedIndex = -1;
        BodyScroll.ScrollToHome();
        RenderRows();
        Search.Focus();
    }

    private async Task RefreshAsync(CredentialPanelRequest request)
    {
        var items = _stores is null ? null : await _stores.ListAsync(request.Owner, request.Token);
        if (request.IsCurrent)
        {
            _entries = items ?? [];
            Status.Text = items is null ? ConnectionsText.CredentialUnavailableStatus : string.Empty;
            RenderRows();
        }
    }

    private void OnSearch(object? sender, TextChangedEventArgs args)
    {
        if (_request is not null)
        {
            RenderRows();
        }
    }

    private void RenderRows()
    {
        var query = Search.Text?.Trim() ?? string.Empty;
        var rows = _entries.Where(item => item.Registration.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || item.Registration.Destination.Authority.Contains(query, StringComparison.OrdinalIgnoreCase)
                || ProviderName(item.Registration.Provider).Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(item => item.Registration.Destination == _request?.Destination)
            .ThenBy(item => !item.Owner.HasValue)
            .ThenBy(item => item.Registration.Label, StringComparer.CurrentCultureIgnoreCase)
            .Select(item => new CredentialRow(item, item.Registration.Label, string.Join(" · ",
                item.Owner.HasValue ? CurrentScope.Content : ConnectionsText.CredentialScopeGlobal,
                ProviderName(item.Registration.Provider), item.Registration.Destination.Authority)))
            .ToArray();
        Entries.ItemsSource = rows;
        Entries.IsVisible = rows.Length > 0;
        Empty.IsVisible = rows.Length == 0;
        Sources.IsVisible = _entries.Count == 0 && query.Length == 0;
        Empty.Text = query.Length == 0 ? SettingsText.SecurityNoStoredCredentialsHeading : FilesText.NoMatchingItems;
    }

    private void OnAdd(object? sender, RoutedEventArgs args)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        Library.IsVisible = false;
        Editor.IsVisible = true;
        Status.Text = string.Empty;
        Scope.SelectedIndex = request.Owner.HasValue ? 0 : 1;
        Address.IsVisible = request.Destination?.Profile is null;
        Address.Text = request.Destination?.Authority ?? string.Empty;
        Address.IsReadOnly = request.Destination is not null;
        Provider.SelectedIndex = 0;
        UpdateProvider();
        BodyScroll.ScrollToHome();
        LabelInput.Focus();
    }

    private void OnProvider(object? sender, SelectionChangedEventArgs args)
    {
        if (_request is not null)
        {
            UpdateProvider();
        }
    }

    private void UpdateProvider()
    {
        NewPassword.Clear();
        ItemInput.Clear();
        SourceInput.Clear();
        NewPassword.IsVisible = Manager is null;
        SourceRow.IsVisible = Manager is not null;
        ItemInput.IsVisible = Manager is CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassXc;
        Browse.IsVisible = Manager == CredentialFieldProvider.KeePassXc;
        SetPrompt(SourceInput, Browse.IsVisible ? CommonText.File : Manager == CredentialFieldProvider.Bitwarden
            ? WorkspacesText.CredentialBitwardenLink : WorkspacesText.CredentialAccount);
        SetPrompt(ItemInput, Browse.IsVisible ? WorkspacesText.CredentialPath : WorkspacesText.CredentialItem);
        Unavailable.IsVisible = Manager is { } provider && _stores?.IsAvailable(provider) != true || _stores?.CanPersist != true;
        Unavailable.Text = _stores?.CanPersist != true ? ConnectionsText.CredentialStorageUnavailable
            : string.Join(" · ", ProviderName(Manager), CommonText.Unavailable);
        Save.IsEnabled = _stores?.CanPersist == true;
    }

    private static void SetPrompt(TextBox field, string text)
    {
        AutomationProperties.SetName(field, text);
        field.PlaceholderText = text;
    }

    private async void OnBrowse(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = WorkspacesText.CredentialKeePass,
            FileTypeFilter = [new(WorkspacesText.CredentialKeePass) { Patterns = ["*.kdbx"] }],
        });
        if (request.IsCurrent && files.Count == 1)
        {
            SourceInput.Text = files[0].TryGetLocalPath();
        }
    });

    private async void OnSave(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var destination = request.Destination ?? CredentialDestination.Website(Address.Text);
        using var password = TakeSecret(NewPassword);
        if (destination is null || _stores is not { CanPersist: true } stores || Scope.SelectedIndex < 0)
        {
            Status.Text = WorkspacesText.CredentialAddress + " · " + BrowserText.AddressName;
            return;
        }

        var source = SourceInput.Text?.Trim() ?? string.Empty;
        var path = ItemInput.Text?.Trim() ?? string.Empty;
        if (Manager == CredentialFieldProvider.Bitwarden && !BitwardenItemLink.TryParse(source, out source, out path))
        {
            Status.Text = WorkspacesText.CredentialBitwardenLink + " · " + SettingsText.SecretVaultInvalidRequest;
            return;
        }

        var item = new CredentialRegistration(LabelInput.Text?.Trim() ?? string.Empty, destination, Manager, source, path);
        if (!stores.IsValid(item) || Manager is null && password is null)
        {
            Status.Text = SettingsText.SecretVaultInvalidRequest;
            return;
        }

        var saved = await stores.AddAsync(request.Owner, Scope.SelectedIndex == 1, item, password, request.Token);
        if (request.IsCurrent && saved)
        {
            Search.Clear();
            ShowLibrary();
            await RefreshAsync(request);
            if (request.IsCurrent && string.IsNullOrEmpty(Status.Text))
            {
                Status.Text = CommonText.Saved;
            }
        }
        else if (request.IsCurrent)
        {
            Status.Text = ConnectionsText.CredentialNotAddedStatus;
        }
    });

    private void OnEntryTapped(object? sender, TappedEventArgs args)
    {
        if (Library.IsVisible && Entries.SelectedItem is CredentialRow row)
        {
            StartReview(row.Entry, passkey: false);
        }
    }

    private void OnManual(object? sender, RoutedEventArgs args) => StartReview(null, passkey: false);

    private void OnPasskey(object? sender, RoutedEventArgs args) => StartReview(null, passkey: true);

    private void StartReview(WorkspaceCredential? entry, bool passkey)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        Status.Text = string.Empty;
        _selected = entry;
        _passkey = passkey;
        _confirmRemoval = false;
        Library.IsVisible = false;
        Review.IsVisible = true;
        var item = entry?.Registration;
        var match = request.CanUse && (item is null || item.Destination == request.Destination);
        var installed = item?.Provider is not { } provider || _stores?.IsAvailable(provider) == true;
        ReviewLabel.Text = item?.Label ?? (passkey ? WorkspacesText.CredentialPasskey : WorkspacesText.CredentialManual);
        ReviewDetails.Text = item is null ? passkey ? WorkspacesText.CredentialPasskeyNote : WorkspacesText.CredentialUseOnce
            : string.Join(" · ", entry!.Owner.HasValue ? CurrentScope.Content : ConnectionsText.CredentialScopeGlobal,
                ProviderName(item.Provider), Describe(item.Destination));
        if (item?.Provider is not null)
        {
            ReviewDetails.Text += Environment.NewLine + item.Source + Environment.NewLine + item.Entry;
        }

        Remove.IsVisible = item is not null;
        Remove.Content = CommonText.Delete;
        Field.IsVisible = !passkey && match && request.Destination?.Profile is null && (item is null || item.Provider.HasValue);
        Field.SelectedIndex = 0;
        Handoff.IsVisible = match && item?.Provider == CredentialFieldProvider.Bitwarden;
        Unlock.IsVisible = !passkey && match && installed
            && (item is null || Handoff.IsVisible || item.Provider == CredentialFieldProvider.KeePassXc);
        SetPrompt(Unlock, item is null || Handoff.IsVisible ? CommonText.Password : ConnectionsText.CredentialKindPassphrase);
        Use.IsVisible = passkey || match && installed;
        Use.Content = passkey ? CommonText.Open : request.Destination?.Profile is null
            ? WorkspacesText.CredentialFill : ConnectionsText.TestButton;
        if (!installed || !match && !passkey)
        {
            Status.Text = !installed ? CommonText.Unavailable : WorkspacesText.CredentialHint;
        }

        BodyScroll.ScrollToHome();
        if (Unlock.IsVisible)
        {
            Unlock.Focus();
        }
        else if (Field.IsVisible)
        {
            Field.Focus();
        }
        else if (Use.IsVisible)
        {
            Use.Focus();
        }
    }

    private void OnField(object? sender, SelectionChangedEventArgs args)
    {
        if (_request is not null && (_selected is null || _selected.Registration.Provider == CredentialFieldProvider.Bitwarden))
        {
            Unlock.Clear();
            SetPrompt(Unlock, Field.SelectedIndex == 1 ? WorkspacesText.CredentialCode : CommonText.Password);
        }
    }

    private async void OnOpenItem(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_stores is null || _selected is not { } entry || entry.Registration.Destination != request.Destination
            || await _stores.BitwardenLinkAsync(request.Owner, entry, request.Token) is not { } link
            || !request.IsCurrent || !await PlatformLauncher.OpenAsync(link, TopLevel.GetTopLevel(this)))
        {
            if (request.IsCurrent)
            {
                Status.Text = WorkspacesText.CredentialFailed;
            }
        }
    });

    private async void OnUse(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_passkey && request.Destination is { Profile: null } site)
        {
            if (await PlatformLauncher.OpenAsync(new Uri(site.Authority), TopLevel.GetTopLevel(this)) && request.IsCurrent)
            {
                Dismiss();
            }
            else if (request.IsCurrent)
            {
                Status.Text = CommonText.Unavailable;
            }

            return;
        }

        using var input = TakeSecret(Unlock);
        if (Unlock.IsVisible && input is null)
        {
            Status.Text = ConnectionsText.CredentialDraftIncomplete;
            return;
        }

        var kind = Field.SelectedIndex == 1 ? CredentialFieldKind.OneTimeCode : CredentialFieldKind.Password;
        var success = await request.DispatchAsync(_selected, kind, input);
        if (request.IsCurrent)
        {
            if (success)
            {
                ShowLibrary();
            }

            Status.Text = success ? request.Destination?.Profile is null ? CommonText.Done : ConnectionsText.TestPassedStatus
                : WorkspacesText.CredentialFailed;
        }
    });

    private async void OnRemove(object? sender, RoutedEventArgs args)
    {
        if (!_confirmRemoval)
        {
            _confirmRemoval = true;
            Unlock.Clear();
            Handoff.IsVisible = Use.IsVisible = Unlock.IsVisible = Field.IsVisible = false;
            Remove.Content = CommonText.Confirm;
            Status.Text = SettingsText.SecurityDeleteSelectedCredentialAccessibleName;
            return;
        }

        await RunAsync(async request =>
        {
            if (_stores is not null && _selected is { } item
                && await _stores.RemoveAsync(request.Owner, item, request.Token) && request.IsCurrent)
            {
                ShowLibrary();
                await RefreshAsync(request);
            }
            else if (request.IsCurrent)
            {
                Status.Text = WorkspacesText.CredentialFailed;
            }
        });
    }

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
        Body.IsEnabled = false;
        Status.Text = CommonText.LoadingEllipsis;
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
                Status.Text = WorkspacesText.CredentialFailed;
            }
        }
        finally
        {
            if (ReferenceEquals(request, _request))
            {
                _busy = false;
                Body.IsEnabled = true;
                if (string.Equals(Status.Text, CommonText.LoadingEllipsis, StringComparison.Ordinal))
                {
                    Status.Text = string.Empty;
                }

                if (Library.IsVisible)
                {
                    Search.Focus();
                }
            }
        }
    }
}
