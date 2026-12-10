using System.ComponentModel;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Core;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

/// <summary>
/// Edits the network connection the settings page has open. The page's view
/// model owns the draft, the vault, and the test route; this window is its
/// frame, and it closes itself when the draft is gone — saved, discarded, or
/// deleted from under it.
/// </summary>
public sealed partial class NetworkConnectionEditorDialog : DialogWindow
{
    private bool _closing;

    public NetworkConnectionEditorDialog()
    {
        InitializeComponent();
    }

    public NetworkConnectionEditorDialog(NetworkSettingsViewModel settings)
        : this()
    {
        DataContext = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    private NetworkSettingsViewModel? ViewModel => DataContext as NetworkSettingsViewModel;

    /// <summary>
    /// Adds a route, as a sheet over <paramref name="window"/>. The Routes
    /// list adds a shared one; a workspace's Network settings add one for
    /// that workspace, its <paramref name="owner"/>.
    /// </summary>
    public static async Task AddAsync(
        NetworkSettingsViewModel settings,
        WorkspaceId? owner,
        Window window)
    {
        settings.BeginCreateProfile(owner);
        await ShowAsync(settings, window);
    }

    public static async Task EditAsync(
        NetworkSettingsViewModel settings,
        NetworkConnectionProfileItemViewModel route,
        Window window)
    {
        // The draft exists before the vault is asked for its credential
        // list, so the dialog opens at once and fills in as the list arrives.
        var editing = settings.BeginEditProfileAsync(route, CancellationToken.None);
        await ShowAsync(settings, window);
        await editing;
    }

    /// <summary>
    /// Deletes a route after asking. A route's credentials go with it: every
    /// other definition asks first, so this one does too.
    /// </summary>
    public static async Task<bool> DeleteAsync(
        NetworkSettingsViewModel settings,
        NetworkConnectionProfileItemViewModel route,
        Window window) =>
        await Confirmations.DefinitionDelete(DeletableDefinition.Route, route.Name).ShowDialog<bool>(window)
        && await settings.DeleteProfileAsync(route, CancellationToken.None);

    private static async Task ShowAsync(NetworkSettingsViewModel settings, Window window)
    {
        if (settings.HasProfileEditor)
        {
            await new NetworkConnectionEditorDialog(settings).ShowDialog(window);
        }
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        viewModel.PropertyChanged += OnSettingsPropertyChanged;
        if (!viewModel.HasProfileEditor)
        {
            Close();
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        _closing = true;
        // The window is going regardless — the host closed it, or Escape did.
        // The draft must not outlive it, or the page would refuse to open the
        // next one until this invisible one was cancelled.
        if (ViewModel is { HasProfileEditor: true } viewModel)
        {
            _ = viewModel.CancelProfileEditAsync(CancellationToken.None).AsTask();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            viewModel.PropertyChanged -= OnSettingsPropertyChanged;
        }

        base.OnClosed(e);
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _ = sender;
        if (!_closing
            && string.Equals(
                e.PropertyName,
                nameof(NetworkSettingsViewModel.HasProfileEditor),
                StringComparison.Ordinal)
            && ViewModel?.HasProfileEditor == false)
        {
            _closing = true;
            Close();
        }
    }

    private async void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ViewModel is { HasProfileEditor: true } viewModel)
        {
            await viewModel.CancelProfileEditAsync(CancellationToken.None);
        }
        else if (!_closing)
        {
            Close();
        }
    }

    private async void OnSaveProfileClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        // Checked here, in the form, so the message lands under the field it
        // is about and everything typed stays where it was.
        FieldValidation.Clear(this);
        if (viewModel.ProfileEditor is { IsValid: false, InvalidFieldName: { } field } editor
            && FieldValidation.Show(ContentRoot, field, editor.ValidationMessage))
        {
            return;
        }

        // A failure that names no field on screen is reported by the save.
        await viewModel.SaveProfileAsync(CancellationToken.None);
    }

    private async void OnTestProfileClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ViewModel is { } viewModel)
        {
            await viewModel.TestProfileAsync(CancellationToken.None);
        }
    }

    private void OnAddCredentialRequested(object? sender, NetworkCredentialTarget target)
    {
        _ = sender;
        ViewModel?.ProfileEditor?.BeginCredentialDraft(target);
    }

    private async void OnStoreCredentialClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ViewModel is { } viewModel)
        {
            await viewModel.StoreCredentialAsync(CancellationToken.None);
        }
    }

    private void OnCancelCredentialDraftClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel?.ProfileEditor?.CloseCredentialDraft();
    }
}
