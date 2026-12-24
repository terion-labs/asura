using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views;

internal sealed record CredentialMatch(CredentialCandidate Candidate)
{
    public string Label => Candidate.Label;
    public string Caption => string.Join(" · ", new[] { Candidate.Username, Candidate.Origin }
        .Where(value => value.Length != 0).DefaultIfEmpty(Candidate.Entry));
    public override string ToString() => Label;
}

public sealed partial class CredentialDrawer
{
    private CredentialCandidate? _candidate;
    private CredentialStore? _disconnecting;
    private readonly Dictionary<CredentialStore, SecretMaterial> _access = [];
    private readonly HashSet<CredentialStore> _delegated = [];

    private void ClearDirectory()
    {
        ClearChallenge();
        _candidate = null;
        _disconnecting = null;
        _enrolling = null;
        DirectoryPanel.IsVisible = false;
        DirectoryStore.ItemsSource = Matches.ItemsSource = OneAccount.ItemsSource = null;
        DirectoryPassword.Clear();
        DirectoryQuery.Clear();
        LoginEmail.Clear();
        Master.Clear();
        Verification.Clear();
        DirectorySite.Text = StoreHelper.Text = FoundHint.Text = string.Empty;
    }

    private static bool IsSearchable(CredentialStoreRow row) =>
        !row.Locked && row.Store?.Provider is not null && row.Store is not
        { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0, IsImplicit: true };

    private void ForgetAccess(CredentialStore? store = null)
    {
        if (store is null || _listedStore == store)
        {
            _vaultLogins = null;
            _listedStore = null;
        }

        if (store is null)
        {
            foreach (var secret in _access.Values)
            {
                secret.Dispose();
            }
            _access.Clear();
            _delegated.Clear();
            _signedOut.Clear();
            _siteLogins.Clear();
        }
        else
        {
            if (_access.Remove(store, out var secret))
            {
                secret.Dispose();
            }
            _delegated.Remove(store);
            _siteLogins.Remove(store);
        }
    }

    // Each store owns its own drawer-scoped access. A site search must not
    // discard another store's session or its open library listing.
    private void RememberAccess(CredentialStore store, SecretMaterial? session, SecretMaterial? passphrase)
    {
        _signedOut.Remove(store.Source);
        if (store.Provider is CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassBrowser)
        {
            _delegated.Add(store);
            return;
        }
        var access = store.Provider == CredentialFieldProvider.KeePassXc ? passphrase : session;
        if (access is not null)
        {
            // A new Bitwarden unlock invalidates the older CLI session. Keep
            // already-open sibling stores in this drawer usable as well.
            if (store.Provider == CredentialFieldProvider.Bitwarden)
            {
                foreach (var sibling in _access.Keys.Where(other => other != store && other.Provider == store.Provider
                    && string.Equals(other.Source, store.Source, StringComparison.Ordinal)).ToArray())
                {
                    _access[sibling].Dispose();
                    _access[sibling] = access.Clone();
                }
            }

            var copy = access.Clone();
            if (_access.Remove(store, out var old))
            {
                old.Dispose();
            }
            _access.Add(store, copy);
        }
    }

    private SecretMaterial? AccessFor(CredentialStore? store) =>
        store is not null && _stores?.IsStoreLocked(store.Id) == false ? _access.GetValueOrDefault(store) : null;

    private void ForgetRegionAccess(string source)
    {
        var region = BitwardenAccount.TryParse(source, out var server, out _) ? server : source;
        foreach (var row in _sources.Where(row => row.Bitwarden && row.Store is { } store
            && BitwardenAccount.TryParse(store.Source, out var current, out _) && string.Equals(region, current, StringComparison.Ordinal)))
        {
            ForgetAccess(row.Store!);
            _signedOut.Add(row.Store!.Source);
        }
    }

    private static string DiscoveryError(CredentialDiscoveryStatus status) => status switch
    {
        CredentialDiscoveryStatus.CodeRequired => WorkspacesText.CredentialVerificationHint,
        CredentialDiscoveryStatus.AccountChanged => WorkspacesText.CredentialAccountChanged,
        CredentialDiscoveryStatus.UnlockFailed => WorkspacesText.CredentialUnlockFailed,
        CredentialDiscoveryStatus.MissingTool => WorkspacesText.CredentialToolMissing,
        _ => WorkspacesText.CredentialConnectFailed,
    };

    private void OnChooseRemote(object? sender, RoutedEventArgs args)
    {
        if (LoginStore.SelectedItem is CredentialStoreRow row)
        {
            ShowDirectory(row);
        }
    }

    private void OnFindRemote(object? sender, RoutedEventArgs args)
    {
        if (_sources.Where(IsSearchable).OrderByDescending(row => row.Store is { } store && IsOpen(store))
            .ThenBy(row => row.Store?.Source.Length == 0).FirstOrDefault() is { } row)
        {
            ShowDirectory(row);
        }
    }

