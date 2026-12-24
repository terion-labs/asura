using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private CredentialStore? _enrolling;
    private TaskCompletionSource<SecretMaterial?>? _challenge;
    private string? _resetServer;
    private bool _cancelCode;

    private void ClearChallenge()
    {
        var challengeActive = _challenge is not null;
        _challenge?.TrySetResult(null);
        _challenge = null;
        _cancelCode = false;
        EnrollmentFields.IsEnabled = EnrollmentFields.IsVisible = StoreHeading.IsVisible = true;
        VerificationAccount.Text = VerificationHint.Text = string.Empty;
        if (challengeActive)
        {
            SaveStore.Content = CommonText.Connect;
            Back.IsVisible = true;
        }
        VerificationRow.IsVisible = false;
        Verification.Clear();
        ResetAccount.IsVisible = false;
        _resetServer = null;
        ResetAccount.Content = CommonText.Disconnect;
    }

    private async Task<SecretMaterial?> RequestCodeAsync(CredentialPanelRequest request, CancellationToken token)
    {
        var pending = new TaskCompletionSource<SecretMaterial?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (!ReferenceEquals(_request, request) || !request.IsCurrent || token.IsCancellationRequested || !StoreEditor.IsVisible)
            {
                pending.TrySetResult(null);
                return;
            }

            // Only the code and cancel controls are active. Complete the same
            // interactive login so an email challenge cannot be regenerated.
            _challenge = pending;
            EnrollmentFields.IsEnabled = MasterRow.IsVisible = SetupHint.IsVisible = ResetAccount.IsVisible = false;
            DetailContent.IsEnabled = VerificationRow.IsVisible = true;
            EnrollmentFields.IsVisible = StoreHeading.IsVisible = Back.IsVisible = false;
            VerificationAccount.Text = LoginEmail.Text;
            VerificationHint.Text = WorkspacesText.CredentialVerificationHint;
            SaveStore.Content = CommonText.Continue;
            Message(string.Empty);
            DetailScroll.ScrollToHome();
            Verification.Focus();
        });
        using var registration = token.Register(() => pending.TrySetResult(null));
        return await pending.Task.ConfigureAwait(false);
    }

    private async void OnResetAccount(object? sender, RoutedEventArgs args)
    {
        if (Manager != CredentialFieldProvider.Bitwarden || Server.SelectedItem is not string server)
        {
            return;
        }

        if (!string.Equals(_resetServer, server, StringComparison.Ordinal))
        {
            _resetServer = server;
            ResetAccount.Content = CommonText.Confirm;
            Message(WorkspacesText.CredentialDisconnectPrompt);
            return;
        }

        await RunAsync(async request =>
        {
            if (_stores is not null && await _stores.DisconnectRegionAsync(server, request.Token) && request.IsCurrent)
            {
                ForgetRegionAccess(server);
                ClearChallenge();
                Message(CommonText.NotConnected);
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialConnectFailed);
            }
        });
    }

    private void StartEnrollment(CredentialStore? existing, CredentialPanelRequest request)
    {
        ClearDetail();
        _enrolling = existing;
        StoreEditor.IsVisible = true;
        StoreHeading.Text = existing is null ? WorkspacesText.CredentialAddStore : CommonText.Connect;
        Breadcrumb.Text = existing?.Name ?? WorkspacesText.CredentialAddStore;
        Provider.IsEnabled = StoreName.IsEnabled = StoreScope.IsEnabled = existing is null;
        StoreScope.SelectedIndex = (existing is null ? request.Owner.HasValue : existing.Owner.HasValue) ? 0 : 1;
        Provider.SelectedIndex = existing is null ? 0 : 3;
        StoreName.Text = existing?.Name;
        ConfigureSource();
        ArrangePanes();
        if (existing is null)
        {
            StoreName.Focus();
        }
        else
        {
            LoginEmail.Focus();
        }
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
        ClearChallenge();
        Master.Clear();
        LoginEmail.Clear();
        SourceInput.Clear();
        VerificationRow.IsVisible = false;
        OneAccount.ItemsSource = null;
        Server.IsEnabled = !BitwardenAccount.TryParse(_enrolling?.Source ?? string.Empty, out var server, out _);
        Server.SelectedIndex = server is BitwardenAccount.Europe ? 1 : 0;
        StoreName.PlaceholderText = ProviderName(Manager);
        var missing = Manager is { } provider && _stores?.IsInstalled(provider) != true;
        SourceRow.IsVisible = Browse.IsVisible = !missing && Manager == CredentialFieldProvider.KeePassXc;
        OneAccountRow.IsVisible = !missing && Manager == CredentialFieldProvider.OnePassword;
        BitwardenAccountRow.IsVisible = !missing && Manager == CredentialFieldProvider.Bitwarden;
        MasterRow.IsVisible = SourceRow.IsVisible || BitwardenAccountRow.IsVisible;
        EnrollmentQuick.Configure(BitwardenAccountRow.IsVisible ? _stores : null, _request?.Owner, null, Master, MasterLabel);
        Prompt(Master, MasterLabel, SourceRow.IsVisible ? ConnectionsText.CredentialKindPassphrase : WorkspacesText.CredentialMasterPassword);
        Prompt(SourceInput, SourceLabel, CommonText.File);
        SetupHint.Text = _stores?.CanPersist != true ? ConnectionsText.CredentialStorageUnavailable
            : missing ? WorkspacesText.CredentialToolMissing
            : Manager switch
            {
                CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialVaultBrowse,
                CredentialFieldProvider.OnePassword => WorkspacesText.CredentialAccountHint,
                CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeepassChoose,
                CredentialFieldProvider.KeePassBrowser => WorkspacesText.CredentialPairHint,
                _ => string.Empty,
            };
        SetupHint.IsVisible = !string.IsNullOrEmpty(SetupHint.Text);
        ToolsRow.IsVisible = missing;
        SaveStore.IsEnabled = _stores?.CanPersist == true && !missing;
        SaveStore.Content = Manager is null ? CommonText.Save : CommonText.Connect;
        Message(string.Empty);
    }

    private void OnRetryTool(object? sender, RoutedEventArgs args) => ConfigureSource();

    private async void OnSetupTool(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var destination = Manager switch
        {
            CredentialFieldProvider.Bitwarden => "https://bitwarden.com/help/cli/",
            CredentialFieldProvider.OnePassword => "https://www.1password.dev/cli/app-integration",
            _ => "https://keepassxc.org/download/",
        };
        if (!await PlatformLauncher.OpenAsync(new Uri(destination), TopLevel.GetTopLevel(this)) && request.IsCurrent)
        {
            Message(CommonText.Unavailable);
        }
    });

    private async void OnLoadAccounts(object? sender, RoutedEventArgs args) => await RunAsync(LoadAccountsAsync);

    private async Task LoadAccountsAsync(CredentialPanelRequest request)
    {
        var accounts = _stores is null ? [] : await _stores.AccountsAsync(request.Token);
        if (!request.IsCurrent)
        {
            return;
        }

        OneAccount.ItemsSource = accounts;
        OneAccount.SelectedIndex = accounts.Count == 1 ? 0 : -1;
        if (accounts.Count == 0)
        {
            ToolsRow.IsVisible = true;
            Message(WorkspacesText.CredentialAccountHint);
        }
        else
        {
            ToolsRow.IsVisible = false;
            OneAccount.Focus();
        }
    }

    private void OnVerificationKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter && _challenge is not null)
        {
            args.Handled = true;
            OnSaveStore(sender, args);
        }
    }

    private async void OnSaveStore(object? sender, RoutedEventArgs args)
    {
        if (_challenge is { } pending)
        {
            if (Verification.Text is not { Length: >= 6 and <= 8 } digits || !digits.All(char.IsAsciiDigit))
            {
                Message(ConnectionsText.CredentialDraftIncomplete);
                Verification.Focus();
                Verification.SelectAll();
                return;
            }
            if (TakeSecret(Verification) is { } answer)
            {
                if (!pending.TrySetResult(answer))
                {
                    answer.Dispose();
                }
                DetailContent.IsEnabled = false;
                Message(CommonText.LoadingEllipsis);
            }

            return;
        }

        await RunAsync(EnrollAsync);
    }

    private async Task EnrollAsync(CredentialPanelRequest request)
    {
        var name = string.IsNullOrWhiteSpace(StoreName.Text) ? ProviderName(Manager) : StoreName.Text.Trim();
        var global = StoreScope.SelectedIndex == 1;
        if (_stores is not { CanPersist: true } stores || StoreScope.SelectedIndex < 0
            || _enrolling is null && _sources.Any(row => row.Store?.Owner.HasValue == !global && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            Message(WorkspacesText.CredentialStoreError);
            return;
        }

        if (Manager == CredentialFieldProvider.OnePassword && OneAccount.SelectedItem is null)
        {
            await LoadAccountsAsync(request);
            if (!request.IsCurrent || OneAccount.SelectedItem is null)
            {
                return;
            }
        }

        var source = Manager switch
        {
            CredentialFieldProvider.Bitwarden => _enrolling is { Source.Length: > 0 } pinned
                ? pinned.Source : Server.SelectedItem as string ?? string.Empty,
            CredentialFieldProvider.OnePassword => (OneAccount.SelectedItem as CredentialAccount)?.Id ?? string.Empty,
            CredentialFieldProvider.KeePassXc => SourceInput.Text?.Trim() ?? string.Empty,
            _ => string.Empty,
        };
        var email = LoginEmail.Text?.Trim() ?? string.Empty;
        if (Manager is not null && Manager != CredentialFieldProvider.KeePassBrowser && source.Length == 0
            || BitwardenAccountRow.IsVisible && !email.Contains('@', StringComparison.Ordinal)
            || MasterRow.IsVisible && string.IsNullOrEmpty(Master.Text))
        {
            Message(ConnectionsText.CredentialDraftIncomplete);
            return;
        }

        var method = EnrollmentQuick.Selection;
        if (!EnrollmentQuick.TryTakePin(Message, out var digits))
        {
            return;
        }
        using var pin = digits;
        using var password = TakeSecret(Master);
        ClearChallenge();
        using var result = Manager is { } provider
            ? await stores.DiscoverAsync(request.Owner, _enrolling, new(provider, source, string.Empty, email)
            {
                RequestCode = ct => RequestCodeAsync(request, ct),
            }, password, null, null, request.Token) : null;
        if (!request.IsCurrent)
        {
            return;
        }

        var canceled = _cancelCode;
        ClearChallenge();
        MasterRow.IsVisible = Manager is CredentialFieldProvider.Bitwarden or CredentialFieldProvider.KeePassXc;
        SetupHint.IsVisible = !string.IsNullOrEmpty(SetupHint.Text);
        if (canceled)
        {
            Message(string.Empty);
            return;
        }
        if (result is not null && result.Status != CredentialDiscoveryStatus.Success)
        {
            ResetAccount.IsVisible = result.Status == CredentialDiscoveryStatus.AccountChanged && Manager == CredentialFieldProvider.Bitwarden;
            Message(DiscoveryError(result.Status));
            return;
        }

        var pairing = Manager == CredentialFieldProvider.KeePassBrowser ? result?.Session : null;
        var added = _enrolling is { Source.Length: > 0 } ? _enrolling : _enrolling is { } legacy
            ? await stores.EnrollBitwardenAsync(request.Owner, legacy, result!.Source, request.Token)
            : await stores.AddStoreAsync(request.Owner, global, name, Manager, result?.Source ?? source, pairing, request.Token);
        if (!request.IsCurrent)
        {
            return;
        }

        if (added is null)
        {
            Message(WorkspacesText.CredentialStoreError);
            return;
        }

        var quickSaved = true;
        if (method != QuickUnlockMethod.Off && result is not null)
        {
            quickSaved = await stores.EnableQuickUnlockAsync(request.Owner, added, result, method, pin, request.Token);
            if (!request.IsCurrent)
            {
                return;
            }
        }
        RememberAccess(added, result?.Session, password);
        await RefreshAsync(request);
        if (request.IsCurrent && _sources.FirstOrDefault(row => row.Store == added) is { } created)
        {
            _manage = true;
            ChangeFilter(created, false);
            if (created.Bitwarden)
            {
                await LoadVaultAsync(request, added);
                if (!quickSaved && request.IsCurrent)
                {
                    Message(WorkspacesText.CredentialQuickSaveFailed);
                }
            }
            else if (result is not null)
            {
                ShowDirectory(created, result.Entries);
            }
        }
    }
}
