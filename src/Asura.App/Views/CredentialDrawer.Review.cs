using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FluentIcons.Common;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private sealed record FieldChoice(CredentialFieldKind Kind, string Name)
    {
        public override string ToString() => Name;
    }

    // A press this soon after a fill was aimed at that fill, not at what took its place.
    private static readonly TimeSpan ApprovalPause = TimeSpan.FromMilliseconds(600);

    private long? _filledAt;
    private Control? _focusNext;

    private bool Settling => _filledAt is { } filled && Time.GetElapsedTime(filled) < ApprovalPause;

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
        ReviewLabel.Text = item?.Label ?? (passkey ? WorkspacesText.CredentialPasskeyTitle : WorkspacesText.CredentialManual);
        LoginBlock.IsVisible = item is not null;
        KeepLink.IsVisible = entry is not null && _stores?.IsSiteMatch(entry) == true;
        Maintenance.IsVisible = KeepLink.IsVisible || inspecting || item is { Username.Length: 0, Destination.Profile: null };
        LoginHeading.IsVisible = MaskedRow.IsVisible = Usage.IsVisible = AccountRow.IsVisible = inspecting;
        SummaryRow.IsVisible = !inspecting;
        Favorite.IsVisible = _wide && item is not null;
        LockSource.IsVisible = _wide && source is not null && CanLock(source);
        Edit.IsVisible = Remove.IsVisible = inspecting;
        Remove.Content = item?.Provider is null ? WorkspacesText.CredentialDeleteAsk : WorkspacesText.CredentialRemoveAsk;
        Star.IsVisible = item?.Favorite != true;
        Starred.IsVisible = !Star.IsVisible;
        var starTip = item?.Favorite == true ? WorkspacesText.CredentialRemoveFavoriteTip : WorkspacesText.CredentialAddFavoriteTip;
        ToolTip.SetTip(Favorite, starTip);
        AutomationProperties.SetName(Favorite, starTip);
        ReviewNotes.Text = item?.Notes;
        NotesSection.IsVisible = inspecting && !string.IsNullOrEmpty(item?.Notes);
        if (entry is not null && item is not null)
        {
            var web = item.Destination.Profile is null;
            var sourceName = source?.Name ?? ProviderName(item.Provider);
            var scopeName = ScopeName(entry.Owner);
            Breadcrumb.Text = sourceName + "   /   " + (FolderFor(entry) ?? scopeName);
            EntryTile.Symbol = UsedTile.Symbol = web ? Symbol.Globe : Symbol.Database;
            ReviewDetails.Text = ProviderName(item.Provider) + " · " + scopeName;
            var username = item.Destination.Username ?? item.Username;
            Account.Classes.Set("Muted", username.Length == 0);
            Account.Text = username.Length == 0 ? WorkspacesText.CredentialNoAccount : username;
            AddUsername.IsVisible = web && username.Length == 0;
            SummaryLabel.Text = item.Label;
            Masked.Text = new string('•', 8);
            SavedStore.Text = inspecting ? sourceName : string.Join(" · ", new[] { sourceName, ProviderName(item.Provider), scopeName }.Distinct(StringComparer.OrdinalIgnoreCase));
            AccountRow.IsVisible = true;
            if (KeepLink.IsVisible && source is not null)
            {
                KeepLink.Content = AddLabel(source, LoginOf(item));
            }
            OtpStatusRow.IsVisible = inspecting && item.HasOneTimeCode;
            OtpStatus.Text = WorkspacesText.CredentialCodeSet;
            SourceEntryRow.IsVisible = item.Provider == CredentialFieldProvider.KeePassXc;
            SourceFileRow.IsVisible = SourceEntryRow.IsVisible && inspecting;
            SourceEntry.Text = SourceEntryRow.IsVisible ? item.Entry : string.Empty;
            SourceFile.Text = SourceFileRow.IsVisible ? item.Source : string.Empty;
            PreviewUse.IsVisible = match && !stale;
            PreviewUse.Content = web ? WorkspacesText.CredentialReviewUse : WorkspacesText.CredentialTestUse;
            Unlink.IsVisible = link is not null;
            Link.IsVisible = inspecting && !web && link is null && CandidateFor(entry) is not null;
            Emphasize(PreviewUse, true);
            Emphasize(Link, !PreviewUse.IsVisible);
            // A database login this workspace has no free connection for only says which one it is for.
            var candidate = web || link is not null ? null : CandidateFor(entry);
            UsageTitle.Text = web ? WorkspacesText.CredentialFillsOn : link is not null ? WorkspacesText.CredentialUsedBy
                : candidate is not null ? WorkspacesText.CredentialCanBeUsedWith : WorkspacesText.CredentialConnection;
            SiteTitle.Text = (link ?? candidate)?.Name;
            SiteTitle.IsVisible = !string.IsNullOrEmpty(SiteTitle.Text);
            Site.Text = Describe(item.Destination);
            UsageNote.Text = web ? username.Length == 0 ? WorkspacesText.CredentialMissingHint : WorkspacesText.CredentialSiteHint
                : stale ? WorkspacesText.CredentialLinkStale : link is null ? WorkspacesText.CredentialUseInvite : WorkspacesText.CredentialLinkHint;
            if (web && !match && request is { CanUse: true, Destination: { Profile: null } current })
            {
                UsageNote.Text = WorkspacesText.CredentialSiteDiffers(SiteName(item.Destination.Authority), SiteName(current.Authority));
            }
            UsageHint.IsVisible = web || link is not null || Link.IsVisible;
            // KeePassXC names no saved site in its answer, so the person has to judge the match.
            ReviewCaution.IsVisible = !inspecting && item.Provider == CredentialFieldProvider.KeePassBrowser;
        }

        SetTitle(inspecting ? WorkspacesText.CredentialTitle : item is null ? ReviewLabel.Text
            : Question(CredentialFieldKind.Password));
        var installed = item?.Provider is not { } provider || (IsBitwardenLogin(item)
            ? _stores?.IsInstalled(provider) == true : _stores?.IsAvailable(provider) == true);
        if (!installed)
        {
            ShowTool(item?.Provider);
        }
        ReviewHint.Text = passkey ? WorkspacesText.CredentialPasskeyNote
            : !installed ? MissingTool(item?.Provider)
            : stale ? WorkspacesText.CredentialLinkStale : inspecting ? string.Empty : db ? WorkspacesText.CredentialDatabaseHint
            : item is null ? WorkspacesText.CredentialManualHint : WorkspacesText.CredentialFormHint;
        ReviewHint.IsVisible = !string.IsNullOrEmpty(ReviewHint.Text);
        Handoff.IsVisible = UnlockRow.IsVisible = ManualAccountRow.IsVisible = Field.IsVisible = false;
        Approval.IsVisible = Use.IsVisible = passkey;
        Use.Content = WorkspacesText.CredentialOpenBrowser;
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
                    ? WorkspacesText.CredentialNeedsUsername
                    : _actions is { OneTimeCode: true } ? WorkspacesText.CredentialNeedsCode
                    : WorkspacesText.CredentialNoForm;
                TryForm.IsVisible = true;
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

        // Once the tool is there, this checks for it again.
        TryForm.IsVisible |= !installed;
        if (!_wide)
        {
            FocusReview();
        }
    }

    private static string FavoriteAction(CredentialRegistration? item) =>
        item?.Favorite == true ? WorkspacesText.CredentialRemoveFavorite : WorkspacesText.CredentialAddFavorite;

    private static CredentialCandidate LoginOf(CredentialRegistration item) =>
        new(item.Entry, item.Label, item.Username, item.Destination.Authority);

    private void OnKeepLogin(object? sender, RoutedEventArgs args)
    {
        if (_selected is { } entry && StoreFor(entry) is { } source && Complete(source, LoginOf(entry.Registration)) is not null)
        {
            AddLogin(source, LoginOf(entry.Registration));
        }
        else
        {
            OnEdit(sender, args);
        }
    }

    private string Question(CredentialFieldKind kind) => _request?.Destination is not { } target ? string.Empty
        : target.Profile is not null ? WorkspacesText.CredentialTestQuestion(target.Authority)
        : kind switch
        {
            CredentialFieldKind.Username => WorkspacesText.CredentialFillUsernameQuestion(SiteName(target.Authority)),
            CredentialFieldKind.OneTimeCode => WorkspacesText.CredentialFillCodeQuestion(SiteName(target.Authority)),
            _ => WorkspacesText.CredentialFillQuestion(SiteName(target.Authority)),
        };

    // Names every field the approval writes. A password or code shows only that it is there.
    private void ShowFill(CredentialFieldKind kind, bool database)
    {
        FillBlock.IsVisible = _selected is not null && !database;
        if (_selected is not { Registration: var item } || database)
        {
            return;
        }

        var account = item.Username.Length > 0 && (kind == CredentialFieldKind.Username
            || kind == CredentialFieldKind.Password && _actions?.Username != false);
        FillAccountRow.IsVisible = account;
        FillAccount.Text = account ? item.Username : string.Empty;
        AccountRow.IsVisible = !account;
        FillSecretRow.IsVisible = kind != CredentialFieldKind.Username;
        FillSecretLabel.Text = kind == CredentialFieldKind.OneTimeCode ? WorkspacesText.CredentialCode : CommonText.Password;
        FillSecret.Text = new string('•', kind == CredentialFieldKind.OneTimeCode ? 6 : 8);
    }

    private void FocusReview()
    {
        if (_wide)
        {
            return;
        }

        if (ManualAccountRow.IsVisible)
        {
            ManualAccount.Focus(_navigation);
        }
        else if (UnlockRow.IsVisible && ReviewQuick.Active != QuickUnlockMethod.Off)
        {
            ReviewQuick.FocusUnlock(Use, _navigation);
        }
        else if (UnlockRow.IsVisible)
        {
            Unlock.Focus(_navigation);
        }
        else if (Field.IsVisible)
        {
            Field.Focus(_navigation);
        }
        else if (Use.IsVisible)
        {
            Use.Focus(_navigation);
        }
        else if (TryForm.IsVisible)
        {
            TryForm.Focus(_navigation);
        }
        else if (Edit.IsVisible)
        {
            Edit.Focus(_navigation);
        }
        else
        {
            Back.Focus(_navigation);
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
            ReviewQuick.Configure(_stores, _request?.Owner, store, Unlock, UnlockField);
        }
        Prompt(Unlock, UnlockField, manager == CredentialFieldProvider.KeePassXc
            ? WorkspacesText.CredentialPassphrase : pinned ? WorkspacesText.CredentialMasterPassword : choice.Name);
        _countdown.Stop();
        TimeLeft.IsVisible = choice.Kind == CredentialFieldKind.OneTimeCode && _selected?.Registration.HasOneTimeCode == true;
        if (TimeLeft.IsVisible)
        {
            UpdateCountdown();
            _countdown.Start();
        }

        ShowFill(choice.Kind, database);
        if (_selected is not null)
        {
            SetTitle(Question(choice.Kind));
        }

        Use.Content = database ? WorkspacesText.CredentialTest : choice.Kind switch
        {
            CredentialFieldKind.Username => WorkspacesText.CredentialFillUsername,
            CredentialFieldKind.OneTimeCode => WorkspacesText.CredentialFillCode,
            _ => WorkspacesText.CredentialFill,
        };
    }

    private void UpdateCountdown()
    {
        var remaining = 30 - TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() % 30;
        TimeLeft.Text = WorkspacesText.CredentialCodeExpires(remaining);
    }

    private async void OnOpenItem(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_stores is null || _selected is not { } entry || entry.Registration.Destination != request.Destination
            || await _stores.BitwardenLinkAsync(request.Owner, entry, request.Token) is not { } link
            || !request.IsCurrent || !await PlatformLauncher.OpenAsync(link, TopLevel.GetTopLevel(this)))
        {
            if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialOpenFailed);
            }
        }
    });

    // The page is read once when the drawer opens. A form can appear later.
    private async void OnTryForm(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var actions = await request.InspectAsync();
        if (!request.IsCurrent)
        {
            return;
        }

        _actions = actions;
        if (Review.IsVisible)
        {
            StartReview(_selected);
        }
        else
        {
            RenderRows();
        }

        if (request.Destination is { Profile: null } && !ToolRow.IsVisible && actions is null or { Password: false, Username: false, OneTimeCode: false })
        {
            Message(WorkspacesText.CredentialNoForm);
        }
    });

    private bool HasCode(WorkspaceCredential entry) => entry.Registration.HasOneTimeCode
        || StoreFor(entry)?.Store is { } store && _siteLogins.GetValueOrDefault(store) is { } logins
            && logins.Any(login => login.HasCode && string.Equals(login.Entry, entry.Registration.Entry, StringComparison.Ordinal));

    private async void OnUse(object? sender, RoutedEventArgs args)
    {
        if (!Settling)
        {
            await RunAsync(ApproveAsync);
        }
    }

    private async Task ApproveAsync(CredentialPanelRequest request)
    {
        if (_passkey && request.Destination is { Profile: null } site)
        {
            if (await PlatformLauncher.OpenAsync(new Uri(site.Authority), TopLevel.GetTopLevel(this)) && request.IsCurrent)
            {
                Dismiss();
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialOpenFailed);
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
        var secret = onlyUsername ? ManualAccount : Unlock;
        if (!pinned && (onlyUsername || UnlockRow.IsVisible) && string.IsNullOrEmpty(secret.Text))
        {
            Refuse(secret, onlyUsername ? WorkspacesText.CredentialNeedUsername
                : _selected?.Registration.Provider == CredentialFieldProvider.KeePassXc ? WorkspacesText.CredentialNeedPassphrase
                : choice.Kind == CredentialFieldKind.OneTimeCode ? WorkspacesText.CredentialNeedCode : WorkspacesText.CredentialNeedPassword);
            return;
        }

        var typed = !pinned && !string.IsNullOrEmpty(secret.Text);
        using var input = pinned ? null : TakeSecret(secret);

        var selected = _selected;
        var store = selected is null ? null : StoreFor(selected)?.Store;
        if (pinned && choice.Kind != CredentialFieldKind.Username && AccessFor(store) is null)
        {
            if (store is null || _stores is null)
            {
                Message(WorkspacesText.CredentialUnexpected);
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
                _enrollFor = selected;
                return;
            }
            if (result.Status != CredentialDiscoveryStatus.Success || result.Session is null)
            {
                UpdateField();
                var problem = DiscoveryError(result.Status, store.Provider);
                if (result.Status == CredentialDiscoveryStatus.UnlockFailed && Unlock.IsEffectivelyVisible)
                {
                    Refuse(Unlock, problem);
                }
                else
                {
                    Message(problem);
                }
                return;
            }

            RememberAccess(store, result.Session, null);
            UnlockRow.IsVisible = false;
        }

        using var access = choice.Kind != CredentialFieldKind.Username && (pinned || store?.Provider == CredentialFieldProvider.KeePassXc)
            ? AccessFor(store)?.Clone() : null;
        Wait(store is { Provider: not null } ? NameOf(store) : selected is not null ? PlatformTerms.SecretStore : null);
        var success = await request.DispatchAsync(selected, choice.Kind, pinned ? access : access ?? input, account, Work);
        if (request.IsCurrent)
        {
            if (success && request.Destination?.Profile is null)
            {
                if (selected is not null && choice.Kind == CredentialFieldKind.Username)
                {
                    OfferNext(selected, CredentialFieldKind.Password, WorkspacesText.CredentialUsernameNext);
                }
                else if (selected is not null && choice.Kind == CredentialFieldKind.Password && HasCode(selected))
                {
                    OfferNext(selected, CredentialFieldKind.OneTimeCode, WorkspacesText.CredentialCodeNext);
                }
                else
                {
                    FinishFill(choice.Kind);
                }
            }
            else if (success)
            {
                if (_returnToViewer)
                {
                    _returnToViewer = false;
                    _manage = true;
                    SelectEntry(selected);
                }
                else
                {
                    ShowLibrary();
                }
                Message(WorkspacesText.CredentialTestPassed);
            }
            else
            {
                Message(request.AccountMismatch ? WorkspacesText.CredentialWrongAccount
                    : request.FormUnavailable ? WorkspacesText.CredentialNoForm
                    : request.Destination?.Profile is null ? WorkspacesText.CredentialFillFailed : WorkspacesText.CredentialTestFailed);
                TryForm.IsVisible = request.FormUnavailable;
                if (typed && !onlyUsername && !Work.IsCancellationRequested)
                {
                    Refuse(Unlock, choice.Kind == CredentialFieldKind.OneTimeCode ? WorkspacesText.CredentialReenterCode
                        : store?.Provider == CredentialFieldProvider.KeePassXc ? WorkspacesText.CredentialReenterPassphrase
                        : WorkspacesText.CredentialReenterPassword);
                }
            }
        }
    }

    // The next field is a second fill with its own approval. The page asks for
    // it after this one, so what the page showed before is out of date.
    private void OfferNext(WorkspaceCredential entry, CredentialFieldKind kind, string message)
    {
        var found = _found;
        _actions = null;
        StartReview(entry);
        _found = found;
        Field.SelectedItem = Field.Items.OfType<FieldChoice>().FirstOrDefault(item => item.Kind == kind);
        Message(message);
        _filledAt = Time.GetTimestamp();
        _focusNext = Unlock.IsEffectivelyVisible ? Unlock : Back;
    }

    private void FinishFill(CredentialFieldKind kind)
    {
        var panel = (DataContext as MainWindowViewModel)?.ActivePanel as BrowserRuntimePanelViewModel;
        var page = this.FindAncestorOfType<WorkspaceView>()?.GetVisualDescendants().OfType<BrowserPresentationHost>()
            .FirstOrDefault(view => ReferenceEquals(view.DataContext, panel));
        // Someone pressing Return stays on the key button. In the page, a held
        // or repeated Return would submit the form that was just filled. Someone
        // who went on elsewhere while the password manager answered stays there.
        var elsewhere = FocusIsElsewhere;
        var pointer = _navigation == NavigationMethod.Pointer && page is not null;
        Dismiss(restoreFocus: !pointer && !elsewhere);
        if (pointer && !elsewhere && !_enterDown)
        {
            page!.RequestInputFocus();
        }

        panel?.CredentialNotice = kind switch
        {
            CredentialFieldKind.Username => WorkspacesText.CredentialUsernameFilled,
            CredentialFieldKind.OneTimeCode => WorkspacesText.CredentialCodeFilled,
            _ => WorkspacesText.CredentialLoginFilled,
        };
    }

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
                    SelectEntry(saved);
                }
                else
                {
                    ShowLibrary();
                }
            }
        }
        else if (request.IsCurrent)
        {
            Message(WorkspacesText.CredentialSaveFailed);
        }
    });

    private void OnRemove(object? sender, RoutedEventArgs args)
    {
        if (_selected is not { } item)
        {
            return;
        }

        var name = item.Registration.Label;
        var local = item.Registration.Provider is null;
        Ask(Remove, local ? WorkspacesText.CredentialDeleteQuestion(name, PlatformTerms.SecretStore)
                : WorkspacesText.CredentialRemoveQuestion(name, ManagerName(item.Registration.Provider)),
            local ? WorkspacesText.CredentialDeleteAction : WorkspacesText.CredentialRemoveAction,
            () => _ = RunAsync(async request =>
            {
                if (_stores is not null && await _stores.RemoveAsync(request.Owner, item, request.Token) && request.IsCurrent)
                {
                    await RefreshAsync(request);
                    if (request.IsCurrent)
                    {
                        ShowLibrary();
                        Message(local ? WorkspacesText.CredentialDeleted : WorkspacesText.CredentialRemoved(name), Status);
                    }
                }
                else if (request.IsCurrent)
                {
                    Message(local ? WorkspacesText.CredentialDeleteFailed : WorkspacesText.CredentialRemoveFailed);
                }
            }));
    }
}