    private void ShowDirectory(CredentialStoreRow row, IReadOnlyList<CredentialCandidate>? initial = null)
    {
        if (_request is not { IsCurrent: true } request || !IsSearchable(row))
        {
            return;
        }

        if (row.Store is { Provider: CredentialFieldProvider.Bitwarden, Source.Length: 0 } existing)
        {
            StartEnrollment(existing, request);
            return;
        }

        ClearDetail();
        DirectoryPanel.IsVisible = true;
        DirectoryStore.ItemsSource = _sources.Where(IsSearchable).ToArray();
        DirectoryStore.SelectedItem = row;
        ConfigureDirectory(row);
        initial ??= row.Store is { } store ? _siteLogins.GetValueOrDefault(store) : null;
        if (initial is { Count: > 0 })
        {
            ShowMatches(initial);
        }
        ArrangePanes();
        FocusDirectory();
    }

    private void OnDirectoryStore(object? sender, SelectionChangedEventArgs args)
    {
        if (DirectoryPanel.IsVisible && DirectoryStore.SelectedItem is CredentialStoreRow row)
        {
            ConfigureDirectory(row);
        }
    }

    private void ConfigureDirectory(CredentialStoreRow row)
    {
        var provider = row.Store!.Provider;
        var browser = provider == CredentialFieldProvider.KeePassBrowser;
        var connect = provider == CredentialFieldProvider.Bitwarden && row.Store.Source.Length == 0;
        _disconnecting = null;
        Disconnect.IsVisible = provider == CredentialFieldProvider.Bitwarden && !connect;
        Disconnect.Content = CommonText.Disconnect;
        var site = _request?.Destination is { Profile: null } target ? target.Authority : null;
        Breadcrumb.Text = string.Join("   /   ", row.Name, row.Scope);
        DirectoryQuery.Clear();
        DirectoryPassword.Clear();
        Matches.ItemsSource = null;
        Matches.IsVisible = FoundHint.IsVisible = false;
        DirectoryUnlockRow.IsVisible = !connect && AccessFor(row.Store) is null
            && provider is CredentialFieldProvider.Bitwarden or CredentialFieldProvider.KeePassXc;
        DirectoryQuick.Reset();
        DirectoryQuick.Configure(DirectoryUnlockRow.IsVisible && row.Bitwarden ? _stores : null, _request?.Owner,
            row.Store, DirectoryPassword, DirectoryPasswordLabel);
        Prompt(DirectoryPassword, DirectoryPasswordLabel, provider == CredentialFieldProvider.Bitwarden
            ? WorkspacesText.CredentialMasterPassword : ConnectionsText.CredentialKindPassphrase);
        DirectoryQuery.IsVisible = !browser && !connect;
        FindItems.IsVisible = !browser;
        FindItems.Content = connect ? CommonText.Connect : CommonText.Search;
        DirectorySite.Text = site;
        DirectorySite.IsVisible = FindSite.IsVisible = site is not null && provider != CredentialFieldProvider.KeePassXc && !connect;
        DirectoryHint.Text = provider switch
        {
            CredentialFieldProvider.KeePassBrowser => site is null ? WorkspacesText.CredentialOpenSite : WorkspacesText.CredentialSiteLookupHint,
            CredentialFieldProvider.Bitwarden => connect ? WorkspacesText.CredentialBitwardenSignIn : WorkspacesText.CredentialSearchHint,
            _ => WorkspacesText.CredentialFindHint,
        };
        Message(string.Empty);
    }

