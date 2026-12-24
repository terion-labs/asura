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
            ? ListScroll.Bounds.Height : double.PositiveInfinity;
    }

    private void SetVaultControls(CredentialStoreRow? listed)
    {
        var selected = VaultToOpen;
        var visible = selected is not null && _manage;
        var loaded = visible && selected == listed;
        VaultPrompt.IsVisible = visible && !loaded;
        VaultActions.IsVisible = visible;
        DisableTouch.IsVisible = visible && selected?.Store is { } store && _stores?.SupportsPersistentBiometrics == true
            && MethodFor(store) == QuickUnlockMethod.Biometric;
        SourceNote.IsVisible = !visible;
        RefreshVault.IsVisible = loaded;
        QuickAdd.IsVisible = !visible;
        VaultKeyRow.IsVisible = AccessFor(selected?.Store) is null;
        VaultQuick.Configure(VaultPrompt.IsVisible && VaultKeyRow.IsVisible ? _stores : null, _request?.Owner,
            selected?.Store, VaultPassword, VaultPasswordLabel, separateActions: true);
        VaultSensor.IsVisible = VaultQuick.Active == QuickUnlockMethod.Biometric;
        VaultFallback.IsVisible = VaultQuick.Active != QuickUnlockMethod.Off;
        VaultAction.Text = VaultSensor.IsVisible ? VaultQuick.BiometricLabel
            : VaultKeyRow.IsVisible ? WorkspacesText.CredentialUnlock : CommonText.Continue;
        if (!VaultPrompt.IsVisible)
        {
            VaultPassword.Clear();
        }
        SizeVaultList();
    }

    private async void OnDisableTouch(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_stores is not { } stores || VaultToOpen?.Store is not { } store)
        {
            return;
        }
        var disabled = await stores.DisableBiometricUnlockAsync(request.Owner, store, request.Token);
        if (request.IsCurrent)
        {
            SetVaultControls(ListedVault);
            Message(disabled ? CommonText.Saved : WorkspacesText.CredentialQuickSaveFailed);
        }
    });

    private void OnVaultFallback(object? sender, RoutedEventArgs args)
    {
        VaultQuick.UseMasterPassword();
        SetVaultControls(ListedVault);
        Message(string.Empty);
    }

    private void OnVaultDisconnect(object? sender, RoutedEventArgs args)
    {
        if (VaultToOpen is { } row)
        {
            ShowDirectory(row);
            OnDisconnect(sender, args);
        }
    }

    private void OnVaultKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            args.Handled = true;
            OnBrowseVault(sender, args);
        }
    }

    private async void OnBrowseVault(object? sender, RoutedEventArgs args)
    {
        if (VaultToOpen?.Store is { } store)
        {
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

        Message(CommonText.LoadingEllipsis);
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
                Message(DiscoveryError(result.Status));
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
        LockSource.IsVisible = _wide;
        Breadcrumb.Text = source.Name + "   /   " + source.Scope;
        DetailTitle.IsVisible = LoginHeading.IsVisible = LoginBlock.IsVisible = true;
        ReviewLabel.Text = login.Label;
        ReviewDetails.Text = WorkspacesText.CredentialBitwarden + " · " + source.Scope;
        EntryTile.Symbol = Symbol.Globe;
        AccountRow.BorderThickness = default;
        Account.Text = login.Username.Length == 0 ? WorkspacesText.CredentialNoAccount : login.Username;
        MaskedRow.IsVisible = login.HasPassword;
        Masked.Text = new string('•', 8);
        SavedStore.Text = source.Name;
        VaultWebsiteRow.IsVisible = login.Origin.Length > 0;
        VaultWebsite.Text = login.Origin;
        OtpStatusRow.IsVisible = login.HasCode;
        OtpStatus.Text = CommonText.Yes;
        SummaryRow.IsVisible = Approval.IsVisible = Maintenance.IsVisible = ReviewTarget.IsVisible = false;
        Usage.IsVisible = NotesSection.IsVisible = ReviewSource.IsVisible = ReviewHint.IsVisible = false;
        Handoff.IsVisible = Field.IsVisible = ManualAccountRow.IsVisible = UnlockRow.IsVisible = false;
        VaultLoginActions.IsVisible = true;
        ReviewVaultLogin.IsVisible = _request is { CanUse: true, Destination: { Profile: null } destination }
            && string.Equals(destination.Authority, login.Origin, StringComparison.Ordinal);
        if (!_wide)
        {
            LinkVaultLogin.Focus();
        }
    }

    private void OnLinkVaultLogin(object? sender, RoutedEventArgs args)
    {
        if (_previewLogin is { } login && ListedVault is { } source)
        {
            OpenEditor(null, source, login);
        }
    }

    private async void OnReviewVaultLogin(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_previewLogin is not { } login || ListedVault?.Store is not { } store || _stores is null
            || !request.CanUse || request.Destination is not { Profile: null } target
            || !string.Equals(login.Origin, target.Authority, StringComparison.Ordinal))
        {
            return;
        }

        // A general listing grants no field access. Ask the provider to
        // match the exact active site again before offering a temporary fill.
        using var session = AccessFor(store)?.Clone();
        using var result = await _stores.DiscoverAsync(request.Owner, store,
            new(CredentialFieldProvider.Bitwarden, store.Source, target.Authority, ByUrl: true),
            null, null, session, request.Token);
        if (!request.IsCurrent)
        {
            return;
        }
        var entry = result.Entries.FirstOrDefault(item => string.Equals(item.Entry, login.Entry, StringComparison.Ordinal))?.SiteMatch;
        if (entry is null || entry.Registration.Destination != target)
        {
            Message(WorkspacesText.CredentialNoMatches);
            return;
        }

        _returnToViewer = true;
        _manage = false;
        StartReview(entry);
    });
}
