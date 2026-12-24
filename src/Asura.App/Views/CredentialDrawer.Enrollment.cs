using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Common;

namespace Asura.App.Views;

internal sealed record CredentialManagerChoice(int Index, Symbol Icon, string Name, string Description, string Status)
{
    public string Summary => string.Join(" · ", new[] { Description, Status }.Where(part => part.Length > 0));
}

public sealed partial class CredentialDrawer
{
    private string _suggested = string.Empty;

    private CredentialStore? _enrolling;
    private TaskCompletionSource<SecretMaterial?>? _challenge;
    private bool _cancelCode;
    private bool _codeSent;
    private bool CodePending => _challenge is { Task.IsCompleted: false };
    private WorkspaceCredential? _enrollFor;

    // No choice yet: the step lists the password managers instead of a form.
    private bool Choosing => StoreEditor.IsVisible && _enrolling is null && Provider.SelectedIndex < 0;

    private string EnrollmentTitle => Choosing ? WorkspacesText.CredentialConnectTitle
        : Manager is null ? PlatformTerms.SecretStore : WorkspacesText.CredentialConnectNamed(ManagerName(Manager));

    private void ClearChallenge()
    {
        var challengeActive = _challenge is not null;
        _challenge?.TrySetResult(null);
        _challenge = null;
        _cancelCode = false;
        EnrollmentFields.IsEnabled = EnrollmentFields.IsVisible = true;
        VerificationAccount.Text = VerificationHint.Text = string.Empty;
        if (challengeActive)
        {
            SaveStore.Content = WorkspacesText.CredentialConnect;
            CancelStore.Content = _enrolling is null ? CommonText.Back : CommonText.Cancel;
            Back.IsVisible = true;
            SetTitle(EnrollmentTitle);
        }
        VerificationRow.IsVisible = false;
        Verification.Clear();
        ResetAccount.IsVisible = false;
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
            EnrollmentFields.IsVisible = Back.IsVisible = false;
            UpdateWaiting();
            SetTitle(WorkspacesText.CredentialVerificationTitle);
            VerificationAccount.Text = LoginEmail.Text;
            VerificationHint.Text = WorkspacesText.CredentialVerificationHint + Environment.NewLine + WorkspacesText.CredentialKeepPanel;
            SaveStore.Content = WorkspacesText.CredentialVerify;
            CancelStore.Content = CommonText.Cancel;
            Message(string.Empty);
            DetailScroll.ScrollToHome();
            Verification.Focus(_navigation);
        });
        using var registration = token.Register(() => pending.TrySetResult(null));
        return await pending.Task.ConfigureAwait(false);
    }

    private void OnResetAccount(object? sender, RoutedEventArgs args)
    {
        if (Manager != CredentialFieldProvider.Bitwarden || Server.SelectedItem is not string server)
        {
            return;
        }

        Ask(ResetAccount, WorkspacesText.CredentialSignOutQuestion, WorkspacesText.CredentialSignOutAction, () => _ = RunAsync(async request =>
        {
            Wait(WorkspacesText.CredentialBitwarden);
            if (_stores is not null && await _stores.DisconnectRegionAsync(server, Work) && request.IsCurrent)
            {
                ForgetRegionAccess(server);
                ClearChallenge();
                Message(WorkspacesText.CredentialSignOutDone);
            }
            else if (request.IsCurrent)
            {
                Message(WorkspacesText.CredentialSignOutFailed);
            }
        }));
    }

    private void StartEnrollment(CredentialStore? existing, CredentialPanelRequest request)
    {
        ClearDetail();
        _enrolling = existing;
        StoreEditor.IsVisible = true;
        Provider.IsEnabled = StoreName.IsEnabled = StoreScope.IsEnabled = existing is null;
        StoreScope.SelectedIndex = (existing is null ? request.Owner.HasValue : existing.Owner.HasValue) ? 0 : 1;
        Provider.SelectedIndex = existing is null ? -1 : 3;
        StoreName.Text = existing?.Name;
        _suggested = string.Empty;
        ConfigureSource();
        ArrangePanes();
        FocusEnrollment();
    }

    private void OnChooseManager(object? sender, RoutedEventArgs args)
    {
        if (sender is Button { DataContext: CredentialManagerChoice choice } && Choosing)
        {
            Provider.SelectedIndex = choice.Index;
            UpdateLayout();
            FocusEnrollment();
        }
    }

    private void OnProvider(object? sender, SelectionChangedEventArgs args)
    {
        if (_request is not null && StoreEditor.IsVisible)
        {
            ConfigureSource();
        }
    }

    // What Asura already knows. Nothing here asks a password manager.
    private CredentialManagerChoice[] ManagerChoices()
    {
        CredentialManagerChoice Choice(int index, CredentialFieldProvider provider, string description) =>
            new(index, CredentialStoreRow.ProviderIcon(provider), ProviderName(provider), description,
                _stores?.IsInstalled(provider) == true ? WorkspacesText.CredentialInstalled : WorkspacesText.CredentialNeedsSetup);
        return
        [
            Choice(2, CredentialFieldProvider.OnePassword, WorkspacesText.CredentialAboutOnePassword),
            Choice(3, CredentialFieldProvider.Bitwarden, WorkspacesText.CredentialAboutBitwarden),
            Choice(4, CredentialFieldProvider.KeePassBrowser, WorkspacesText.CredentialAboutBrowser),
            Choice(1, CredentialFieldProvider.KeePassXc, WorkspacesText.CredentialAboutDatabase),
            new(0, CredentialStoreRow.ProviderIcon(null), PlatformTerms.SecretStore, WorkspacesText.CredentialAboutLocal, string.Empty),
        ];
    }

    // The name only has to tell two of the same kind apart, so it starts filled in.
    private void SuggestName()
    {
        if (_enrolling is not null || !string.IsNullOrWhiteSpace(StoreName.Text) && !string.Equals(StoreName.Text, _suggested, StringComparison.Ordinal))
        {
            return;
        }

        var name = ManagerName(Manager);
        _suggested = Choosing ? string.Empty : Enumerable.Range(1, _sources.Length + 1)
            .Select(number => number == 1 ? name : name + " " + number.ToString(System.Globalization.CultureInfo.CurrentCulture))
            .First(candidate => !_sources.Any(row => string.Equals(row.Name, candidate, StringComparison.OrdinalIgnoreCase)));
        StoreName.Text = _suggested;
    }

    private void FocusEnrollment()
    {
        Control target = Choosing ? Managers.GetVisualDescendants().OfType<Button>().FirstOrDefault() ?? (Control)CancelStore
            : MasterRow.IsVisible && !string.IsNullOrEmpty((BitwardenAccountRow.IsVisible ? LoginEmail : SourceInput).Text) ? Master
            : BitwardenAccountRow.IsVisible ? LoginEmail : SourceRow.IsVisible ? Browse : OneAccountRow.IsVisible ? LoadAccounts
            : SetupTool.IsEffectivelyVisible ? SetupTool : SaveStore;
        target.Focus(_navigation);
    }

    private void ConfigureSource()
    {
        ClearChallenge();
        var choosing = Choosing;
        Chooser.IsVisible = choosing;
        Managers.ItemsSource = choosing ? ManagerChoices() : null;
        Chooser.IsEnabled = _stores?.CanPersist == true;
        EnrollmentFields.IsVisible = SaveStore.IsVisible = !choosing;
        CancelStore.Content = _enrolling is null && !choosing ? CommonText.Back : CommonText.Cancel;
        SetTitle(EnrollmentTitle);
        ArrangePanes();
        SuggestName();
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
        EnrollmentQuick.Configure(BitwardenAccountRow.IsVisible ? _stores : null, _request?.Owner, _enrolling is { Source.Length: > 0 } ? _enrolling : null, Master, MasterField, master: true);
        Prompt(Master, MasterField, SourceRow.IsVisible ? WorkspacesText.CredentialPassphrase : WorkspacesText.CredentialMasterPassword);
        Prompt(SourceInput, SourceRow, WorkspacesText.CredentialFile);
        SetupHint.Text = _stores?.CanPersist != true ? WorkspacesText.CredentialCantSave(PlatformTerms.SecretStore)
            : missing ? MissingTool(Manager)
            : Manager switch
            {
                CredentialFieldProvider.Bitwarden => WorkspacesText.CredentialNeverSaved,
                CredentialFieldProvider.OnePassword => WorkspacesText.CredentialAccountHint,
                CredentialFieldProvider.KeePassXc => WorkspacesText.CredentialKeepassChoose,
                CredentialFieldProvider.KeePassBrowser => WorkspacesText.CredentialPairHint,
                _ when choosing => string.Empty,
                _ => WorkspacesText.CredentialAboutLocal,
            };
        SetupHint.IsVisible = !string.IsNullOrEmpty(SetupHint.Text);
        ToolsRow.IsVisible = missing;
        SaveStore.IsEnabled = _stores?.CanPersist == true && !missing;
        SaveStore.Content = Manager is null ? CommonText.Save : WorkspacesText.CredentialConnect;
        Message(string.Empty);
        _draft = Draft;
    }

    private string ReenterMaster => Manager == CredentialFieldProvider.KeePassXc
        ? WorkspacesText.CredentialReenterPassphrase : WorkspacesText.CredentialReenterPassword;

    private void OnRetryTool(object? sender, RoutedEventArgs args)
    {
        ConfigureSource();
        if (ToolsRow.IsVisible)
        {
            Message(WorkspacesText.CredentialStillMissing(ManagerName(Manager)));
        }
    }

    private async void OnSetupTool(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        var destination = (StoreEditor.IsVisible ? Manager : _missing) switch
        {
            CredentialFieldProvider.Bitwarden => "https://bitwarden.com/help/cli/",
            CredentialFieldProvider.OnePassword => "https://www.1password.dev/cli/app-integration",
            _ => "https://keepassxc.org/download/",
        };
        if (!await PlatformLauncher.OpenAsync(new Uri(destination), TopLevel.GetTopLevel(this)) && request.IsCurrent)
        {
            Message(WorkspacesText.CredentialOpenFailed);
        }
    });

    private async void OnLoadAccounts(object? sender, RoutedEventArgs args) => await RunAsync(LoadAccountsAsync);

    private async Task LoadAccountsAsync(CredentialPanelRequest request)
    {
        Wait(WorkspacesText.CredentialOnePassword);
        var accounts = _stores is null ? [] : await _stores.AccountsAsync(Work);
        if (!request.IsCurrent)
        {
            return;
        }

        OneAccount.ItemsSource = accounts;
        OneAccount.SelectedIndex = accounts.Count == 1 ? 0 : -1;
        if (accounts.Count == 0)
        {
            ToolsRow.IsVisible = true;
            Message(WorkspacesText.CredentialNoAccounts);
        }
        else
        {
            ToolsRow.IsVisible = false;
            if (accounts.Count > 1)
            {
                Refuse(OneAccount, WorkspacesText.CredentialNeedAccount);
            }
        }
    }

    private async void OnSaveStore(object? sender, RoutedEventArgs args)
    {
        if (_challenge is { } pending)
        {
            if (Verification.Text is not { Length: >= 6 and <= 8 } digits || !digits.All(char.IsAsciiDigit))
            {
                Refuse(Verification, WorkspacesText.CredentialNeedDigits);
                Verification.Focus(_navigation);
                Verification.SelectAll();
                return;
            }
            if (TakeSecret(Verification) is { } answer)
            {
                if (!pending.TrySetResult(answer))
                {
                    answer.Dispose();
                }
                _codeSent = true;
                DetailContent.IsEnabled = false;
                UpdateWaiting();
            }

            return;
        }

        await RunAsync(EnrollAsync);
    }

    private async Task EnrollAsync(CredentialPanelRequest request)
    {
        var name = string.IsNullOrWhiteSpace(StoreName.Text) ? ProviderName(Manager) : StoreName.Text.Trim();
        var global = StoreScope.SelectedIndex == 1;
        if (_stores is not { CanPersist: true } stores || StoreScope.SelectedIndex < 0)
        {
            Message(WorkspacesText.CredentialCantSave(PlatformTerms.SecretStore));
            return;
        }

        if (_enrolling is null && _sources.Any(row => row.Store?.Owner.HasValue == !global && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            Refuse(StoreName, WorkspacesText.CredentialNameTaken(name));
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
        if (SourceRow.IsVisible && source.Length == 0)
        {
            Refuse(SourceInput, WorkspacesText.CredentialNeedDatabase);
            return;
        }
        if (OneAccountRow.IsVisible && source.Length == 0)
        {
            Refuse(OneAccount, WorkspacesText.CredentialNeedAccount);
            return;
        }
        if (BitwardenAccountRow.IsVisible && !email.Contains('@', StringComparison.Ordinal))
        {
            Refuse(LoginEmail, WorkspacesText.CredentialNeedEmail);
            return;
        }
        if (MasterRow.IsVisible && string.IsNullOrEmpty(Master.Text))
        {
            Refuse(Master, BitwardenAccountRow.IsVisible ? WorkspacesText.CredentialNeedMaster : WorkspacesText.CredentialNeedPassphrase);
            return;
        }

        var method = EnrollmentQuick.Selection;
        if (!EnrollmentQuick.TryTakePin(out var digits))
        {
            return;
        }
        using var pin = digits;
        using var password = TakeSecret(Master);
        ClearChallenge();
        _codeSent = _usedQuick = false;
        Wait(Manager is null ? null : ManagerName(Manager));
        using var result = Manager is { } provider
            ? await stores.DiscoverAsync(request.Owner, _enrolling, new(provider, source, string.Empty, email)
            {
                RequestCode = ct => RequestCodeAsync(request, ct),
            }, password, null, null, Work) : null;
        if (!request.IsCurrent)
        {
            return;
        }

        var canceled = _cancelCode;
        var asked = _challenge is not null;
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
            // The password left its field when the sign-in began.
            var problem = result.Status == CredentialDiscoveryStatus.UnlockFailed && _codeSent ? WorkspacesText.CredentialCodeRefused
                : result.Status == CredentialDiscoveryStatus.Unavailable && asked ? WorkspacesText.CredentialCodeExpired
                : DiscoveryError(result.Status, Manager);
            if (result.Status == CredentialDiscoveryStatus.UnlockFailed && MasterRow.IsVisible)
            {
                Refuse(Master, problem);
                return;
            }

            Message(problem);
            if (MasterRow.IsVisible && !Work.IsCancellationRequested)
            {
                Refuse(Master, ReenterMaster);
            }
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
            Message(WorkspacesText.CredentialConnectSaveFailed);
            if (MasterRow.IsVisible)
            {
                Refuse(Master, ReenterMaster);
            }
            return;
        }

        var quickSaved = true;
        if (method != QuickUnlockMethod.Off && result is not null)
        {
            quickSaved = await stores.EnableQuickUnlockAsync(request.Owner, added, result, method, pin, Work);
            if (!request.IsCurrent)
            {
                return;
            }
        }
        var reviewed = _enrollFor;
        var picking = !_manage && PickerOrigin(request) is not null;
        RememberAccess(added, result?.Session, password);
        await RefreshAsync(request);
        if (!request.IsCurrent || _sources.FirstOrDefault(row => row.Store == added) is not { } created)
        {
            return;
        }

        if (reviewed is not null)
        {
            // Signing in was a detour from this login. The fill still needs its own approval.
            StartReview(reviewed);
        }
        else if (picking && created.Store?.Provider != CredentialFieldProvider.KeePassXc)
        {
            ShowLibrary();
            await LoadOpenStoresAsync(request);
        }
        else
        {
            _returnToViewer = false;
            _manage |= !picking;
            ChangeFilter(_manage ? created : null, false);
            if (created.Bitwarden)
            {
                await LoadVaultAsync(request, added);
            }
            else if (result is not null)
            {
                ShowDirectory(created, result.Entries);
            }
        }

        if (!quickSaved && request.IsCurrent)
        {
            Message(WorkspacesText.CredentialQuickSaveFailed);
        }
    }
}
