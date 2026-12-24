using System.Text;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private CredentialFieldProvider? Manager => Provider.SelectedIndex switch
    {
        1 => CredentialFieldProvider.KeePassXc,
        2 => CredentialFieldProvider.OnePassword,
        3 => CredentialFieldProvider.Bitwarden,
        4 => CredentialFieldProvider.KeePassBrowser,
        _ => null,
    };

    private static void Prompt(TextBox field, LabeledField row, string text)
    {
        AutomationProperties.SetName(field, text);
        row.Label = text;
    }

    private void OnAddStore(object? sender, RoutedEventArgs args)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        StartEnrollment(null, request);
    }

    private async void OnBrowse(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = WorkspacesText.CredentialChooseFileTitle,
            FileTypeFilter = [new(WorkspacesText.CredentialKeePass) { Patterns = ["*.kdbx"] }],
        });
        if (request.IsCurrent && files.Count == 1)
        {
            SourceInput.Text = files[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(StoreName.Text) || string.Equals(StoreName.Text, _suggested, StringComparison.Ordinal))
            {
                StoreName.Text = files[0].Name;
            }
        }
    });

    private void OnRemoveStore(object? sender, RoutedEventArgs args) => AskRemoveStore(RemoveStore);

    private void AskRemoveStore(Control asker)
    {
        if (_filter is not { Store: { } store } row || !CanRemove(row))
        {
            return;
        }

        Ask(asker, store.Provider is { } provider ? WorkspacesText.CredentialRemoveManagerQuestion(row.Name, ManagerName(provider))
            : WorkspacesText.CredentialRemoveEmptyQuestion(row.Name), WorkspacesText.CredentialRemoveAction, () => _ = RunAsync(async request =>
            {
                if (_stores is not null && await _stores.RemoveStoreAsync(request.Owner, store, request.Token) && request.IsCurrent)
                {
                    ForgetAccess(store);
                    await RefreshAsync(request);
                    if (request.IsCurrent)
                    {
                        ChangeFilter(null, false);
                        Message(WorkspacesText.CredentialRemoved(row.Name), Status);
                    }
                }
                else if (request.IsCurrent)
                {
                    Message(WorkspacesText.CredentialRemoveManagerFailed);
                }
            }));
    }

    private void OnAdd(object? sender, RoutedEventArgs args)
    {
        if (_filter?.Store?.Provider is not null)
        {
            ShowDirectory(_filter);
            return;
        }

        OpenEditor(null);
    }

    private void OnEdit(object? sender, RoutedEventArgs args)
    {
        if (_selected is { } target && _stores?.IsSiteMatch(target) == true && StoreFor(target) is { } source)
        {
            var item = target.Registration;
            _manage = _returnToViewer;
            _returnToViewer = false;
            OpenEditor(null, source, new(item.Entry, item.Label, item.Username, item.Destination.Authority));
        }
        else
        {
            OpenEditor(_selected);
        }

        if (ReferenceEquals(sender, AddUsername))
        {
            Username.Focus(_navigation);
        }
    }

    private void OpenEditor(WorkspaceCredential? selected, CredentialStoreRow? chosen = null, CredentialCandidate? candidate = null)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        ClearDetail();
        _selected = selected;
        _editing = selected is not null;
        var item = selected?.Registration;
        var destination = item?.Destination ?? request.Destination;
        var db = destination?.Profile is not null;
        Editor.IsVisible = true;
        _candidate = candidate;
        var source = selected is null ? chosen ?? _filter : StoreFor(selected);
        Scope.SelectedIndex = request.Owner.HasValue ? 0 : 1;
        var choices = _sources.Where(row => !row.Locked && (row == source || row.Store?.Provider is null || IsSearchable(row)))
            .OrderBy(row => !row.Local).ToList();
        if (!_sources.Any(row => row.Local))
        {
            // First login provisions the local store in the explicitly displayed scope.
            choices.Insert(0, new(null, PlatformTerms.SecretStore, string.Empty, 0));
        }

        if (choices.Count == 0)
        {
            ShowLibrary();
            Message(WorkspacesText.CredentialUnlockFirst);
            return;
        }

        LoginStore.ItemsSource = choices;
        LoginStore.IsVisible = !_editing && candidate is null && choices.Count > 1;
        OnlyStore.IsVisible = !LoginStore.IsVisible;
        OnlyStore.Text = (source ?? choices[0]).ToString();
        LoginStore.SelectedItem = source ?? choices[0];
        LabelInput.Text = item?.Label ?? candidate?.Label ?? (destination?.Profile is null && destination is not null
            ? new Uri(destination.Authority).Host : destination?.Authority);
        Username.Text = destination?.Username ?? item?.Username ?? candidate?.Username;
        Username.IsReadOnly = db;
        Address.Text = !db && candidate is { Origin.Length: > 0 } ? candidate.Origin
            : destination is null ? string.Empty : Describe(destination);
        Address.IsReadOnly = _editing || db || candidate is { Origin.Length: > 0 };
        ItemInput.IsReadOnly = true;
        ItemInput.Text = item?.Entry ?? candidate?.Entry;
        Notes.Text = item?.Notes;
        RemoveCode.IsVisible = item?.HasOneTimeCode == true;
        KeepPassword.IsVisible = _editing;
        _draft = Draft;
        ArrangePanes();
        LabelInput.Focus(_navigation);
        LabelInput.SelectAll();
    }

    private void OnLoginStore(object? sender, SelectionChangedEventArgs args)
    {
        if (_request is null || !Editor.IsVisible || LoginStore.SelectedItem is not CredentialStoreRow row)
        {
            return;
        }

        var provider = row.Store?.Provider;
        var destination = _selected?.Registration.Destination ?? _request.Destination;
        SetTitle(_editing ? WorkspacesText.CredentialEditTitle
            : provider is null ? WorkspacesText.CredentialNewLoginTitle : WorkspacesText.CredentialAddNow);
        ScopeRow.IsVisible = row.Store is null;
        NewPasswordRow.IsVisible = provider is null;
        CodeOptions.IsVisible = provider is null && destination?.Profile is null;
        EntryLink.IsVisible = provider == CredentialFieldProvider.KeePassXc && (_editing || _candidate is not null);
        BrowseLogins.IsVisible = !_editing && provider is not null && _candidate is null;
        Unavailable.IsVisible = _stores?.CanPersist != true || BrowseLogins.IsVisible;
        Unavailable.Text = _stores?.CanPersist != true ? WorkspacesText.CredentialCantSave(PlatformTerms.SecretStore)
            : WorkspacesText.CredentialNeedLogin(row.Name);
        Save.IsEnabled = _stores?.CanPersist == true && !BrowseLogins.IsVisible;
    }

    private async void OnSave(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var selected = _selected;
        var destination = selected?.Registration.Destination ??
            (request.Destination?.Profile is null ? CredentialDestination.Website(Address.Text) : request.Destination);
        if (_stores is not { CanPersist: true } stores || LoginStore.SelectedItem is not CredentialStoreRow row)
        {
            Message(WorkspacesText.CredentialCantSave(PlatformTerms.SecretStore));
            return;
        }

        if (string.IsNullOrWhiteSpace(LabelInput.Text))
        {
            Refuse(LabelInput, WorkspacesText.CredentialNeedTitle);
            return;
        }

        if (destination is null)
        {
            Refuse(Address, WorkspacesText.CredentialNeedAddress);
            return;
        }

        var source = selected?.Registration.Source ?? row.Store?.Source ?? string.Empty;
        var path = selected?.Registration.Entry ?? _candidate?.Entry ?? string.Empty;
        if (row.Store?.Provider is not null && path.Length == 0)
        {
            Message(WorkspacesText.CredentialNeedLogin(row.Name));
            return;
        }

        var item = new CredentialRegistration(LabelInput.Text?.Trim() ?? string.Empty, destination,
            row.Store?.Provider, source, path, row.Store?.Id, Username.Text?.Trim() ?? string.Empty,
            Notes.Text ?? string.Empty, Favorite: selected?.Registration.Favorite ?? false);
        // Check everything first. A secret that left its field has to be typed again.
        var local = item.Provider is null;
        if (selected is null && local && string.IsNullOrEmpty(NewPassword.Text))
        {
            Refuse(NewPassword, WorkspacesText.CredentialNeedPassword);
            return;
        }

        if (local && CodeOptions.IsVisible && !string.IsNullOrEmpty(SetupKey.Text))
        {
            using var typed = SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(SetupKey.Text));
            if (!WorkspaceCredentials.IsSetupKey(typed))
            {
                CodeOptions.IsExpanded = true;
                UpdateLayout();
                Refuse(SetupKey, WorkspacesText.CredentialNeedKey);
                return;
            }
        }

        if (!stores.IsValid(item))
        {
            var field = new[] { LabelInput, Username }.FirstOrDefault(input => input.Text?.Any(char.IsControl) == true);
            if (field is not null)
            {
                Refuse(field, WorkspacesText.CredentialNeedText);
            }
            else
            {
                Message(WorkspacesText.CredentialIncorrectEntry);
            }
            return;
        }

        using var password = local ? TakeSecret(NewPassword) : null;
        using var code = local && CodeOptions.IsVisible ? TakeSecret(SetupKey) : null;
        void Failed()
        {
            Message(WorkspacesText.CredentialSaveFailed);
            if (code is not null)
            {
                Refuse(SetupKey, WorkspacesText.CredentialReenterKey);
            }
            if (password is not null)
            {
                Refuse(NewPassword, WorkspacesText.CredentialReenterPassword);
            }
        }

        var global = row.Store is null ? Scope.SelectedIndex == 1 : !row.Store.Owner.HasValue;
        if (row.Store is null)
        {
            var created = await stores.AddStoreAsync(request.Owner, global, PlatformTerms.SecretStore, null, string.Empty, request.Token);
            if (created is null || !request.IsCurrent)
            {
                if (request.IsCurrent)
                {
                    Failed();
                }

                return;
            }

            item = item with { StoreId = created.Id };
            var saved = await stores.AddAsync(request.Owner, global, item, password, code, request.Token);
            if (!saved)
            {
                _ = await stores.RemoveStoreAsync(request.Owner, created, request.Token);
                if (request.IsCurrent)
                {
                    Failed();
                }

                return;
            }
        }
        else if (!(selected is null
            ? await stores.AddAsync(request.Owner, global, item, password, code, request.Token)
            : await stores.UpdateAsync(request.Owner, selected, item, password, code, RemoveCode.IsChecked == true, request.Token)))
        {
            if (request.IsCurrent)
            {
                Failed();
            }

            return;
        }

        if (request.IsCurrent)
        {
            var known = _entries.Select(entry => entry.Id).ToHashSet();
            await RefreshAsync(request);
            if (request.IsCurrent)
            {
                var changed = _entries.FirstOrDefault(entry => selected is null
                    ? !known.Contains(entry.Id) && string.Equals(entry.Registration.Label, item.Label, StringComparison.Ordinal) && entry.Registration.Destination == item.Destination
                    : entry.Id == selected.Id);
                if (_filter?.Store?.Id != row.Store?.Id && _filter is not null)
                {
                    _filter = _sources.FirstOrDefault(sourceRow => sourceRow.Store?.Id == row.Store?.Id);
                }
                _manage |= request.Destination is not null && destination != request.Destination;
                _inUse = _favorites = false;
                _folder = null;
                Search.Clear();
                ShowLibrary();
                if (changed is not null && (_wide || request.CanUse || selected is not null))
                {
                    if (_wide)
                    {
                        SelectEntry(changed);
                    }
                    else
                    {
                        StartReview(changed);
                    }
                }

                Message(WorkspacesText.CredentialSaved);
            }
        }
    });
}
