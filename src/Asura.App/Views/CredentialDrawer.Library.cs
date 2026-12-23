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
        CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeePass,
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
        Search.Clear();
        ShowLibrary();
        if (_wide && Entries.ItemCount > 0)
        {
            Entries.SelectedIndex = 0;
        }
    }

    private void OnMore(object? sender, RoutedEventArgs args) => OtherActions.IsVisible = !OtherActions.IsVisible;

    private void ShowLibrary()
    {
        ClearDetail();
        ArrangePanes();
        RenderRows();
        if (SearchBar.IsVisible)
        {
            Search.Focus();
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
        var counts = _entries.CountBy(WorkspaceCredentials.StoreIdFor).ToDictionary();
        _sources = [.. (result?.Stores ?? []).OrderBy(store => !store.Owner.HasValue)
            .ThenBy(store => store.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(store => new CredentialStoreRow(store, store.IsImplicit ? ProviderName(store.Provider) : store.Name,
                ScopeName(store.Owner), counts.GetValueOrDefault(store.Id)))];
        _filter = _sources.FirstOrDefault(row => row.Store?.Id == _filter?.Store?.Id);
        _rendering = true;
        StoreList.ItemsSource = _sources;
        Filter.ItemsSource = new[] { WorkspacesText.CredentialAllEntries, WorkspacesText.IconHeart }
            .Concat(_sources.Select(row => row.ToString())).ToArray();
        _rendering = false;
        RenderRows();
        Message(result is null ? ConnectionsText.CredentialUnavailableStatus : string.Empty);
    }

    private void OnSearch(object? sender, TextChangedEventArgs args)
    {
        if (!_rendering && _request is not null && !Editor.IsVisible && !StoreEditor.IsVisible)
        {
            if (_wide && Review.IsVisible)
            {
                ClearDetail();
            }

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
            ChangeFilter(Filter.SelectedIndex > 1 ? _sources[Filter.SelectedIndex - 2] : null, Filter.SelectedIndex == 1);
        }
        else if (ReferenceEquals(sender, StoreList) && StoreList.SelectedItem is CredentialStoreRow row)
        {
            ChangeFilter(row, false);
        }
    }

    private void ChangeFilter(CredentialStoreRow? filter, bool favorites)
    {
        _filter = filter;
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
            StoreList.SelectedItem = _filter;
            Filter.SelectedIndex = _filter is null ? _favorites ? 1 : 0 : Array.IndexOf(_sources, _filter) + 2;
            AllEntries.Classes.Set("Accent", _filter is null && !_favorites);
            Favorites.Classes.Set("Accent", _favorites);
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
            var eligible = _entries.Where(entry =>
                (target is null || target == entry.Registration.Destination)
                && (_filter?.Store is not { } store || store.Id == WorkspaceCredentials.StoreIdFor(entry))
                && (!_favorites || entry.Registration.Favorite)).ToArray();
            var rows = new List<CredentialRow>();
            foreach (var entry in eligible.OrderBy(item => !item.Owner.HasValue).ThenByDescending(item => item.Registration.Favorite)
                .ThenBy(item => item.Registration.Label, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = entry.Registration;
                var source = StoreFor(entry)?.Name ?? ProviderName(item.Provider);
                var caption = string.Join(" · ", new[] { item.Username.Length == 0 && _manage ? item.Destination.Authority : item.Username, _filter is null ? source : null }
                    .Where(part => !string.IsNullOrEmpty(part)));
                if (query.Length > 0 && !item.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !caption.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !source.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                    && !item.Destination.Authority.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !ProviderName(item.Provider).Contains(query, StringComparison.CurrentCultureIgnoreCase))
                {
                    continue;
                }

                rows.Add(new(entry, caption, ScopeName(entry.Owner),
                    _filter is null && (rows.Count == 0 || rows[^1].Entry.Owner != entry.Owner), !_wide));
            }

            Entries.ItemsSource = rows;
            Entries.IsVisible = rows.Count > 0;
            Empty.IsVisible = rows.Count == 0 && !locked;
            EmptyText.Text = _sources.Length == 0 ? WorkspacesText.CredentialNoStores
                : site && query.Length == 0 ? WorkspacesText.CredentialNoMatches
                : query.Length > 0 || _favorites ? FilesText.NoMatchingItems : SettingsText.SecurityNoStoredCredentialsHeading;
            SearchBar.IsVisible = !locked && (_manage || eligible.Length > 0 || query.Length > 0);
            Add.IsVisible = !locked && !SearchBar.IsVisible;
            Add.IsEnabled = QuickAdd.IsEnabled = _stores is not null;
            Add.Content = QuickAddTag();
            ToolTip.SetTip(QuickAdd, Add.Content);
            Avalonia.Automation.AutomationProperties.SetName(QuickAdd, QuickAddTag());
            if (StoreInfo.IsVisible)
            {
                ShowStoreInfo();
            }
        }
        finally
        {
            _rendering = false;
        }
    }

    private string QuickAddTag() => _filter?.Store?.Provider is null
        ? WorkspacesText.CredentialNewLogin : WorkspacesText.CredentialLinkLogin;

    private void ShowStoreInfo()
    {
        var store = _filter?.Store;
        StoreTile.Symbol = _filter?.Icon ?? FluentIcons.Common.Symbol.Key;
        StoreTitle.Text = _filter?.Name ?? (_favorites ? WorkspacesText.IconHeart : WorkspacesText.CredentialAllEntries);
        StoreDescription.Text = store is null ? _sources.Length == 0 ? WorkspacesText.CredentialNoStores : string.Empty
            : string.Join(" · ", ProviderName(store.Provider), ScopeName(store.Owner)) +
                (store.Source.Length == 0 ? string.Empty : Environment.NewLine + store.Source);
        StoreAdd.Content = QuickAddTag();
        RemoveStore.IsVisible = store is { IsImplicit: false } && _filter?.Count == 0;
        RemoveStore.Content = WorkspacesText.CredentialRemoveStore;
    }

    private void OnEntrySelected(object? sender, SelectionChangedEventArgs args)
    {
        if (!_rendering && _wide && Entries.SelectedItem is CredentialRow row)
        {
            StartReview(row.Entry);
        }
    }

    private void OnEntryTapped(object? sender, TappedEventArgs args)
    {
        if (args.Source is Control control && control.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is CredentialRow row)
        {
            StartReview(row.Entry);
        }
    }
}
