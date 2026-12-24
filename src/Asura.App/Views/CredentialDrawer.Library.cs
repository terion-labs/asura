using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private static string Describe(CredentialDestination target) => target.Profile is null ? target.Authority :
        string.Join(" · ", WorkspacesText.CredentialDatabase, target.Authority, target.Database, target.Username);

    private static string ProviderName(CredentialFieldProvider? provider) => provider switch
    {
        CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeePass + " · " + CommonText.File,
        CredentialFieldProvider.KeePassBrowser => WorkspacesText.CredentialKeePass + " · " + ShellText.MainBrowserTitle,
        CredentialFieldProvider.OnePassword => WorkspacesText.CredentialOnePassword,
        CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialBitwarden,
        _ => PlatformTerms.SecretStore,
    };

    private string ScopeName(WorkspaceId? owner) => owner.HasValue ? _workspace : ConnectionsText.CredentialScopeGlobal;

    private CredentialStoreRow? StoreFor(WorkspaceCredential item)
    {
        var id = WorkspaceCredentials.StoreIdFor(item);
        return _sources.FirstOrDefault(source => source.Store?.Id == id);
    }

    private void OnManage(object? sender, RoutedEventArgs args)
    {
        _manage = true;
        if (_entries.Count == 0 && _sources is [{ Bitwarden: true } only])
        {
            _filter = only;
        }
        Search.Clear();
        ShowLibrary();
    }

    private static string? FolderFor(WorkspaceCredential entry)
    {
        var item = entry.Registration;
        var slash = item.Entry.LastIndexOf('/');
        return item.Provider == CredentialFieldProvider.KeePassXc && slash > 0 ? item.Entry[..slash] : null;
    }

    private void SelectEntry(SecretRef? id)
    {
        ShowLibrary();
        if (Entries.Items.OfType<CredentialRow>().FirstOrDefault(row => row.Entry.Id == id) is { } row)
        {
            Entries.SelectedItem = row;
            Entries.ScrollIntoView(row);
            if (!_wide)
            {
                StartReview(row.Entry);
            }
        }
    }

    private void OnPreviewUse(object? sender, RoutedEventArgs args)
    {
        if (_selected is { } entry && _request is { IsCurrent: true, CanUse: true } request
            && entry.Registration.Destination == request.Destination)
        {
            _returnToViewer = true;
            _manage = false;
            StartReview(entry);
        }
    }

    private void OnFolder(object? sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: CredentialFolder folder })
        {
            _folder = folder.Selected ? null : folder.Name;
            Search.Clear();
            ShowLibrary();
        }
    }

    private void OnInUse(object? sender, RoutedEventArgs args) => ChangeFilter(null, false, true);

    private void OnMore(object? sender, RoutedEventArgs args) => OtherActions.IsVisible = !OtherActions.IsVisible;

    private void ShowLibrary()
    {
        ClearDetail();
        ArrangePanes();
        RenderRows();
        if (VaultQuick.IsEffectivelyVisible && VaultQuick.Active != QuickUnlockMethod.Off)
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
        else
        {
            Add.Focus();
        }
    }

    private async Task RefreshAsync(CredentialPanelRequest request)
    {
        var result = _stores is null ? null : await _stores.ListCatalogAsync(request.Owner, request.Token);
        if (!request.IsCurrent)
        {
            return;
        }

        _entries = result?.Entries ?? [];
        _links = result?.Links ?? [];
        var counts = _entries.CountBy(WorkspaceCredentials.StoreIdFor).ToDictionary();
        _sources = [.. (result?.Stores ?? []).OrderBy(store => !store.Owner.HasValue)
            .ThenBy(store => store.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(store => new CredentialStoreRow(store, store.IsImplicit ? ProviderName(store.Provider) : store.Name,
                ScopeName(store.Owner), counts.GetValueOrDefault(store.Id), _stores?.IsStoreLocked(store.Id) == true))];
        BuildPickerSources();
        _filter = _sources.FirstOrDefault(row => row.Store?.Id == _filter?.Store?.Id);
        _rendering = true;
        StoreList.ItemsSource = _sources;
        Filter.ItemsSource = new[] { WorkspacesText.CredentialAllEntries, WorkspacesText.IconHeart, WorkspacesText.CredentialInUse }
            .Concat(_sources.Select(row => row.ToString())).ToArray();
        _rendering = false;
        RenderRows();
        Message(result is null ? ConnectionsText.CredentialUnavailableStatus : string.Empty);
    }

    private void OnSearch(object? sender, TextChangedEventArgs args)
    {
        if (!_rendering && _request is not null && !Editor.IsVisible && !StoreEditor.IsVisible && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible && Library.IsVisible && !_returnToViewer)
        {

            RenderRows();
        }
    }

    private void OnAll(object? sender, RoutedEventArgs args) => ChangeFilter(null, false);

    private void OnFavorites(object? sender, RoutedEventArgs args) => ChangeFilter(null, true);

    private void OnStoreFilter(object? sender, SelectionChangedEventArgs args)
    {
        if (_rendering || !_manage)
        {
            return;
        }

        if (ReferenceEquals(sender, Filter) && Filter.SelectedIndex >= 0)
        {
            ChangeFilter(Filter.SelectedIndex > 2 ? _sources[Filter.SelectedIndex - 3] : null, Filter.SelectedIndex == 1, Filter.SelectedIndex == 2);
        }
        else if (ReferenceEquals(sender, StoreList) && StoreList.SelectedItem is CredentialStoreRow row)
        {
            ChangeFilter(row, false);
        }
    }

    private void ChangeFilter(CredentialStoreRow? filter, bool favorites, bool inUse = false)
    {
        VaultPassword.Clear();
        _filter = _sources.FirstOrDefault(row => row.Store == filter?.Store);
        _folder = null;
        _inUse = inUse;
        ListScroll.ScrollToHome();
        _favorites = favorites;
        Search.Clear();
        ShowLibrary();
    }

    private void RenderRows()
    {
        if (_request is not { } request || _rendering)
        {
            return;
        }

        _rendering = true;
        try
        {
            var locked = _stores?.IsLocked == true;
            ArrangePanes();
            var captionTitle = _folder ?? _filter?.Name ?? (_favorites ? WorkspacesText.IconHeart
                : _inUse ? WorkspacesText.CredentialInUse : WorkspacesText.CredentialAllEntries);
            ListTitle.Text = captionTitle;
            var listed = ListedVault;
            var unlinked = UnlinkedLogins(listed);
            SetVaultControls(listed);
            var filters = _sources.Select(row => row == listed ? row with { VaultCount = row.Count + unlinked.Count }
                : row == _filter && row.File && !row.Locked
                ? row with
                {
                    Folders = [.. _entries.Where(entry => StoreFor(entry) == row)
                    .Select(FolderFor).OfType<string>().GroupBy(name => name, StringComparer.Ordinal)
                    .OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
                    .Select(group => new CredentialFolder(group.Key, group.Count(), string.Equals(group.Key, _folder, StringComparison.Ordinal)))]
                } : row).ToArray();
            StoreList.ItemsSource = filters.Select(row => row.Store is { } store && IsOpen(store)
                ? row with { HasAccess = true } : row).ToArray();
            var sourceIndex = Array.IndexOf(_sources, _filter);
            StoreList.SelectedIndex = sourceIndex;
            Filter.SelectedIndex = _filter is null ? _favorites ? 1 : _inUse ? 2 : 0 : sourceIndex + 3;
            AllEntries.Classes.Set("chosen", _filter is null && !_favorites && !_inUse);
            Favorites.Classes.Set("chosen", _favorites);
            InUse.Classes.Set("chosen", _inUse);
            VaultDisconnect.IsVisible = true;
            AllEntriesCount.IsVisible = _entries.Count > 0 || unlinked.Count > 0 || !filters.Any(row => row.Bitwarden && row.ShowLock);
            AllEntriesCount.Text = (_entries.Count + unlinked.Count).ToString(System.Globalization.CultureInfo.CurrentCulture);
            FavoritesCount.Text = _entries.Count(entry => entry.Registration.Favorite).ToString(System.Globalization.CultureInfo.CurrentCulture);
            InUseCount.Text = _entries.Count(IsLinked).ToString(System.Globalization.CultureInfo.CurrentCulture);
            SourceNote.Text = _filter switch
            {
                { Locked: true } => WorkspacesText.CredentialLocked,
                { File: true } => FilesText.PrivilegeReadOnly,
                { Local: true } => WorkspacesText.CredentialLocalOnly,
                { Cloud: true } => WorkspacesText.CredentialOnlyLinked,
                _ => WorkspacesText.CredentialShowingUnlocked,
            };
            RenderPickerSources();
            FindRemote.IsVisible = !locked && !_wide && _sources.Any(IsSearchable)
                && (!_manage || _filter?.Store?.Provider is null);
            var site = !_manage && request.Destination is { Profile: null };
            TargetCard.IsVisible = !_manage && request.Destination is not null;
            var noForm = _actions is { Password: false, Username: false, OneTimeCode: false };
            Hint.IsVisible = !_manage && !locked;
            Hint.Text = !request.CanUse ? WorkspacesText.CredentialHint
                : !site ? WorkspacesText.CredentialDatabaseHint : noForm ? WorkspacesText.CredentialNoForm
                : _actions is { Password: false, OneTimeCode: true } ? WorkspacesText.CredentialCode
                : WorkspacesText.CredentialBrowserHint;
            Manual.IsVisible = request.CanUse && !locked;
            Passkey.IsVisible = site && !locked;
            More.IsVisible = Manual.IsVisible || Passkey.IsVisible;
            UnlockStores.IsVisible = locked;
            var target = _manage ? null : request.Destination;
            var query = Search.Text?.Trim() ?? string.Empty;
            var eligible = PickerEntries().Where(entry =>
                (target is null || target == entry.Registration.Destination)
                && (_filter?.Store is not { } store || store.Id == WorkspaceCredentials.StoreIdFor(entry))
                && (!_inUse || IsLinked(entry)) && (_folder is null || string.Equals(FolderFor(entry), _folder, StringComparison.Ordinal))
                && (!_favorites || entry.Registration.Favorite)).ToArray();
            var rows = new List<CredentialListItem>();
            WorkspaceId? previousOwner = null;
            foreach (var entry in eligible.OrderBy(item => !item.Owner.HasValue).ThenByDescending(entry => !_manage && LinkFor(entry)?.IsCurrent == true).ThenByDescending(item => item.Registration.Favorite)
                .ThenBy(item => item.Registration.Label, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = entry.Registration;
                var source = StoreFor(entry)?.Name ?? ProviderName(item.Provider);
                var group = FolderFor(entry) ?? ScopeName(entry.Owner);
                var username = item.Destination.Username ?? item.Username;
                var caption = _manage ? source + " · " + group
                    : string.IsNullOrEmpty(username) ? source : username + " · " + source;
                if (query.Length > 0 && !item.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !caption.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !source.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !username.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !group.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !item.Destination.Authority.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !ProviderName(item.Provider).Contains(query, StringComparison.CurrentCultureIgnoreCase))
                {
                    continue;
                }

                var scope = entry.Owner.HasValue ? WorkspacesText.CredentialWorkspaceOnly(_workspace)
                    : ConnectionsText.CredentialScopeGlobal + " · " + WorkspacesText.CredentialAllWorkspaces;
                rows.Add(new CredentialRow(entry, caption, scope, !_manage && (rows.Count == 0 || previousOwner != entry.Owner), !_wide, IsLinked(entry)));
                previousOwner = entry.Owner;
            }

            if (_manage && listed is not null && (_filter is null || _filter == listed) && !_inUse && !_favorites)
            {
                var remote = unlinked.Where(login => query.Length == 0 || login.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    || login.Username.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    || login.Origin.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || listed.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
                foreach (var login in remote.OrderBy(login => login.Label, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(login => login.Username, StringComparer.CurrentCultureIgnoreCase))
                {
                    var caption = string.Join(" · ", new[] { login.Username, login.Origin, _filter is null ? listed.Name : string.Empty }
                        .Where(part => part.Length > 0));
                    rows.Add(new VaultLoginRow(login, caption.Length == 0 ? listed.Name : caption, !_wide));
                }
            }

            ResultCount.Text = VaultPrompt.IsVisible ? VaultKeyRow.IsVisible ? WorkspacesText.CredentialLocked : string.Empty
                : _filter?.Locked == true ? string.Empty : WorkspacesText.CredentialEntryCount(rows.Count);
            Entries.ItemsSource = rows;
            Entries.IsVisible = rows.Count > 0;
            Empty.IsVisible = rows.Count == 0 && (!PickerSources.IsVisible || query.Length > 0) && !locked && _filter?.Locked != true && !VaultPrompt.IsVisible;
            EmptyText.Text = _sources.Length == 0 ? WorkspacesText.CredentialNoStores
                : site && query.Length == 0 ? WorkspacesText.CredentialNoMatches
                : query.Length > 0 || _favorites ? FilesText.NoMatchingItems
                : VaultToOpen is not null ? WorkspacesText.CredentialVaultEmpty
                : _sources.Any(row => row.Bitwarden) ? WorkspacesText.CredentialLockedStore : SettingsText.SecurityNoStoredCredentialsHeading;
            var shortList = !_manage && query.Length == 0 && eligible.Length <= 4
                && (PickerSources.IsVisible || request.Destination is not null && eligible.Length > 0);
            if (PickerSources.IsVisible && request.CanUse && !noForm && eligible.Length == 0)
            {
                Hint.IsVisible = false;
            }
            PickerAdd.IsVisible = !locked && shortList;
            SearchBar.IsVisible = !locked && !shortList && (_manage || eligible.Length > 0 || query.Length > 0);
            SearchBar.IsVisible &= !VaultPrompt.IsVisible || rows.Count > 0 || query.Length > 0;
            ListCaption.Classes.Set("solo", !SearchBar.IsVisible);
            SearchBar.IsEnabled = _filter?.Locked != true;
            Add.IsVisible = !locked && !shortList && !SearchBar.IsVisible && !VaultPrompt.IsVisible;
            Add.IsEnabled = QuickAdd.IsEnabled = _stores is not null;
            Add.Content = QuickAddTag();
            ToolTip.SetTip(QuickAdd, Add.Content);
            Avalonia.Automation.AutomationProperties.SetName(QuickAdd, QuickAddTag());
            if (_wide && !Editor.IsVisible && !StoreEditor.IsVisible && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible)
            {
                if (rows.Count > 0)
                {
                    Entries.SelectedItem = rows.FirstOrDefault(row => row is CredentialRow saved && saved.Entry.Id == _selected?.Id
                        || row is VaultLoginRow remote && remote.Login == _previewLogin) ?? rows[0];
                    InspectRow((CredentialListItem)Entries.SelectedItem!);
                }
                else
                {
                    ClearDetail();
                    ListTitle.Text = captionTitle;
                    ArrangePanes();
                    ShowStoreInfo();
                }
            }
        }
        finally
        {
            _rendering = false;
        }
    }

    private string QuickAddTag() => _filter?.Store switch
    {
        { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0, IsImplicit: false } => CommonText.Connect,
        { Provider: not null } => WorkspacesText.CredentialFindLogin,
        _ => WorkspacesText.CredentialNewLogin,
    };

    private void ShowStoreInfo()
    {
        var store = _filter?.Store;
        StoreTile.Symbol = _filter?.Icon ?? FluentIcons.Common.Symbol.Key;
        StoreTitle.Text = _filter?.Name ?? (_favorites ? WorkspacesText.IconHeart : WorkspacesText.CredentialAllEntries);
        StoreDescription.Text = store is null ? _sources.Length == 0 ? WorkspacesText.CredentialNoStores : string.Empty
            : string.Join(" · ", ProviderName(store.Provider), ScopeName(store.Owner));
        StoreHelper.Text = store switch
        {
            { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0 } => WorkspacesText.CredentialBitwardenSignIn,
            { Provider: CredentialFieldProvider.KeePassBrowser } => WorkspacesText.CredentialSiteLookupHint,
            { Provider: not null } => WorkspacesText.CredentialFindHint,
            _ => string.Empty,
        };
        Breadcrumb.Text = ListTitle.Text;
        UnlockSource.IsVisible = _filter?.Locked == true;
        StoreAdd.IsVisible = !UnlockSource.IsVisible && VaultToOpen is null;
        if (UnlockSource.IsVisible)
        {
            StoreDescription.Text = WorkspacesText.CredentialLockedStore;
        }
        if (store is null && _sources.Length > 0)
        {
            StoreDescription.Text = WorkspacesText.CredentialNoEntry;
        }
        StoreHelper.IsVisible = VaultToOpen is null && !UnlockSource.IsVisible && !string.IsNullOrEmpty(StoreHelper.Text);
        StoreAdd.Content = QuickAddTag();
        VaultServerRow.IsVisible = StoreDisconnect.IsVisible = VaultToOpen is not null;
        VaultDisconnect.IsVisible = !StoreDisconnect.IsVisible;
        if (VaultServerRow.IsVisible && store is not null && BitwardenAccount.TryParse(store.Source, out var server, out _))
        {
            StoreDescription.Text = WorkspacesText.CredentialBitwarden;
            VaultServer.Text = server;
            VaultWorkspace.Text = ScopeName(store.Owner);
            Breadcrumb.Text = WorkspacesText.CredentialStore;
        }
        RemoveStore.IsVisible = store is { IsImplicit: false } && _filter is { Count: 0, Locked: false };
        RemoveStore.Content = WorkspacesText.CredentialRemoveStore;
    }

    private CredentialConnectionLink? LinkFor(WorkspaceCredential entry) => _links.FirstOrDefault(link => link.EntryId == entry.Id);

    private bool IsLinked(WorkspaceCredential entry) => entry.Registration.Destination.Profile is null || LinkFor(entry)?.IsCurrent == true;

    private async void OnLockSource(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var source = _selected is { } entry ? StoreFor(entry) : ListedVault;
        if (_stores is not { } stores || source?.Store is not { } store)
        {
            return;
        }

        await LockSourceAsync(request, stores, store);
    });

    private async Task LockSourceAsync(CredentialPanelRequest request, WorkspaceCredentials stores, CredentialStore store)
    {
        ClearDetail();
        ForgetAccess(store);
        // LockStore invalidates all transient site choices, even in other windows.
        _siteLogins.Clear();
        stores.Locked -= OnLocked;
        try
        {
            stores.LockStore(request.Owner, store);
        }
        finally
        {
            if (request.IsCurrent)
            {
                stores.Locked += OnLocked;
            }
        }
        await RefreshAsync(request);
        if (request.IsCurrent)
        {
            ChangeFilter(_manage ? _sources.FirstOrDefault(row => row.Store == store) : null, false);
            if (!_manage)
            {
                await LoadOpenStoresAsync(request);
            }
        }
    }

    private async void OnUnlockSource(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var source = (sender as Button)?.DataContext as CredentialStoreRow ?? _filter;
        if (_stores is { } credentials && source?.Store is { } saved && MethodFor(saved) == QuickUnlockMethod.Biometric)
        {
            using var result = await credentials.ResumeBitwardenAsync(request.Owner, saved,
                new(CredentialFieldProvider.Bitwarden, saved.Source, string.Empty), QuickUnlockMethod.Biometric, null, request.Token);
            if (!request.IsCurrent)
            {
                return;
            }
            if (result.Status != CredentialDiscoveryStatus.Success)
            {
                Message(DiscoveryError(result.Status));
                return;
            }
            RememberAccess(saved, result.Session, null);
            await RefreshAsync(request);
            if (request.IsCurrent && VaultToOpen?.Store == saved)
            {
                await LoadVaultAsync(request, saved);
            }
            return;
        }
        if (_stores is { } stores && source?.Store is { } store && await stores.UnlockStoreAsync(request.Owner, store, request.Token)
            && request.IsCurrent)
        {
            await RefreshAsync(request);
            if (request.IsCurrent)
            {
                ShowLibrary();
            }
        }
    });

    private void OnEntrySelected(object? sender, SelectionChangedEventArgs args)
    {
        if (!_rendering && _wide && Entries.SelectedItem is CredentialListItem row)
        {
            InspectRow(row);
        }
    }

    private void OnEntryTapped(object? sender, TappedEventArgs args)
    {
        if (!_wide && args.Source is Control control && control.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is CredentialListItem row)
        {
            InspectRow(row);
        }
    }
}
