using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FluentIcons.Common;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    // Keep at most one full listing, separate from per-site matches. Null means
    // we haven't read it, whereas an empty list is a successful, empty read.
    private IReadOnlyList<CredentialCandidate>? _vaultLogins;
    private CredentialStore? _listedStore;
    private CredentialCandidate? _previewLogin;

    private CredentialStoreRow? ListedVault => _vaultLogins is not null && AccessFor(_listedStore) is not null
        ? _sources.FirstOrDefault(row => row.Store == _listedStore) : null;

    private CredentialStoreRow? VaultToOpen => _filter is { Bitwarden: true, Locked: false } ? _filter : null;

    private IReadOnlyList<CredentialCandidate> UnlinkedLogins(CredentialStoreRow? vault)
    {
        if (vault?.Store is not { } store || _vaultLogins is null)
        {
            return [];
        }

        var linked = _entries.Where(item => WorkspaceCredentials.StoreIdFor(item) == store.Id)
            .Select(item => item.Registration.Entry).ToHashSet(StringComparer.Ordinal);
        return [.. _vaultLogins.Where(login => !linked.Contains(login.Entry))];
    }

    private void SizeVaultList()
    {
        // ListScroll also hosts the empty state and unlock controls. Give the
        // list a finite viewport so Avalonia recycles rows in a large vault.
        Entries.MaxHeight = _manage && _vaultLogins is not null && ListScroll.Bounds.Height > 0
            ? Math.Max(0, ListScroll.Bounds.Height - ListContent.Margin.Top - ListContent.Margin.Bottom) : double.PositiveInfinity;
    }

    private void SetVaultControls(CredentialStoreRow? listed)
    {
        var selected = VaultToOpen;
        var visible = selected is not null && _manage;
        var loaded = visible && selected == listed;
        _unlocking = visible && !loaded;
        var signedOut = SignedOut(selected?.Store);
        VaultActions.IsVisible = visible && !signedOut;
        SourceNote.IsVisible = !VaultActions.IsVisible;
        RefreshVault.IsVisible = loaded;
        QuickAdd.IsVisible = !visible;
        VaultKeyRow.IsVisible = !signedOut && AccessFor(selected?.Store) is null;
        var name = selected?.Name ?? string.Empty;
        VaultState.Symbol = selected?.Icon ?? Symbol.Shield;
        VaultTitle.Text = signedOut ? WorkspacesText.CredentialManagerSignedOut(name)
            : VaultKeyRow.IsVisible ? WorkspacesText.CredentialManagerLocked(name) : WorkspacesText.CredentialManagerOpen(name);
        VaultPlace.Text = selected is null ? string.Empty
            : string.Equals(name, WorkspacesText.CredentialBitwarden, StringComparison.OrdinalIgnoreCase) ? selected.Scope
            : WorkspacesText.CredentialBitwarden + " · " + selected.Scope;
        VaultHint.IsVisible = VaultKeyRow.IsVisible;
        VaultHint.Text = WorkspacesText.CredentialVaultBrowse;
        VaultQuick.Configure(_unlocking && VaultKeyRow.IsVisible ? _stores : null, _request?.Owner,
            selected?.Store, VaultPassword, VaultPasswordRow, separateActions: true);
        VaultSensor.IsVisible = VaultQuick.Active == QuickUnlockMethod.Biometric;
        VaultFallback.IsVisible = VaultQuick.CanSwitch;
        VaultFallbackText.Text = VaultQuick.SwitchLabel;
        VaultAction.Text = VaultSensor.IsVisible ? VaultQuick.BiometricLabel
            : signedOut ? WorkspacesText.CredentialSignIn : VaultKeyRow.IsVisible ? WorkspacesText.CredentialUnlock : WorkspacesText.CredentialShowLogins;
        PlaceVaultPrompt();
        SizeVaultList();
    }

    private Task DisableTouchAsync() => RunAsync(async request =>
    {
        if (_stores is not { } stores || VaultToOpen?.Store is not { } store)
        {
            return;
        }
        var disabled = await stores.DisableBiometricUnlockAsync(request.Owner, store, request.Token);
        if (request.IsCurrent)
        {
            SetVaultControls(ListedVault);
            Message(disabled ? WorkspacesText.CredentialTouchOff : WorkspacesText.CredentialQuickSaveFailed, Status);
        }
    });

    private void OnVaultFallback(object? sender, RoutedEventArgs args)
    {
        VaultQuick.Switch();
        SetVaultControls(ListedVault);
        Message(string.Empty);
    }

    private bool SignedOut(CredentialStore? store) => store is not null && _signedOut.Contains(store.Source);

    private async void OnBrowseVault(object? sender, RoutedEventArgs args)
    {
        if (VaultToOpen?.Store is { } store)
        {
            if (SignedOut(store) && _request is { IsCurrent: true } current && !_busy)
            {
                StartEnrollment(store, current);
                return;
            }

            var refresh = ReferenceEquals(sender, RefreshVault);
            await RunAsync(request => LoadVaultAsync(request, store, refresh));
        }
    }

    private async Task LoadVaultAsync(CredentialPanelRequest request, CredentialStore store, bool refresh = false)
    {
        if (VaultToOpen?.Store != store)
        {
            return;
        }

        using var result = await UnlockBitwardenAsync(request, store,
            new(CredentialFieldProvider.Bitwarden, store.Source, string.Empty) { Browse = true, Refresh = refresh },
            VaultQuick, VaultPassword);
        if (result is null || !request.IsCurrent || VaultToOpen?.Store != store)
        {
            return;
        }

        if (result.Status != CredentialDiscoveryStatus.Success)
        {
            ForgetAccess(store);
            ShowLibrary();
            if (result.Status == CredentialDiscoveryStatus.SignInRequired)
            {
                StartEnrollment(store, request);
            }
            else
            {
                Message(DiscoveryError(result.Status, store.Provider));
            }
            return;
        }

        RememberAccess(store, result.Session, null);
        _siteLogins.Remove(store);
        _listedStore = store;
        _vaultLogins = result.Entries;
        ShowLibrary();
    }

    private void InspectRow(CredentialListItem row)
    {
        if (row is CredentialRow saved)
        {
            StartReview(saved.Entry);
        }
        else if (row is VaultLoginRow remote && ListedVault is { } source)
        {
            PreviewLogin(source, remote.Login);
        }
    }

    private void PreviewLogin(CredentialStoreRow source, CredentialCandidate login)
    {
        ClearDetail();
        _previewLogin = login;
        Review.IsVisible = true;
        ArrangePanes();
        LockSource.IsVisible = _wide && CanLock(source);
        LinkVaultLogin.Content = AddLabel(source, login);
        Breadcrumb.Text = source.Name + "   /   " + source.Scope;
        DetailTitle.IsVisible = LoginHeading.IsVisible = LoginBlock.IsVisible = true;
        ReviewLabel.Text = login.Label;
        ReviewDetails.Text = WorkspacesText.CredentialBitwarden + " · " + source.Scope;
        EntryTile.Symbol = Symbol.Globe;
        Account.Classes.Set("Muted", login.Username.Length == 0);
        Account.Text = login.Username.Length == 0 ? WorkspacesText.CredentialNoAccount : login.Username;
        MaskedRow.IsVisible = login.HasPassword;
        Masked.Text = new string('•', 8);
        SavedStore.Text = source.Name;
        VaultWebsiteRow.IsVisible = login.Origin.Length > 0;
        VaultWebsite.Text = login.Origin;
        OtpStatusRow.IsVisible = login.HasCode;
        OtpStatus.Text = WorkspacesText.CredentialCodeSet;
        SummaryRow.IsVisible = Approval.IsVisible = Maintenance.IsVisible = ReviewTarget.IsVisible = false;
        Usage.IsVisible = NotesSection.IsVisible = SourceFileRow.IsVisible = SourceEntryRow.IsVisible = ReviewHint.IsVisible = false;
        Handoff.IsVisible = Field.IsVisible = ManualAccountRow.IsVisible = UnlockRow.IsVisible = false;
        VaultLoginActions.IsVisible = true;
        ReviewVaultLogin.IsVisible = _request is { CanUse: true, Destination: { Profile: null } destination }
            && string.Equals(destination.Authority, login.Origin, StringComparison.Ordinal);
        if (!_wide)
        {
            LinkVaultLogin.Focus(_navigation);
        }
    }

    private void OnLinkVaultLogin(object? sender, RoutedEventArgs args)
    {
        if (_previewLogin is { } login && ListedVault is { } source)
        {
            AddLogin(source, login);
        }
    }

    // Adding a login takes a form only when something has to be typed.
    private CredentialRegistration? Complete(CredentialStoreRow source, CredentialCandidate login) =>
        source.Store is { } store && login.Label.Trim() is { Length: > 0 } label && login.Username.Length > 0
            && CredentialDestination.Website(login.Origin) is { } site
            && new CredentialRegistration(label, site, store.Provider, store.Source, login.Entry, store.Id, login.Username) is var item
            && _stores is { CanPersist: true } stores && stores.IsValid(item) ? item : null;

    private string AddLabel(CredentialStoreRow source, CredentialCandidate login) =>
        Complete(source, login) is null ? WorkspacesText.CredentialLinkLogin : WorkspacesText.CredentialAddNow;

    private void AddLogin(CredentialStoreRow source, CredentialCandidate login)
    {
        if (Complete(source, login) is not { } item)
        {
            OpenEditor(null, source, login);
            return;
        }

        _ = RunAsync(async request =>
        {
            var found = _found;
            var returning = _returnToViewer;
            var known = _entries.Select(entry => entry.Id).ToHashSet();
            if (_stores is null || !await _stores.AddAsync(request.Owner, source.Store?.Owner is null, item, null, null, request.Token))
            {
                if (request.IsCurrent)
                {
                    Message(WorkspacesText.CredentialSaveFailed);
                }
                return;
            }

            await RefreshAsync(request);
            if (!request.IsCurrent || _entries.FirstOrDefault(entry => !known.Contains(entry.Id)
                && string.Equals(entry.Registration.Entry, item.Entry, StringComparison.Ordinal)) is not { } saved)
            {
                return;
            }

            if (_manage)
            {
                SelectEntry(saved);
            }
            else
            {
                StartReview(saved);
                _found = found;
                _returnToViewer = returning;
            }
            Message(WorkspacesText.CredentialAdded);
        });
    }

    private void OnReviewVaultLogin(object? sender, RoutedEventArgs args)
    {
        if (_previewLogin is { } login && ListedVault?.Store is { } store)
        {
            ReviewSiteLogin(store, login);
        }
    }

    private void ReviewSiteLogin(CredentialStore store, CredentialCandidate login, Found? found = null) => _ = RunAsync(async request =>
    {
        if (_stores is null || store.Provider is not { } provider || !request.CanUse || request.Destination is not { Profile: null } target
            || !string.Equals(login.Origin, target.Authority, StringComparison.Ordinal))
        {
            return;
        }

        // A general listing grants no field access. Ask the provider to
        // match the exact active site again before offering a temporary fill.
        Wait(NameOf(store));
        using var session = AccessFor(store)?.Clone();
        using var result = await _stores.DiscoverAsync(request.Owner, store,
            new(provider, store.Source, target.Authority, ByUrl: true),
            null, null, session, Work);
        if (!request.IsCurrent)
        {
            return;
        }
        var entry = result.Entries.FirstOrDefault(item => string.Equals(item.Entry, login.Entry, StringComparison.Ordinal))?.SiteMatch;
        if (entry is null || entry.Registration.Destination != target)
        {
            Message(result.Status == CredentialDiscoveryStatus.Success ? WorkspacesText.CredentialNoLongerMatches : DiscoveryError(result.Status, store.Provider));
            return;
        }

        BeginStep(request);
        _returnToViewer = _manage;
        _manage = false;
        StartReview(entry);
        _found = found;
    });
}
