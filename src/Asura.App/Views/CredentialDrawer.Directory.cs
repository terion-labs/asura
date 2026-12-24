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
    public string Caption => string.Join(" · ", new[] { Candidate.Username, Candidate.Origin.Length == 0 ? string.Empty : CredentialDrawer.SiteName(Candidate.Origin) }
        .Where(value => value.Length != 0).DefaultIfEmpty(Candidate.Entry));
    public override string ToString() => Label;
}

public sealed partial class CredentialDrawer
{
    private CredentialCandidate? _candidate;
    private CredentialFieldProvider? _missing;
    private readonly Dictionary<CredentialStore, SecretMaterial> _access = [];
    private readonly HashSet<CredentialStore> _delegated = [];

    private void ClearDirectory()
    {
        ClearChallenge();
        _candidate = null;
        _enrolling = null;
        _enrollFor = null;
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

    // KeePassXC is one product with two ways in. The name in a sentence is the product's.
    private static string ManagerName(CredentialFieldProvider? provider) =>
        provider is CredentialFieldProvider.KeePassXc or CredentialFieldProvider.KeePassBrowser ? WorkspacesText.CredentialKeePass : ProviderName(provider);

    private static string MissingTool(CredentialFieldProvider? provider) => provider switch
    {
        // Asura runs only a tool it finds in a fixed place, so the message names one.
        CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialToolFolder(OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ProviderName(provider))
            : OperatingSystem.IsMacOS() ? "~/Library/Application Support/Asura/Tools" : "/usr/local/bin"),
        CredentialFieldProvider.KeePassBrowser => WorkspacesText.CredentialProxyMissing,
        _ => WorkspacesText.CredentialToolFor(ManagerName(provider)),
    };

    // A provider reports only these states. Say no more than the state proves.
    private string DiscoveryError(CredentialDiscoveryStatus status, CredentialFieldProvider? provider)
    {
        if (status == CredentialDiscoveryStatus.MissingTool)
        {
            ShowTool(provider);
        }

        return Explain(status, provider);
    }

    /// <summary>Offers the setup page wherever a missing tool stops the person, not only while connecting.</summary>
    private void ShowTool(CredentialFieldProvider? provider)
    {
        _missing = provider;
        ToolRow.IsVisible = provider is not null && !StoreEditor.IsVisible;
        ToolName.Text = provider is null ? string.Empty : ManagerName(provider);
    }

    private string Explain(CredentialDiscoveryStatus status, CredentialFieldProvider? provider) => (status, provider) switch
    {
        (CredentialDiscoveryStatus.MissingTool, _) => MissingTool(provider),
        (CredentialDiscoveryStatus.CodeRequired, _) => WorkspacesText.CredentialVerificationHint,
        (CredentialDiscoveryStatus.UnlockFailed, _) when _usedQuick => WorkspacesText.CredentialStillLocked,
        (CredentialDiscoveryStatus.UnlockFailed, CredentialFieldProvider.KeePassXc) => WorkspacesText.CredentialPassphraseRefused,
        (CredentialDiscoveryStatus.UnlockFailed, CredentialFieldProvider.KeePassBrowser) => WorkspacesText.CredentialAppLocked,
        (CredentialDiscoveryStatus.UnlockFailed, _) => WorkspacesText.CredentialMasterRefused,
        (CredentialDiscoveryStatus.AccountChanged, CredentialFieldProvider.KeePassBrowser) => WorkspacesText.CredentialPairingFailed,
        (CredentialDiscoveryStatus.AccountChanged, _) => WorkspacesText.CredentialBitwardenChanged,
        (CredentialDiscoveryStatus.SignInRequired, CredentialFieldProvider.OnePassword) => WorkspacesText.CredentialOnePasswordClosed,
        _ => WorkspacesText.CredentialNoAnswer(ManagerName(provider)),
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
        SetTitle(WorkspacesText.CredentialFindTitle);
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
        var site = _request?.Destination is { Profile: null } target ? target.Authority : null;
        DirectoryQuery.Clear();
        DirectoryPassword.Clear();
        Matches.ItemsSource = null;
        Matches.IsVisible = FoundHint.IsVisible = false;
        DirectoryUnlockRow.IsVisible = !connect && AccessFor(row.Store) is null
            && provider is CredentialFieldProvider.Bitwarden or CredentialFieldProvider.KeePassXc;
        DirectoryQuick.Reset();
        DirectoryQuick.Configure(DirectoryUnlockRow.IsVisible && row.Bitwarden ? _stores : null, _request?.Owner,
            row.Store, DirectoryPassword, DirectoryPasswordRow);
        Prompt(DirectoryPassword, DirectoryPasswordRow, provider == CredentialFieldProvider.Bitwarden
            ? WorkspacesText.CredentialMasterPassword : WorkspacesText.CredentialPassphrase);
        DirectoryQuery.IsVisible = !browser && !connect;
        FindItems.IsVisible = !browser;
        Emphasize(FindSite, browser);
        FindItems.Content = connect ? WorkspacesText.CredentialSignIn : CommonText.Search;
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

    private void AskSignOut(Control asker, CredentialStore store) =>
        Ask(asker, WorkspacesText.CredentialSignOutQuestion, WorkspacesText.CredentialSignOutAction, () => _ = RunAsync(async request =>
        {
            Wait(NameOf(store));
            if (_stores is { } stores && await stores.DisconnectAsync(request.Owner, store, Work) && request.IsCurrent)
            {
                ForgetRegionAccess(store.Source);
                ShowLibrary();
                if (!_unlocking)
                {
                    Message(WorkspacesText.CredentialSignOutDone);
                }
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialSignOutFailed);
            }
        }));

