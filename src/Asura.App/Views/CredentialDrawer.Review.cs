using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FluentIcons.Common;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private sealed record FieldChoice(CredentialFieldKind Kind, string Name)
    {
        public override string ToString() => Name;
    }

    private void OnManual(object? sender, RoutedEventArgs args) => StartReview(null);

    private void OnPasskey(object? sender, RoutedEventArgs args) => StartReview(null, passkey: true);

    private void StartReview(WorkspaceCredential? entry, bool passkey = false)
    {
        if (_request is not { IsCurrent: true } request)
        {
            return;
        }

        ClearDetail();
        _selected = entry;
        _passkey = passkey;
        Review.IsVisible = true;
        ArrangePanes();
        var item = entry?.Registration;
        var match = request.CanUse && (item is null || item.Destination == request.Destination);
        var source = entry is null ? null : StoreFor(entry);
        var db = request.Destination?.Profile is not null;
        var inspecting = item is not null && (_manage || !match);
        var link = entry is null ? null : LinkFor(entry);
        var stale = link is { IsCurrent: false };
        DetailTitle.IsVisible = inspecting;
        ReviewTarget.IsVisible = !inspecting;
        ReviewTile.Symbol = db ? Symbol.Database : Symbol.Globe;
        ReviewPanel.Text = PanelTitle.Text;
        ReviewSite.Text = request.Destination is { } destination ? Describe(destination) : string.Empty;
        ReviewLabel.Text = item?.Label ?? (passkey ? WorkspacesText.CredentialPasskey : WorkspacesText.CredentialManual);
        LoginBlock.IsVisible = item is not null;
        KeepLink.IsVisible = entry is not null && _stores?.IsSiteMatch(entry) == true;
        Maintenance.IsVisible = KeepLink.IsVisible || inspecting || item is { Username.Length: 0, Destination.Profile: null };
        AccountRow.BorderThickness = inspecting ? default : new Avalonia.Thickness(0, 1, 0, 0);
        LoginHeading.IsVisible = MaskedRow.IsVisible = Usage.IsVisible = inspecting;
        SummaryRow.IsVisible = !inspecting;
        Favorite.IsVisible = LockSource.IsVisible = _wide && item is not null;
        Edit.IsVisible = Remove.IsVisible = inspecting;
        Remove.Content = CommonText.Delete;
        Star.IsVisible = item?.Favorite != true;
        Starred.IsVisible = !Star.IsVisible;
        ReviewNotes.Text = item?.Notes;
        NotesSection.IsVisible = inspecting && !string.IsNullOrEmpty(item?.Notes);
        if (entry is not null && item is not null)
        {
            var web = item.Destination.Profile is null;
            var sourceName = source?.Name ?? ProviderName(item.Provider);
            var scopeName = ScopeName(entry.Owner);
            Breadcrumb.Text = sourceName + "   /   " + (FolderFor(entry) ?? scopeName);
            EntryTile.Symbol = UsedTile.Symbol = web ? Symbol.Globe : Symbol.Database;
            ReviewDetails.Text = string.Join(" · ", ProviderName(item.Provider),
                item.Provider == CredentialFieldProvider.KeePassXc ? FilesText.PrivilegeReadOnly : scopeName);
            var username = item.Destination.Username ?? item.Username;
            Account.Text = username.Length == 0 ? WorkspacesText.CredentialNoAccount : username;
            AddUsername.IsVisible = web && username.Length == 0;
            SummaryLabel.Text = item.Label;
            Masked.Text = new string('•', 8);
            SavedStore.Text = inspecting ? sourceName : sourceName + " · " + scopeName;
            OtpStatusRow.IsVisible = inspecting && item.HasOneTimeCode;
            OtpStatus.Text = CommonText.Yes;
            ReviewSource.Text = item.Provider == CredentialFieldProvider.KeePassXc
                ? item.Source + Environment.NewLine + item.Entry : string.Empty;
            PreviewUse.IsVisible = match && !stale;
            Unlink.IsVisible = link is not null;
            Link.IsVisible = inspecting && !web && link is null && CandidateFor(entry) is not null;
            SiteTitle.Text = web ? ShellText.MainBrowserTitle : link?.Name ?? WorkspacesText.CredentialNoLink;
            Site.Text = Describe(item.Destination);
            UsageNote.Text = web ? username.Length == 0 ? WorkspacesText.CredentialMissingHint : WorkspacesText.CredentialSiteHint
                : stale ? WorkspacesText.CredentialFailed : WorkspacesText.CredentialLinkHint;
        }

        ReviewSource.IsVisible = item?.Provider == CredentialFieldProvider.KeePassXc;
        Heading.Text = inspecting ? WorkspacesText.EditorCredentialsHeading : item is null ? ReviewLabel.Text
            : db ? WorkspacesText.CredentialDatabase : WorkspacesText.CredentialLoginReview;
        var installed = item?.Provider is not { } provider || (IsBitwardenLogin(item)
            ? _stores?.IsInstalled(provider) == true : _stores?.IsAvailable(provider) == true);
        ReviewHint.Text = passkey ? WorkspacesText.CredentialPasskeyNote
            : !installed ? WorkspacesText.CredentialUnavailableManager
            : stale ? WorkspacesText.CredentialFailed : inspecting ? string.Empty : db ? WorkspacesText.CredentialDatabaseHint
            : item is null ? WorkspacesText.CredentialManualHint : WorkspacesText.CredentialFormHint;
        ReviewHint.IsVisible = !string.IsNullOrEmpty(ReviewHint.Text);
        Handoff.IsVisible = UnlockRow.IsVisible = ManualAccountRow.IsVisible = Field.IsVisible = false;
        Approval.IsVisible = Use.IsVisible = passkey;
        Use.Content = CommonText.Open;
        if (!inspecting && match && !stale && !passkey && installed)
        {
            var choices = new List<FieldChoice>();
            if (db || _actions?.Password != false)
            {
                choices.Add(new(CredentialFieldKind.Password, CommonText.Password));
            }

            if (!db && _actions?.OneTimeCode != false && (item is null || item.Provider.HasValue || item.HasOneTimeCode))
            {
                choices.Add(new(CredentialFieldKind.OneTimeCode, WorkspacesText.CredentialCode));
            }

            if (!db && _actions is { Username: true, Password: false } && (item is null || item.Username.Length > 0))
            {
                choices.Add(new(CredentialFieldKind.Username, CommonText.Username));
            }

            if (choices.Count == 0)
            {
                ReviewHint.Text = _actions is { Username: true, Password: false }
                    ? CommonText.Edit + " · " + CommonText.Username
                    : _actions is { OneTimeCode: true } ? CommonText.Edit + " · " + WorkspacesText.CredentialCode
                    : WorkspacesText.CredentialNoForm;
                ReviewHint.IsVisible = true;
                Maintenance.IsVisible = item is not null;
                Edit.IsVisible = item is not null && !KeepLink.IsVisible;
            }
            else
            {
                Field.ItemsSource = choices;
                Field.IsVisible = choices.Count > 1;
                Field.SelectedIndex = 0;
                Approval.IsVisible = Use.IsVisible = true;
                UpdateField();
            }
        }

        if (!_wide)
        {
            FocusReview();
        }
    }

    private void FocusReview()
    {
        if (_wide)
        {
            return;
        }

        if (ManualAccountRow.IsVisible)
        {
            ManualAccount.Focus();
        }
        else if (UnlockRow.IsVisible && ReviewQuick.Active != QuickUnlockMethod.Off)
        {
            ReviewQuick.FocusUnlock(Use);
        }
        else if (UnlockRow.IsVisible)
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
        else if (Edit.IsVisible)
        {
            Edit.Focus();
        }
        else
        {
            Back.Focus();
        }
    }

    private void OnField(object? sender, SelectionChangedEventArgs args)
    {
        if (Review.IsVisible && _request is not null)
        {
            UpdateField();
        }
    }

    private static bool IsBitwardenLogin(CredentialRegistration? item) =>
        item?.Provider == CredentialFieldProvider.Bitwarden && BitwardenAccount.TryParse(item.Source, out _, out _);

    private void UpdateField()
    {
        if (Field.SelectedItem is not FieldChoice choice)
        {
            return;
        }

        var manager = _selected?.Registration.Provider;
        var database = _request?.Destination?.Profile is not null;
        var username = choice.Kind == CredentialFieldKind.Username;
        var pinned = IsBitwardenLogin(_selected?.Registration);
        Handoff.IsVisible = !username && manager == CredentialFieldProvider.Bitwarden && !pinned;
        ManualAccountRow.IsVisible = _selected is null && !database && choice.Kind != CredentialFieldKind.OneTimeCode
            && (username || _actions?.Username != false);
        UnlockRow.IsVisible = !username && (_selected is null || Handoff.IsVisible ||
            (pinned || manager == CredentialFieldProvider.KeePassXc) && AccessFor(StoreFor(_selected)?.Store) is null);
        Unlock.Clear();
        ReviewQuick.Reset();
        if (pinned && UnlockRow.IsVisible && _selected is not null && StoreFor(_selected)?.Store is { } store)
        {
            ReviewQuick.Configure(_stores, _request?.Owner, store, Unlock, UnlockLabel);
        }
        Prompt(Unlock, UnlockLabel, manager == CredentialFieldProvider.KeePassXc
            ? ConnectionsText.CredentialKindPassphrase : pinned ? WorkspacesText.CredentialMasterPassword : choice.Name);
        _countdown.Stop();
        TimeLeft.IsVisible = choice.Kind == CredentialFieldKind.OneTimeCode && _selected?.Registration.HasOneTimeCode == true;
        if (TimeLeft.IsVisible)
        {
            UpdateCountdown();
            _countdown.Start();
        }

        if (!database && _selected is not null)
        {
            Heading.Text = choice.Kind == CredentialFieldKind.OneTimeCode ? WorkspacesText.CredentialOtpReview : WorkspacesText.CredentialLoginReview;
        }

        Use.Content = database ? ConnectionsText.TestButton : choice.Kind switch
        {
            CredentialFieldKind.Username => WorkspacesText.CredentialFillUsername,
            CredentialFieldKind.OneTimeCode => WorkspacesText.CredentialFillCode,
            _ => WorkspacesText.CredentialFill,
        };
    }

    private void UpdateCountdown()
    {
        var remaining = 30 - TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() % 30;
        TimeLeft.Text = WorkspacesText.CredentialCodeTime(remaining.ToString(System.Globalization.CultureInfo.CurrentCulture));
    }

    private async void OnOpenItem(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_stores is null || _selected is not { } entry || entry.Registration.Destination != request.Destination
            || await _stores.BitwardenLinkAsync(request.Owner, entry, request.Token) is not { } link
            || !request.IsCurrent || !await PlatformLauncher.OpenAsync(link, TopLevel.GetTopLevel(this)))
        {
            if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialFailed);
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
                Message(CommonText.Unavailable);
            }

            return;
        }

        if (!Use.IsVisible || Field.SelectedItem is not FieldChoice choice)
        {
            return;
        }

        var onlyUsername = _selected is null && choice.Kind == CredentialFieldKind.Username;
        var account = ManualAccountRow.IsVisible && !onlyUsername ? ManualAccount.Text?.Trim() : null;
        var pinned = IsBitwardenLogin(_selected?.Registration);
        using var input = pinned ? null : TakeSecret(onlyUsername ? ManualAccount : Unlock);
        if (!pinned && (onlyUsername || UnlockRow.IsVisible) && input is null)
        {
            Message(ConnectionsText.CredentialDraftIncomplete);
            return;
        }

        var selected = _selected;
        var store = selected is null ? null : StoreFor(selected)?.Store;
        if (pinned && choice.Kind != CredentialFieldKind.Username && AccessFor(store) is null)
        {
            if (store is null || _stores is null)
            {
                Message(WorkspacesText.CredentialUnlockFailed);
                return;
            }

            using var result = await UnlockBitwardenAsync(request, store,
                new(CredentialFieldProvider.Bitwarden, store.Source, string.Empty), ReviewQuick, Unlock);
            if (result is null || !request.IsCurrent)
            {
                return;
            }

            if (result.Status == CredentialDiscoveryStatus.SignInRequired)
            {
                StartEnrollment(store, request);
                return;
            }
            if (result.Status != CredentialDiscoveryStatus.Success || result.Session is null)
            {
                UpdateField();
                Message(DiscoveryError(result.Status));
                return;
            }

            RememberAccess(store, result.Session, null);
            UnlockRow.IsVisible = false;
        }

        using var access = choice.Kind != CredentialFieldKind.Username && (pinned || store?.Provider == CredentialFieldProvider.KeePassXc)
            ? AccessFor(store)?.Clone() : null;
        var success = await request.DispatchAsync(selected, choice.Kind, pinned ? access : access ?? input, account);
        if (request.IsCurrent)
        {
            if (success && request.Destination?.Profile is null)
            {
                Dismiss();
            }
            else if (success)
            {
                ShowLibrary();
                Message(ConnectionsText.TestPassedStatus);
            }
            else
            {
                Message(request.FormUnavailable ? WorkspacesText.CredentialNoForm : WorkspacesText.CredentialFailed);
            }
        }
    });

    private async void OnFavorite(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_selected is not { } entry || _stores is null)
        {
            return;
        }

        var updated = entry.Registration with { Favorite = !entry.Registration.Favorite };
        if (await _stores.UpdateAsync(request.Owner, entry, updated, null, null, false, request.Token) && request.IsCurrent)
        {
            await RefreshAsync(request);
            if (request.IsCurrent)
            {
                if ((!_favorites || updated.Favorite) && _entries.FirstOrDefault(item => item.Id == entry.Id) is { } saved)
                {
                    SelectEntry(saved.Id);
                }
                else
                {
                    ShowLibrary();
                }
            }
        }
        else if (request.IsCurrent)
        {
            Message(WorkspacesText.CredentialFailed);
        }
    });

    private async void OnRemove(object? sender, RoutedEventArgs args)
    {
        if (!_confirmRemoval)
        {
            _confirmRemoval = true;
            Unlock.Clear();
            Handoff.IsVisible = Approval.IsVisible = Use.IsVisible = UnlockRow.IsVisible = Field.IsVisible = false;
            Favorite.IsVisible = Edit.IsVisible = AddUsername.IsVisible = Link.IsVisible = Usage.IsVisible = false;
            TimeLeft.IsVisible = false;
            _countdown.Stop();
            Remove.Content = CommonText.Confirm;
            Message(WorkspacesText.CredentialDeletePrompt);
            return;
        }

        await RunAsync(async request =>
        {
            if (_stores is not null && _selected is { } item
                && await _stores.RemoveAsync(request.Owner, item, request.Token) && request.IsCurrent)
            {
                await RefreshAsync(request);
                if (request.IsCurrent)
                {
                    ShowLibrary();
                }
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialFailed);
            }
        });
    }
}
