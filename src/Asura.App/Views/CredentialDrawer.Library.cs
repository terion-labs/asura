using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private static string Describe(CredentialDestination target) => target.Profile is null ? target.Authority :
        string.Join(" · ", WorkspacesText.CredentialDatabase, target.Authority, target.Database, target.Username);

    private static string ProviderName(CredentialFieldProvider? provider) => provider switch
    {
        CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeePassFile,
        CredentialFieldProvider.KeePassBrowser => WorkspacesText.CredentialKeePassApp,
        CredentialFieldProvider.OnePassword => WorkspacesText.CredentialOnePassword,
        CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialBitwarden,
        _ => PlatformTerms.SecretStore,
    };

    private string ScopeName(WorkspaceId? owner) => owner.HasValue ? _workspace : WorkspacesText.CredentialAllWorkspaces;

    /// <summary>The exact host, with the port when it isn’t the usual one. Never shortened to a guessed parent domain.</summary>
    internal static string SiteName(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var site))
        {
            return origin;
        }

        var host = site.HostNameType == UriHostNameType.Dns ? site.IdnHost : site.Host;
        return site.IsDefaultPort ? host : host + ":" + site.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private string CaptionFor(string username, string place, string source) => string.Join(" · ", new[]
    {
        username.Length == 0 ? WorkspacesText.CredentialNoAccount : username, place, _manage && _filter is null ? source : string.Empty,
    }.Where(part => part.Length > 0));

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

    private void SelectEntry(WorkspaceCredential? entry)
    {
        ShowLibrary();
        if (Entries.Items.OfType<CredentialListItem>().FirstOrDefault(row => row is CredentialRow saved && saved.Entry.Id == entry?.Id
            || row is VaultLoginRow remote && string.Equals(remote.Login.Entry, entry?.Registration.Entry, StringComparison.Ordinal)) is { } row)
        {
            Entries.SelectedItem = row;
            Entries.ScrollIntoView(row);
            if (!_wide)
            {
                InspectRow(row);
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

    private void ShowLibrary()
    {
        // Arrow keys walk the sidebar. Moving on into the list takes Return.
        var walking = _navigation == NavigationMethod.Tab && Sidebar.IsKeyboardFocusWithin;
        ClearDetail();
        ArrangePanes();
        RenderRows();
        if (!walking)
        {
            FocusView();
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
        Filter.ItemsSource = new[] { WorkspacesText.CredentialAllEntries, WorkspacesText.CredentialFavorites, WorkspacesText.CredentialInUse }
            .Concat(_sources.Select(row => row.ToString())).ToArray();
        _rendering = false;
        RenderRows();
        if (result is null)
        {
            Message(WorkspacesText.CredentialLoadFailed);
        }
    }

    private void OnSearch(object? sender, TextChangedEventArgs args)
    {
        // This also arrives late, after the first layout or a change made here.
        // Drawing the same rows again would take the focus from one of them.
        if (!string.Equals(_searched, Search.Text ?? string.Empty, StringComparison.Ordinal) && !_rendering && _request is not null && !Editor.IsVisible && !StoreEditor.IsVisible && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible && Library.IsVisible && !_returnToViewer)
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

        // An open password manager shows its logins without another question.
        // Passing it with the arrow keys doesn't start a slow listing.
        if (_navigation != NavigationMethod.Tab && VaultToOpen is { Store: { } store } open && AccessFor(store) is not null && ListedVault != open)
        {
            _ = RunAsync(request => LoadVaultAsync(request, store));
        }
    }

    private void ChangeFilter(CredentialStoreRow? filter, bool favorites, bool inUse = false)
    {
        VaultPassword.Clear();
        VaultQuick.ClearInput();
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
            var captionTitle = _folder ?? _filter?.Name ?? (_favorites ? WorkspacesText.CredentialFavorites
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
            filters = [.. filters.Select(row => row.Store is { } store && IsOpen(store) ? row with { HasAccess = true } : row)];
            var walking = StoreList.IsKeyboardFocusWithin;
            if (StoreList.ItemsSource is not CredentialStoreRow[] shown || shown.Length != filters.Length || !shown.Zip(filters).All(SameRow))
            {
                StoreList.ItemsSource = filters;
            }
            var sourceIndex = Array.IndexOf(_sources, _filter);
            StoreList.SelectedIndex = sourceIndex;
            if (walking && sourceIndex >= 0)
            {
                Dispatcher.UIThread.Post(() => KeepPlace(sourceIndex));
            }
            Filter.SelectedIndex = _filter is null ? _favorites ? 1 : _inUse ? 2 : 0 : sourceIndex + 3;
            AllEntries.Classes.Set("chosen", _filter is null && !_favorites && !_inUse);
            Favorites.Classes.Set("chosen", _favorites);
            InUse.Classes.Set("chosen", _inUse);
            AllEntriesCount.IsVisible = _entries.Count > 0 || unlinked.Count > 0 || !filters.Any(row => row.Bitwarden && row.ShowLock);
            AllEntriesCount.Text = (_entries.Count + unlinked.Count).ToString(System.Globalization.CultureInfo.CurrentCulture);
            FavoritesCount.Text = _entries.Count(entry => entry.Registration.Favorite).ToString(System.Globalization.CultureInfo.CurrentCulture);
            InUseCount.Text = _entries.Count(IsLinked).ToString(System.Globalization.CultureInfo.CurrentCulture);
            SourceNote.Text = _filter switch
            {
                { Locked: true } => WorkspacesText.CredentialLocked,
                { File: true } => WorkspacesText.CredentialReadOnly,
                { Local: true } => WorkspacesText.CredentialLocalOnly(PlatformTerms.SecretStore),
                { Cloud: true } => WorkspacesText.CredentialOnlyLinked,
                _ when filters.Any(row => row.Locked || row is { Bitwarden: true, ShowLock: true }) => WorkspacesText.CredentialShowingUnlocked,
                _ => string.Empty,
            };
            SourceFooter.IsVisible = _wide && (VaultActions.IsVisible || SourceNote.Text.Length > 0);
            RenderPickerSources();
            FindRemote.IsVisible = !locked && !_wide && _sources.Any(IsSearchable)
                && (!_manage || _filter?.Store?.Provider is null);
            var site = !_manage && request.Destination is { Profile: null };
            TargetCard.IsVisible = !_manage && request.Destination is not null;
            var noForm = _actions is { Password: false, Username: false, OneTimeCode: false };
            UnlockStores.IsVisible = locked;
            var target = _manage ? null : request.Destination;
            _searched = Search.Text ?? string.Empty;
            var query = _searched.Trim();
            var eligible = PickerEntries().Where(entry =>
                (target is null || target == entry.Registration.Destination)
                && (_filter?.Store is not { } store || store.Id == WorkspaceCredentials.StoreIdFor(entry))
                && (!_inUse || IsLinked(entry)) && (_folder is null || string.Equals(FolderFor(entry), _folder, StringComparison.Ordinal))
                && (!_favorites || entry.Registration.Favorite)).ToArray();
            var rows = new List<CredentialListItem>();
            foreach (var entry in eligible.OrderBy(item => !item.Owner.HasValue).ThenByDescending(entry => !_manage && LinkFor(entry)?.IsCurrent == true).ThenByDescending(item => item.Registration.Favorite)
                .ThenBy(item => item.Registration.Label, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = entry.Registration;
                var source = StoreFor(entry)?.Name ?? ProviderName(item.Provider);
                var group = FolderFor(entry) ?? ScopeName(entry.Owner);
                var username = item.Destination.Username ?? item.Username;
                // The picker already names the site above its rows, so a row there says whose login it is.
                var caption = CaptionFor(username, site ? source : item.Destination.Profile is null ? SiteName(item.Destination.Authority) : item.Destination.Authority, source);
                var origin = source;
                if (!_manage && StoreFor(entry) is { } manager && (manager with { HasAccess = manager.Store is { } known && IsOpen(known) }).ShowLock)
                {
                    // The list of password managers under the rows shows this too.
                    source += " · " + manager.LockState;
                    origin = site ? manager.LockState : source;
                }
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

                rows.Add(new CredentialRow(entry, caption, !_wide, IsLinked(entry)) { Source = origin });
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
                    rows.Add(new VaultLoginRow(login, CaptionFor(login.Username, login.Origin.Length == 0 ? string.Empty : SiteName(login.Origin), listed.Name), !_wide)
                    {
                        Source = listed.Name,
                    });
                }
            }

            ResultCount.Text = _unlocking && rows.Count == 0 ? VaultKeyRow.IsVisible ? WorkspacesText.CredentialLocked : string.Empty
                : _filter?.Locked == true ? string.Empty : WorkspacesText.CredentialEntryCount(rows.Count);
            _listed = rows.Count;
            Entries.ItemsSource = rows;
            Entries.IsVisible = rows.Count > 0;
            var waiting = PickerSources.IsVisible && Cards.Any(card => !IsOpen(card.Store));
            Empty.IsVisible = rows.Count == 0 && (!waiting || query.Length > 0) && !locked && _filter?.Locked != true && !_unlocking;
            (EmptyText.Heading, EmptyText.Body) = Explain(query, site ? request.Destination : null);
            Hint.IsVisible = !_manage && !locked && (_indirect || eligible.Length > 0 && (!request.CanUse || !site || noForm));
            Hint.Text = _indirect ? WorkspacesText.CredentialRouteHint : !request.CanUse ? WorkspacesText.CredentialHint
                : !site ? WorkspacesText.CredentialDatabaseHint : WorkspacesText.CredentialNoForm;
            RetryForm.IsVisible = Hint.IsVisible && site && request.CanUse && noForm;
            MatchesHeader.IsVisible = !_manage && target is not null && rows.Count > 0;
            MatchCount.Text = MatchesHeader.IsVisible ? WorkspacesText.CredentialEntryCount(rows.Count) : string.Empty;
            MatchesTitle.Text = site ? WorkspacesText.CredentialForSite : WorkspacesText.CredentialForConnection;
            var shortList = !_manage && query.Length == 0 && eligible.Length <= 4
                && (PickerSources.IsVisible || request.Destination is not null && eligible.Length > 0);
            SearchBar.IsVisible = !locked && !shortList && (_manage && _sources.Length > 0 || eligible.Length > 0 || query.Length > 0);
            SearchBar.IsVisible &= !_unlocking || rows.Count > 0 || query.Length > 0;
            ListCaption.Classes.Set("solo", !SearchBar.IsVisible);
            SearchBar.IsEnabled = _filter?.Locked != true;
            Add.IsVisible = !locked && !_unlocking && (!shortList && !SearchBar.IsVisible || Empty.IsVisible && !_wide && query.Length == 0);
            PickerAdd.IsVisible = !locked && shortList && !Add.IsVisible;
            var none = !_sources.Any(row => !row.Local);
            AddStore.IsVisible = !locked && !_unlocking && query.Length == 0 && (_sources.Length == 0 || !_wide && (_manage ? _filter is null : none));
            // One main action: connect what the person already has, unless it is already connected.
            var connect = AddStore.IsVisible && Empty.IsVisible && none;
            Emphasize(AddStore, connect);
            Emphasize(Add, !connect);
            Add.IsEnabled = QuickAdd.IsEnabled = _stores is not null;
            Add.Content = QuickAddTag();
            var addTip = _filter?.Store?.Provider is null ? WorkspacesText.CredentialNewLoginTip : WorkspacesText.CredentialFindTip;
            ToolTip.SetTip(QuickAdd, addTip);
            Avalonia.Automation.AutomationProperties.SetName(QuickAdd, addTip);
            if (_wide && !Editor.IsVisible && !StoreEditor.IsVisible && !ConnectionReview.IsVisible && !DirectoryPanel.IsVisible)
            {
                if (_unlocking && _selected is null && _previewLogin is null || rows.Count == 0)
                {
                    ClearDetail();
                    ListTitle.Text = captionTitle;
                    ArrangePanes();
                    ShowStoreInfo();
                }
                else
                {
                    Entries.SelectedItem = rows.FirstOrDefault(row => row is CredentialRow saved && saved.Entry.Id == _selected?.Id
                        || row is VaultLoginRow remote && remote.Login == _previewLogin) ?? rows[0];
                    InspectRow((CredentialListItem)Entries.SelectedItem!);
                }
            }
            else if (site && request.CanUse && rows.Count > 0)
            {
                // Return opens the review of the first match. Only the review can fill.
                Entries.SelectedIndex = 0;
            }
        }
        finally
        {
            _rendering = false;
            // The drawer is kept between uses. What a use hides while its rows
            // are rendered kept its old place, as a gap over the sources.
            Library.InvalidateMeasure();
            Library.InvalidateArrange();
        }
    }

    private static void Emphasize(Button button, bool primary)
    {
        button.Classes.Set("PrimaryButton", primary);
        button.Classes.Set("SecondaryButton", !primary);
    }

    /// <summary>Why the list is empty and what to do about it.</summary>
    private (string Heading, string Body) Explain(string query, CredentialDestination? site) =>
        query.Length > 0 ? (WorkspacesText.CredentialEmptySearch(query), WorkspacesText.CredentialEmptySearchBody)
        : _sources.Length == 0 ? (WorkspacesText.CredentialEmptyTitle, WorkspacesText.CredentialEmptyBody)
        : site is not null ? (WorkspacesText.CredentialEmptySite(SiteName(site.Authority)), WorkspacesText.CredentialEmptySiteBody)
        : _favorites ? (WorkspacesText.CredentialEmptyFavorites, WorkspacesText.CredentialEmptyFavoritesBody)
        : _inUse ? (WorkspacesText.CredentialEmptyUse, WorkspacesText.CredentialEmptyUseBody)
        : VaultToOpen is not null ? (WorkspacesText.CredentialVaultEmpty, WorkspacesText.CredentialVaultEmptyBody)
        : _filter is { Store.Provider: { } provider } manager
            ? (WorkspacesText.CredentialEmptyManager(manager.Name), WorkspacesText.CredentialEmptyManagerBody(ManagerName(provider)))
        : _filter is { } local ? (WorkspacesText.CredentialEmptyLocal(local.Name), WorkspacesText.CredentialEmptyLocalBody)
        : _sources.Any(row => !row.Local) ? (WorkspacesText.CredentialEmptyAdded, WorkspacesText.CredentialEmptyAddedBody)
        : (WorkspacesText.CredentialEmptyTitle, WorkspacesText.CredentialEmptyBody);

    private static bool SameRow((CredentialStoreRow Old, CredentialStoreRow New) pair) =>
        pair.Old with { Folders = [] } == pair.New with { Folders = [] } && pair.Old.Folders.SequenceEqual(pair.New.Folders);

    // Rendering can replace the row that has focus. Its replacement takes over.
    private void KeepPlace(int index)
    {
        if (Sidebar.IsEffectivelyVisible && StoreList.SelectedIndex == index && !FocusIsElsewhere
            && (FocusedControl is null or TopLevel || StoreList.IsKeyboardFocusWithin))
        {
            FocusRow(StoreList);
        }
    }

    private string QuickAddTag() => _filter?.Store switch
    {
        { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0, IsImplicit: false } => WorkspacesText.CredentialSignIn,
        { Provider: not null } => WorkspacesText.CredentialFindLogin,
        _ => WorkspacesText.CredentialNewLogin,
    };

    private void ShowStoreInfo()
    {
        Breadcrumb.Text = ListTitle.Text;
        if (_filter is not { Store: { } store } row)
        {
            return;
        }

        StoreTile.Symbol = row.Icon;
        StoreTitle.Text = row.Name;
        StoreDescription.Text = ProviderName(store.Provider);
        StoreState.Text = row.Locked ? WorkspacesText.CredentialLocked
            : SignedOut(store) || store is { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0 } ? WorkspacesText.CredentialSignedOut
            : row.Local || IsOpen(store) ? WorkspacesText.CredentialUnlocked
            : store.Provider is CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassBrowser
                ? WorkspacesText.CredentialNotChecked : row.LockState;
        VaultWorkspace.Text = ScopeName(store.Owner);
        StoreCount.Text = row.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        VaultServerRow.IsVisible = BitwardenAccount.TryParse(store.Source, out var server, out _) && row.Bitwarden;
        VaultServer.Text = VaultServerRow.IsVisible ? server : string.Empty;
        StoreHelper.Text = row.Locked ? WorkspacesText.CredentialLockedStore : store switch
        {
            { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0 } => WorkspacesText.CredentialBitwardenSignIn,
            { Provider: CredentialFieldProvider.KeePassBrowser } => WorkspacesText.CredentialSiteLookupHint,
            _ => string.Empty,
        };
        StoreHelper.IsVisible = !string.IsNullOrEmpty(StoreHelper.Text);
        UnlockSource.IsVisible = row.Locked;
        StoreAdd.IsVisible = !row.Locked && !_unlocking;
        StoreAdd.Content = QuickAddTag();
        RemoveStore.IsVisible = !store.IsImplicit;
        RemoveStore.IsEnabled = CanRemove(row);
        RemoveReason.IsVisible = RemoveStore is { IsVisible: true, IsEnabled: false };
        RemoveReason.Text = RemoveReason.IsVisible ? WhyKept(row) : string.Empty;
    }

    // One that waits for its password has no access to end.
    private bool CanLock(CredentialStoreRow row) => row is { Locked: false, Store: { } store } && (row.Local || IsOpen(store));

    private static bool CanRemove(CredentialStoreRow row) => row is { Count: 0, Locked: false };

    private static string WhyKept(CredentialStoreRow row) => row.Locked
        ? WorkspacesText.CredentialRemoveLocked(row.Name) : WorkspacesText.CredentialRemoveBlocked(row.Name);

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
            Wait(source.Name);
            _usedQuick = true;
            using var result = await credentials.ResumeBitwardenAsync(request.Owner, saved,
                new(CredentialFieldProvider.Bitwarden, saved.Source, string.Empty), QuickUnlockMethod.Biometric, null, Work);
            if (!request.IsCurrent)
            {
                return;
            }
            if (result.Status != CredentialDiscoveryStatus.Success)
            {
                Message(DiscoveryError(result.Status, saved.Provider));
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
        else if (request.IsCurrent)
        {
            Message(WorkspacesText.CredentialStillLocked);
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
