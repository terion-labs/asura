using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    // These capabilities are issued for one request. Never promote a general
    // vault listing or a title match into a fillable site suggestion.
    private readonly Dictionary<CredentialStore, CredentialCandidate[]> _siteLogins = [];
    private readonly HashSet<string> _signedOut = new(StringComparer.Ordinal);
    private IEnumerable<CredentialPickerSource> Cards => SourceCards.Children.OfType<CredentialPickerSource>();

    private bool IsOpen(CredentialStore store) => AccessFor(store) is not null
        || _delegated.Contains(store) && _stores?.IsStoreLocked(store.Id) == false;

    private static string? PickerOrigin(CredentialPanelRequest request) =>
        request is { CanUse: true, Destination.Profile: null } ? request.Destination?.Authority : null;

    private IEnumerable<WorkspaceCredential> PickerEntries()
    {
        if (_manage || _request is not { IsCurrent: true, Destination: { Profile: null } destination })
        {
            return _entries;
        }

        var saved = _entries.Where(entry => entry.Registration.Destination == destination)
            .Select(entry => (WorkspaceCredentials.StoreIdFor(entry), entry.Registration.Entry)).ToHashSet();
        return _entries.Concat(_siteLogins.Where(pair => IsOpen(pair.Key)).SelectMany(pair => pair.Value)
            .Select(candidate => candidate.SiteMatch).OfType<WorkspaceCredential>()
            .Where(item => item.Registration.Destination == destination
                && saved.Add((WorkspaceCredentials.StoreIdFor(item), item.Registration.Entry))));
    }

    private void CaptureSite(CredentialStore store, CredentialPanelRequest request, CredentialDiscovery result)
    {
        if (PickerOrigin(request) is not null && result.Status == CredentialDiscoveryStatus.Success)
        {
            _siteLogins[store] = [.. result.Entries.Where(candidate =>
                candidate.SiteMatch is { } entry && entry.Registration.Destination == request.Destination)
                .DistinctBy(candidate => candidate.Entry, StringComparer.Ordinal)];
        }
    }

    private void CollapsePickerForms()
    {
        foreach (var card in Cards)
        {
            card.Reset();
        }
    }

    private void ClearPickerSources()
    {
        CollapsePickerForms();
        SourceCards.Children.Clear();
        PickerSources.IsVisible = UnlockTogether.IsVisible = false;
    }

    private void BuildPickerSources()
    {
        ClearPickerSources();
        foreach (var store in _access.Keys.Concat(_delegated).Where(store => !_sources.Any(row => row.Store == store && !row.Locked)).ToArray())
        {
            ForgetAccess(store);
        }
        foreach (var row in _sources.Where(row => !row.Local && row.Store is { Source.Length: > 0 }))
        {
            var card = new CredentialPickerSource();
            card.Configure(row, ProviderName(row.Store?.Provider));
            card.Requested += OnPickerSource;
            card.Canceled += (_, _) => RenderPickerSources();
            SourceCards.Children.Add(card);
        }
    }

    private void FocusPickerAction()
    {
        if (UnlockTogether.IsVisible)
        {
            UnlockTogether.Focus();
        }
        else
        {
            Cards.FirstOrDefault()?.FocusAction();
        }
    }

    private QuickUnlockMethod MethodFor(CredentialStore store) =>
        _stores?.QuickMethod(_request?.Owner, store) ?? QuickUnlockMethod.Off;

    private void RenderPickerSources()
    {
        PickerSources.IsVisible = !_manage && _stores?.IsLocked == false && SourceCards.Children.Count > 0;
        if (!PickerSources.IsVisible || _stores is null)
        {
            return;
        }

        var count = 0;
        string? availableSensor = null;
        foreach (var card in Cards)
        {
            var store = card.Store;
            var open = IsOpen(store);
            var managed = !open && !_stores.IsStoreLocked(store.Id)
                && store.Provider is CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassBrowser;
            var method = open ? QuickUnlockMethod.Off : MethodFor(store);
            var sensor = method == QuickUnlockMethod.Biometric ? availableSensor ??= _stores.BiometricMethod : null;
            if (sensor is not null)
            {
                count++;
            }
            card.ShowState(open, managed, method, sensor, _siteLogins.GetValueOrDefault(store) is { Length: 0 },
                _signedOut.Contains(store.Source), SourceCards.Children.Count == 1);
        }
        UnlockTogether.IsVisible = count > 1 && availableSensor is not null;
        if (UnlockTogether.IsVisible)
        {
            UnlockTogetherLabel.Text = WorkspacesText.CredentialUnlockTogether(availableSensor!);
        }
    }

    private bool NeedsLookup => Cards.Any(card => NeedsLookupFor(card.Store));

    private bool NeedsLookupFor(CredentialStore store) =>
        IsOpen(store) ? store.Provider != CredentialFieldProvider.KeePassXc && !_siteLogins.ContainsKey(store)
            && _request is { } request && PickerOrigin(request) is not null
            : MethodFor(store) == QuickUnlockMethod.KeepUnlocked;

    private async Task LoadOpenStoresAsync(CredentialPanelRequest request)
    {
        foreach (var card in Cards.Where(card => NeedsLookupFor(card.Store)).ToArray())
        {
            if (!request.IsCurrent || _manage)
            {
                return;
            }

            await CheckPickerSourceAsync(request, card);
        }
    }

    private async void OnPickerSource(object? sender, EventArgs args)
    {
        if (sender is CredentialPickerSource card && SourceCards.Children.Contains(card))
        {
            await RunAsync(request => ToggleSourceAsync(request, card));
        }
    }

    private async Task ToggleSourceAsync(CredentialPanelRequest request, CredentialPickerSource card)
    {
        if (_manage || _stores is not { } stores)
        {
            return;
        }
        var store = card.Store;
        if (IsOpen(store))
        {
            await LockSourceAsync(request, stores, store);
            return;
        }

        if (stores.IsStoreLocked(store.Id) && MethodFor(store) != QuickUnlockMethod.Biometric)
        {
            if (!await stores.UnlockStoreAsync(request.Owner, store, request.Token) || !request.IsCurrent)
            {
                card.Report(WorkspacesText.CredentialUnlockFailed);
                return;
            }
            await RefreshAsync(request);
            if (!request.IsCurrent || Cards.FirstOrDefault(item => item.Store == store) is not { } refreshed)
            {
                return;
            }
            card = refreshed;
        }

        if (_signedOut.Contains(store.Source))
        {
            StartEnrollment(store, request);
            return;
        }

        if (!card.Expanded)
        {
            CollapsePickerForms();
            if (store.Provider is CredentialFieldProvider.Bitwarden or CredentialFieldProvider.KeePassXc)
            {
                card.BeginUnlock(stores, request.Owner);
                RenderPickerSources();
                if (card.Options.Active is QuickUnlockMethod.Off or QuickUnlockMethod.Pin)
                {
                    return;
                }
            }
        }
        await CheckPickerSourceAsync(request, card);
    }

    private async Task CheckPickerSourceAsync(CredentialPanelRequest request, CredentialPickerSource card)
    {
        var store = card.Store;
        if (_stores is not { } stores || store.Provider is not { } provider)
        {
            return;
        }
        var site = provider == CredentialFieldProvider.KeePassXc ? null : PickerOrigin(request);
        if (provider == CredentialFieldProvider.KeePassBrowser && site is null)
        {
            card.Report(WorkspacesText.CredentialOpenSite);
            return;
        }

        var search = new CredentialSearch(provider, store.Source, site ?? string.Empty, ByUrl: site is not null);
        Message(string.Empty);
        card.Report(CommonText.LoadingEllipsis);
        using var password = provider == CredentialFieldProvider.KeePassXc ? TakeSecret(card.Secret) : null;
        using var result = provider != CredentialFieldProvider.Bitwarden
            ? await stores.DiscoverAsync(request.Owner, store, search, password, null, null, request.Token)
            : !IsOpen(store) && MethodFor(store) == QuickUnlockMethod.KeepUnlocked
                ? await stores.ResumeBitwardenAsync(request.Owner, store, search, QuickUnlockMethod.KeepUnlocked, null, request.Token)
                : await UnlockBitwardenAsync(request, store, search, card.Options, card.Secret, card.Report);
        if (request.IsCurrent && result is not null)
        {
            ApplyLookup(request, card, result, password);
            await RefreshUnlockedRowsAsync(request);
        }
    }

    private async Task RefreshUnlockedRowsAsync(CredentialPanelRequest request)
    {
        if (_sources.Any(row => row.Locked && row.Store is { } store && IsOpen(store)))
        {
            await RefreshAsync(request);
        }
        else
        {
            RenderRows();
        }
    }

    private void ApplyLookup(CredentialPanelRequest request, CredentialPickerSource card, CredentialDiscovery result,
        SecretMaterial? password = null)
    {
        var store = card.Store;
        if (result.Status == CredentialDiscoveryStatus.Success)
        {
            card.Reset();
            RememberAccess(store, result.Session, password);
            if (store.Provider != CredentialFieldProvider.KeePassXc)
            {
                CaptureSite(store, request, result);
            }
            return;
        }

        ForgetAccess(store);
        if (store.Provider == CredentialFieldProvider.Bitwarden && result.Status == CredentialDiscoveryStatus.SignInRequired)
        {
            card.Reset();
            _signedOut.Add(store.Source);
        }
        else if (card.Expanded && card.Options.Active != MethodFor(store))
        {
            card.Reset();
            card.BeginUnlock(_stores!, request.Owner);
        }
        card.Report(DiscoveryError(result.Status));
    }

    private async void OnUnlockTogether(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_manage || _stores is not { } stores)
        {
            return;
        }
        var targets = Cards.Where(card => !IsOpen(card.Store) && MethodFor(card.Store) == QuickUnlockMethod.Biometric).ToArray();
        CollapsePickerForms();
        RenderPickerSources();
        var results = await stores.UnlockBiometricStoresAsync(request.Owner, [.. targets.Select(card => card.Store)],
            PickerOrigin(request), request.Token);
        try
        {
            if (request.IsCurrent)
            {
                foreach (var card in targets)
                {
                    if (results.TryGetValue(card.Store, out var result))
                    {
                        ApplyLookup(request, card, result);
                    }
                    else
                    {
                        card.Report(WorkspacesText.CredentialUnlockFailed);
                    }
                }
                await RefreshUnlockedRowsAsync(request);
            }
        }
        finally
        {
            foreach (var result in results.Values)
            {
                result.Dispose();
            }
        }
    });
}
