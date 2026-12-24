using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class CredentialPickerSource : UserControl
{
    public CredentialPickerSource()
    {
        InitializeComponent();
        Quick.Submitted += (_, _) => Requested?.Invoke(this, EventArgs.Empty);
    }

    private string _origin = string.Empty;
    private string _locked = string.Empty;

    internal CredentialStore Store { get; private set; } = null!;
    internal event EventHandler? Requested;
    internal bool Expanded => Form.IsVisible;
    internal BitwardenUnlockOptions Options => Quick;
    internal TextBox Secret => Password;

    internal void Configure(CredentialStoreRow row, string provider, bool first)
    {
        Row.BorderThickness = first ? default : new(0, 1, 0, 0);
        Store = row.Store!;
        _locked = row.LockState;
        Tile.Symbol = row.Icon;
        SourceName.Text = row.Name;
        _origin = string.Equals(row.Name, provider, StringComparison.OrdinalIgnoreCase)
            ? string.Empty : provider;
    }

    internal void ShowState(bool open, bool managed, QuickUnlockMethod method, string? sensor, bool noMatch, bool connect, bool single)
    {
        var status = connect ? WorkspacesText.CredentialSignedOut : open ? WorkspacesText.CredentialUnlocked
            : managed ? WorkspacesText.CredentialNotChecked : _locked;
        var hint = noMatch ? WorkspacesText.CredentialNoSiteLogin : method switch
        {
            QuickUnlockMethod.Biometric => sensor,
            QuickUnlockMethod.Pin => WorkspacesText.CredentialPin,
            _ => null,
        };
        State.Text = string.Join(" · ", new[] { _origin, status, hint }.Where(part => !string.IsNullOrEmpty(part)));
        ToggleLabel.Text = Expanded ? CommonText.Cancel : open ? WorkspacesText.CredentialLockAction
            : connect ? WorkspacesText.CredentialSignIn : managed ? WorkspacesText.CredentialCheck : WorkspacesText.CredentialUnlock;
        var primary = single && !open && !Expanded;
        Toggle.Classes.Set("PrimaryButton", primary);
        Toggle.Classes.Set("SecondaryButton", !primary && !open);
        Toggle.Classes.Set("TextButton", open);
        AutomationProperties.SetName(Toggle, ToggleLabel.Text + " · " + SourceName.Text);
    }

    internal void BeginUnlock(WorkspaceCredentials stores, WorkspaceId? workspace)
    {
        var bitwarden = Store.Provider == CredentialFieldProvider.Bitwarden;
        PasswordField.Label = bitwarden ? WorkspacesText.CredentialMasterPassword : WorkspacesText.CredentialPassphrase;
        Quick.Configure(bitwarden ? stores : null, workspace, Store, Password, PasswordField);
        Form.IsVisible = true;
        Report(string.Empty);
    }

    internal void FocusAction(NavigationMethod method) => Toggle.Focus(method);

    internal void FocusInput(NavigationMethod method)
    {
        if (Password.IsVisible)
        {
            Password.Focus();
        }
        else
        {
            Quick.FocusUnlock(Submit, method);
        }
    }

    internal void Reset()
    {
        Form.IsVisible = false;
        Password.Clear();
        Quick.Reset();
        Report(string.Empty);
    }

    internal void Report(string text)
    {
        Feedback.Text = text;
        Feedback.IsVisible = text.Length > 0;
    }

    private void OnToggle(object? sender, RoutedEventArgs args)
    {
        if (Expanded)
        {
            Reset();
            Canceled?.Invoke(this, EventArgs.Empty);
            return;
        }
        Requested?.Invoke(this, EventArgs.Empty);
    }

    internal event EventHandler? Canceled;

    private void OnSubmit(object? sender, RoutedEventArgs args) => Requested?.Invoke(this, EventArgs.Empty);

    private void OnPasswordKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            args.Handled = true;
            Requested?.Invoke(this, EventArgs.Empty);
        }
    }
}