    private async void OnDisconnect(object? sender, RoutedEventArgs args)
    {
        if (DirectoryStore.SelectedItem is not CredentialStoreRow { Store: { Provider: CredentialFieldProvider.Bitwarden } store } row)
        {
            return;
        }

        if (_disconnecting != store)
        {
            ConfigureDirectory(row);
            _disconnecting = store;
            DirectoryQuery.IsVisible = DirectoryUnlockRow.IsVisible = FindSite.IsVisible = FindItems.IsVisible = false;
            DirectorySite.IsVisible = false;
            DirectoryHint.Text = WorkspacesText.CredentialDisconnectPrompt;
            Disconnect.Content = CommonText.Confirm;
            return;
        }

        await RunAsync(async request =>
        {
            if (_stores is { } stores && await stores.DisconnectAsync(request.Owner, store, request.Token) && request.IsCurrent)
            {
                ForgetRegionAccess(store.Source);
                ShowLibrary();
                Message(CommonText.NotConnected);
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialConnectFailed);
            }
        });
    }

    private void FocusDirectory()
    {
        if (DirectoryUnlockRow.IsVisible && DirectoryQuick.Active != QuickUnlockMethod.Off)
        {
            DirectoryQuick.FocusUnlock(DirectoryQuery);
        }
        else if (DirectoryUnlockRow.IsVisible)
        {
            DirectoryPassword.Focus();
        }
        else if (Matches.IsVisible)
        {
            Matches.Focus();
        }
        else if (DirectoryQuery.IsVisible)
        {
            DirectoryQuery.Focus();
        }
        else if (FindSite.IsVisible)
        {
            FindSite.Focus();
        }
    }

    private void OnDirectoryKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            args.Handled = true;
            OnLookup(FindItems, args);
        }
    }

    private async void OnLookup(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (DirectoryStore.SelectedItem is not CredentialStoreRow { Store: { Provider: { } provider } store } row
            || _stores is null || !IsSearchable(row))
        {
            return;
        }

        if (provider == CredentialFieldProvider.Bitwarden && store.Source.Length == 0)
        {
            StartEnrollment(store, request);
            return;
        }

        var site = ReferenceEquals(sender, FindSite);
        var query = site && request.Destination is { Profile: null } target ? target.Authority : DirectoryQuery.Text?.Trim() ?? string.Empty;
        var browse = !site && provider == CredentialFieldProvider.Bitwarden && query.Length == 0;

        if (query.Length == 0 && site)
        {
            Message(WorkspacesText.CredentialSearchHint);
            return;
        }

        Matches.ItemsSource = null;
        Matches.IsVisible = FoundHint.IsVisible = false;
        using var password = provider == CredentialFieldProvider.KeePassXc
            ? AccessFor(store)?.Clone() ?? TakeSecret(DirectoryPassword) : null;
        var search = new CredentialSearch(provider, store.Source, query, ByUrl: site) { Browse = browse };
        using var result = provider == CredentialFieldProvider.Bitwarden
            ? await UnlockBitwardenAsync(request, store, search, DirectoryQuick, DirectoryPassword)
            : await _stores.DiscoverAsync(request.Owner, store, search, password, null, null, request.Token);
        if (result is null || !request.IsCurrent)
        {
            return;
        }

        if (result.Status != CredentialDiscoveryStatus.Success)
        {
            ForgetAccess(store);
            ConfigureDirectory(row);
            if (result.Status == CredentialDiscoveryStatus.SignInRequired && provider == CredentialFieldProvider.Bitwarden)
            {
                StartEnrollment(store, request);
                return;
            }
            Message(DiscoveryError(result.Status));
            return;
        }

        RememberAccess(store, result.Session, password);
        if (site)
        {
            CaptureSite(store, request, result);
        }
        DirectoryQuick.Reset();
        DirectoryUnlockRow.IsVisible = false;
        if (browse)
        {
            _manage = true;
            _listedStore = store;
            _vaultLogins = result.Entries;
            ChangeFilter(row, false);
            return;
        }
        ShowMatches(result.Entries);
    });

    private void ShowMatches(IReadOnlyList<CredentialCandidate> results)
    {
        var matches = results.Select(entry => new CredentialMatch(entry)).ToArray();
        Matches.ItemsSource = matches;
        Matches.IsVisible = matches.Length > 0;
        FoundHint.IsVisible = true;
        FoundHint.Text = matches.Length == 0 ? FilesText.NoMatchingItems : WorkspacesText.CredentialEntryCount(matches.Length);
    }

    private void OnMatch(object? sender, SelectionChangedEventArgs args)
    {
        if (!_busy && _request is { IsCurrent: true } request && DirectoryPanel.IsVisible
            && DirectoryStore.SelectedItem is CredentialStoreRow { Store: { } store } source
            && Matches.SelectedItem is CredentialMatch match && IsSearchable(source))
        {
            var item = match.Candidate;
            if (store.Provider == CredentialFieldProvider.KeePassBrowser)
            {
                if (request.Destination is not { Profile: null } target)
                {
                    return;
                }
                item = item with { Origin = target.Authority };
            }

            var destination = request.Destination?.Profile is not null ? request.Destination
                : CredentialDestination.Website(item.Origin) ?? request.Destination;
            var saved = _entries.FirstOrDefault(entry => WorkspaceCredentials.StoreIdFor(entry) == store.Id
                && entry.Registration.Destination == destination && string.Equals(entry.Registration.Entry, item.Entry, StringComparison.Ordinal));
            if (saved is not null)
            {
                if (_manage)
                {
                    ChangeFilter(source, false);
                    SelectEntry(saved.Id);
                }
                else
                {
                    StartReview(saved);
                }
                return;
            }

            if (request.CanUse && item.SiteMatch is { } transient && transient.Registration.Destination == request.Destination)
            {
                _returnToViewer = _manage;
                _manage = false;
                StartReview(transient);
                return;
            }

            OpenEditor(null, source, item);
        }
    }
}
