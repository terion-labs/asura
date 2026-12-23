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
        EntryTile.Symbol = item is null ? Symbol.Key : item.Destination.Profile is null ? Symbol.Globe : Symbol.Database;
        ReviewLabel.Text = item?.Label ?? (passkey ? WorkspacesText.CredentialPasskey : WorkspacesText.CredentialManual);
        ReviewDetails.Text = item is null ? string.Empty : ProviderName(item.Provider);
        ReviewDetails.IsVisible = Metadata.IsVisible = Maintenance.IsVisible = Favorite.IsVisible = item is not null;
        Edit.IsVisible = true;
        Remove.Content = CommonText.Delete;
        Star.IsVisible = item?.Favorite != true;
        Starred.IsVisible = !Star.IsVisible;
        ReviewNotes.Text = item?.Notes;
        NotesSection.IsVisible = !string.IsNullOrEmpty(item?.Notes);
        if (entry is not null && item is not null)
        {
            Account.Text = item.Destination.Username ?? item.Username;
            AccountRow.IsVisible = !string.IsNullOrEmpty(Account.Text);
            Masked.Text = new string('•', 8);
            SiteRow.IsVisible = item.Destination.Profile is null;
            Site.Text = item.Destination.Authority;
            SavedStore.Text = source?.Name ?? ProviderName(item.Provider);
            SavedScope.Text = ScopeName(entry.Owner);
            OtpStatusRow.IsVisible = item.HasOneTimeCode;
            OtpStatus.Text = CommonText.Yes;
            ReviewSource.Text = item.Provider is null ? string.Empty : item.Source + Environment.NewLine + item.Entry;
        }

        ReviewSource.IsVisible = item?.Provider is not null;
        ReviewSite.IsVisible = item is null || db || item.Destination.Profile is not null;
        ReviewSite.Text = item is not null ? Describe(item.Destination)
            : request.Destination is { } destination ? Describe(destination) : string.Empty;
        var installed = item?.Provider is not { } provider || _stores?.IsAvailable(provider) == true;
        ReviewHint.Text = passkey ? WorkspacesText.CredentialPasskeyNote
            : !installed ? WorkspacesText.CredentialUnavailableManager
            : !match ? string.Empty : db ? WorkspacesText.CredentialDatabaseHint
            : item is null ? WorkspacesText.CredentialManualHint : string.Empty;
        ReviewHint.IsVisible = !string.IsNullOrEmpty(ReviewHint.Text);
        Handoff.IsVisible = UnlockRow.IsVisible = ManualAccountRow.IsVisible = Field.IsVisible = false;
        Use.IsVisible = passkey;
        Use.Content = CommonText.Open;
        if (match && !passkey && installed)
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
            }
            else
            {
                Field.ItemsSource = choices;
                Field.IsVisible = choices.Count > 1;
                Field.SelectedIndex = 0;
                Use.IsVisible = true;
                UpdateField();
            }
        }

        if (!_wide || !Entries.IsKeyboardFocusWithin)
        {
            FocusReview();
        }
    }

    private void FocusReview()
    {
        if (ManualAccountRow.IsVisible)
        {
            ManualAccount.Focus();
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

    private void UpdateField()
    {
        if (Field.SelectedItem is not FieldChoice choice)
        {
            return;
        }

        var manager = _selected?.Registration.Provider;
        var database = _request?.Destination?.Profile is not null;
        var username = choice.Kind == CredentialFieldKind.Username;
        Handoff.IsVisible = !username && manager == CredentialFieldProvider.Bitwarden;
        ManualAccountRow.IsVisible = _selected is null && !database && choice.Kind != CredentialFieldKind.OneTimeCode
            && (username || _actions?.Username != false);
        UnlockRow.IsVisible = !username && (_selected is null || Handoff.IsVisible || manager == CredentialFieldProvider.KeePassXc);
        Unlock.Clear();
        Prompt(Unlock, UnlockLabel, manager == CredentialFieldProvider.KeePassXc
            ? ConnectionsText.CredentialKindPassphrase : choice.Name);
        Use.Content = database ? ConnectionsText.TestButton : choice.Kind switch
        {
            CredentialFieldKind.Username => WorkspacesText.CredentialFillUsername,
            CredentialFieldKind.OneTimeCode => WorkspacesText.CredentialFillCode,
            _ => WorkspacesText.CredentialFill,
        };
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
        using var input = TakeSecret(onlyUsername ? ManualAccount : Unlock);
        if ((onlyUsername || UnlockRow.IsVisible) && input is null)
        {
            Message(ConnectionsText.CredentialDraftIncomplete);
            return;
        }

        var success = await request.DispatchAsync(_selected, choice.Kind, input, account);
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
                    StartReview(saved);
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
            Handoff.IsVisible = Use.IsVisible = UnlockRow.IsVisible = Field.IsVisible = Favorite.IsVisible = Edit.IsVisible = false;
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
