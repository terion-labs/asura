using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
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
        _ => null,
    };

    private static void Prompt(TextBox field, TextBlock label, string text)
    {
        AutomationProperties.SetName(field, text);
        label.Text = text;
    }

    private void OnAddStore(object? sender, RoutedEventArgs args)
    {
        if (_request is not { IsCurrent: true } request || _busy)
        {
            return;
        }

        ClearDetail();
        StoreEditor.IsVisible = true;
        StoreScope.SelectedIndex = request.Owner.HasValue ? 0 : 1;
        Provider.SelectedIndex = 0;
        ConfigureSource();
        ArrangePanes();
        StoreName.Focus();
    }

    private void OnProvider(object? sender, SelectionChangedEventArgs args)
    {
        if (_request is not null && StoreEditor.IsVisible)
        {
            ConfigureSource();
        }
    }

    private void ConfigureSource()
    {
        SourceInput.Clear();
        StoreName.PlaceholderText = ProviderName(Manager);
        Browse.IsVisible = Manager == CredentialFieldProvider.KeePassXc;
        SourceRow.IsVisible = Browse.IsVisible || Manager == CredentialFieldProvider.OnePassword;
        Prompt(SourceInput, SourceLabel, Browse.IsVisible ? CommonText.File : WorkspacesText.CredentialAccount);
        var missing = Manager is { } provider && _stores?.IsAvailable(provider) != true;
        SetupHint.Text = _stores?.CanPersist != true ? ConnectionsText.CredentialStorageUnavailable
            : missing ? WorkspacesText.CredentialUnavailableManager
            : Manager == CredentialFieldProvider.Bitwarden ? WorkspacesText.CredentialBitwardenHint : string.Empty;
        SetupHint.IsVisible = !string.IsNullOrEmpty(SetupHint.Text);
        SaveStore.IsEnabled = _stores?.CanPersist == true && !missing;
        Message(string.Empty);
    }

    private async void OnBrowse(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = WorkspacesText.CredentialKeePass,
            FileTypeFilter = [new(WorkspacesText.CredentialKeePass) { Patterns = ["*.kdbx"] }],
        });
        if (request.IsCurrent && files.Count == 1)
        {
            SourceInput.Text = files[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(StoreName.Text))
            {
                StoreName.Text = files[0].Name;
            }
        }
    });

    private async void OnSaveStore(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var name = string.IsNullOrWhiteSpace(StoreName.Text) ? ProviderName(Manager) : StoreName.Text.Trim();
        var source = SourceRow.IsVisible ? SourceInput.Text?.Trim() ?? string.Empty : string.Empty;
        var global = StoreScope.SelectedIndex == 1;
        if (_stores is not { CanPersist: true } stores || StoreScope.SelectedIndex < 0
            || _sources.Any(row => row.Store?.Owner.HasValue == !global && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase))
            || await stores.AddStoreAsync(request.Owner, global, name, Manager, source, request.Token) is not { } added)
        {
            if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialStoreError);
            }

            return;
        }

        if (request.IsCurrent)
        {
            await RefreshAsync(request);
            if (request.IsCurrent && _sources.FirstOrDefault(row => row.Store == added) is { } created)
            {
                _manage = true;
                ChangeFilter(created, false);
                Message(CommonText.Saved);
            }
        }
    });

    private async void OnRemoveStore(object? sender, RoutedEventArgs args)
    {
        if (!_confirmRemoval)
        {
            _confirmRemoval = true;
            RemoveStore.Content = CompactRemoveStore.Content = CommonText.Confirm;
            Message(WorkspacesText.CredentialRemoveStorePrompt);
            return;
        }

        await RunAsync(async request =>
        {
            if (_stores is not null && _filter?.Store is { } store
                && await _stores.RemoveStoreAsync(request.Owner, store, request.Token) && request.IsCurrent)
            {
                await RefreshAsync(request);
                if (request.IsCurrent)
                {
                    ChangeFilter(null, false);
                }
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialStoreError);
            }
        });
    }

    private void OnAdd(object? sender, RoutedEventArgs args) => OpenEditor(null);

    private void OnEdit(object? sender, RoutedEventArgs args)
    {
        OpenEditor(_selected);
        if (ReferenceEquals(sender, AddUsername))
        {
            Username.Focus();
        }
    }

    private void OpenEditor(WorkspaceCredential? selected)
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
        var source = selected is null ? _filter : StoreFor(selected);
        Scope.SelectedIndex = request.Owner.HasValue ? 0 : 1;
        var choices = _sources.Where(row => !row.Locked && (row == source || row.Store?.Provider is not { } provider || _stores?.IsAvailable(provider) == true)).ToList();
        if (choices.Count == 0)
        {
            // First login provisions the local store in the explicitly displayed scope.
            choices.Add(new(null, PlatformTerms.SecretStore, string.Empty, 0));
        }

        LoginStore.ItemsSource = choices;
        LoginStore.IsVisible = !_editing && choices.Count > 1;
        OnlyStore.IsVisible = !LoginStore.IsVisible;
        OnlyStore.Text = (source ?? choices[0]).ToString();
        LoginStore.SelectedItem = source ?? choices[0];
        LabelInput.Text = item?.Label ?? (destination?.Profile is null && destination is not null
            ? new Uri(destination.Authority).Host : destination?.Authority);
        Username.Text = destination?.Username ?? item?.Username;
        Username.IsReadOnly = db;
        Address.Text = destination is null ? string.Empty : Describe(destination);
        Address.IsReadOnly = _editing || db;
        ItemInput.IsReadOnly = _editing;
        ItemInput.Text = item?.Provider == CredentialFieldProvider.Bitwarden
            ? BitwardenItemLink.Create(item.Source, item.Entry)?.AbsoluteUri : item?.Entry;
        Notes.Text = item?.Notes;
        RemoveCode.IsVisible = item?.HasOneTimeCode == true;
        KeepPassword.IsVisible = _editing;
        ArrangePanes();
        LabelInput.Focus();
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
        EditorHeading.Text = _editing ? CommonText.Edit
            : provider is null ? WorkspacesText.CredentialNewLogin : WorkspacesText.CredentialLinkLogin;
        NewPassword.Clear();
        SetupKey.Clear();
        ItemInput.Clear();
        CodeOptions.IsExpanded = false;
        ScopeRow.IsVisible = row.Store is null;
        NewPasswordRow.IsVisible = provider is null;
        CodeOptions.IsVisible = provider is null && destination?.Profile is null;
        EntryLink.IsVisible = provider is not null;
        Prompt(ItemInput, EntryLabel, provider switch
        {
            CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialPath,
            CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialBitwardenLink,
            _ => WorkspacesText.CredentialItem,
        });
        Unavailable.IsVisible = _stores?.CanPersist != true;
        Unavailable.Text = ConnectionsText.CredentialStorageUnavailable;
        Save.IsEnabled = _stores?.CanPersist == true;
    }

    private async void OnSave(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var selected = _selected;
        var destination = selected?.Registration.Destination ??
            (request.Destination?.Profile is null ? CredentialDestination.Website(Address.Text) : request.Destination);
        if (destination is null || _stores is not { CanPersist: true } stores || LoginStore.SelectedItem is not CredentialStoreRow row)
        {
            Message(WorkspacesText.CredentialAddress + " · " + BrowserText.AddressName);
            return;
        }

        var source = row.Store?.Source ?? string.Empty;
        var path = ItemInput.Text?.Trim() ?? string.Empty;
        if (row.Store?.Provider == CredentialFieldProvider.Bitwarden && !BitwardenItemLink.TryParse(path, out source, out path))
        {
            Message(WorkspacesText.CredentialBitwardenLink + " · " + SettingsText.SecretVaultInvalidRequest);
            return;
        }

        var item = new CredentialRegistration(LabelInput.Text?.Trim() ?? string.Empty, destination,
            row.Store?.Provider, source, path, row.Store?.Id, Username.Text?.Trim() ?? string.Empty,
            Notes.Text ?? string.Empty, Favorite: selected?.Registration.Favorite ?? false);
        if (!stores.IsValid(item) || selected is null && item.Provider is null && string.IsNullOrEmpty(NewPassword.Text))
        {
            Message(WorkspacesText.CredentialIncorrectEntry);
            return;
        }

        using var password = TakeSecret(NewPassword);
        using var code = TakeSecret(SetupKey);
        var global = row.Store is null ? Scope.SelectedIndex == 1 : !row.Store.Owner.HasValue;
        if (row.Store is null)
        {
            var local = await stores.AddStoreAsync(request.Owner, global, PlatformTerms.SecretStore, null, string.Empty, request.Token);
            if (local is null || !request.IsCurrent)
            {
                if (request.IsCurrent)
                {
                    Message(WorkspacesText.CredentialStoreError);
                }

                return;
            }

            item = item with { StoreId = local.Id };
            var saved = await stores.AddAsync(request.Owner, global, item, password, code, request.Token);
            if (!saved)
            {
                _ = await stores.RemoveStoreAsync(request.Owner, local, request.Token);
                if (request.IsCurrent)
                {
                    Message(WorkspacesText.CredentialIncorrectEntry);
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
                Message(WorkspacesText.CredentialIncorrectEntry);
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
                _manage |= request.Destination is not null && destination != request.Destination;
                _inUse = _favorites = false;
                _folder = null;
                Search.Clear();
                ShowLibrary();
                if (changed is not null && (_wide || request.CanUse || selected is not null))
                {
                    if (_wide)
                    {
                        SelectEntry(changed.Id);
                    }
                    else
                    {
                        StartReview(changed);
                    }
                }

                Message(CommonText.Saved);
            }
        }
    });
}