    private void FocusDirectory()
    {
        if (DirectoryUnlockRow.IsVisible && DirectoryQuick.Active != QuickUnlockMethod.Off)
        {
            DirectoryQuick.FocusUnlock(DirectoryQuery, _navigation);
        }
        else if (DirectoryUnlockRow.IsVisible)
        {
            DirectoryPassword.Focus(_navigation);
        }
        else if (Matches.IsVisible)
        {
            FocusRow(Matches);
        }
        else if (DirectoryQuery.IsVisible)
        {
            DirectoryQuery.Focus(_navigation);
        }
        else if (FindSite.IsVisible)
        {
            FindSite.Focus(_navigation);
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
            Message(WorkspacesText.CredentialOpenSite);
            return;
        }

        if (provider == CredentialFieldProvider.KeePassXc && AccessFor(store) is null && string.IsNullOrEmpty(DirectoryPassword.Text))
        {
            Refuse(DirectoryPassword, WorkspacesText.CredentialNeedPassphrase);
            return;
        }

        Matches.ItemsSource = null;
        Matches.IsVisible = FoundHint.IsVisible = false;
        Wait(NameOf(store));
        _usedQuick = false;
        using var password = provider == CredentialFieldProvider.KeePassXc
            ? AccessFor(store)?.Clone() ?? TakeSecret(DirectoryPassword) : null;
        var search = new CredentialSearch(provider, store.Source, query, ByUrl: site) { Browse = browse };
        using var result = provider == CredentialFieldProvider.Bitwarden
            ? await UnlockBitwardenAsync(request, store, search, DirectoryQuick, DirectoryPassword)
            : await _stores.DiscoverAsync(request.Owner, store, search, password, null, null, Work);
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
            Message(DiscoveryError(result.Status, provider));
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
        FoundHint.Text = matches.Length == 0 ? WorkspacesText.CredentialNoResults : WorkspacesText.CredentialEntryCount(matches.Length);
    }

    private void OnMatchTapped(object? sender, TappedEventArgs args)
    {
        if (RowAt(args.Source) is CredentialMatch match)
        {
            OpenMatch(match);
        }
    }

    private void OpenMatch(CredentialMatch match)
    {
        var found = new Found((DirectoryStore.SelectedItem as CredentialStoreRow)!, DirectoryQuery.Text ?? string.Empty,
            [.. Matches.Items.OfType<CredentialMatch>().Select(item => item.Candidate)], _manage);
        if (!_busy && _request is { IsCurrent: true } request && DirectoryPanel.IsVisible
            && DirectoryStore.SelectedItem is CredentialStoreRow { Store: { } store } source && IsSearchable(source))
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
                    SelectEntry(saved);
                }
                else
                {
                    StartReview(saved);
                    _found = found;
                }
                return;
            }

            if (request.CanUse && item.SiteMatch is { } transient && transient.Registration.Destination == request.Destination)
            {
                _returnToViewer = _manage;
                _manage = false;
                StartReview(transient);
                _found = found;
                return;
            }

            if (request is { CanUse: true, Destination: { Profile: null } page } && string.Equals(page.Authority, item.Origin, StringComparison.Ordinal)
                && store.Provider is CredentialFieldProvider.Bitwarden or CredentialFieldProvider.OnePassword)
            {
                // It belongs to the open page, so using it comes before keeping it.
                ReviewSiteLogin(store, item, found);
                return;
            }

            OpenEditor(null, source, item);
            _found = found;
        }
    }
}
