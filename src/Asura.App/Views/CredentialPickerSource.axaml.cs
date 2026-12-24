using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FluentIcons.Common;

namespace Asura.App.Views;

public sealed partial class CredentialPickerSource : UserControl
{
    public CredentialPickerSource()
    {
        InitializeComponent();
        Quick.Submitted += (_, _) => Requested?.Invoke(this, EventArgs.Empty);
    }

    internal CredentialStore Store { get; private set; } = null!;
    internal event EventHandler? Requested;
    internal bool Expanded => Form.IsVisible;
    internal BitwardenUnlockOptions Options => Quick;
    internal TextBox Secret => Password;

    internal void Configure(CredentialStoreRow row, string provider)
    {
        Store = row.Store!;
        Tile.Symbol = row.Icon;
        SourceName.Text = row.Name;
        Subtitle.Text = string.Equals(row.Name, provider, StringComparison.OrdinalIgnoreCase)
            ? row.Scope : provider + " · " + row.Scope;
    }

    internal void ShowState(bool open, bool managed, QuickUnlockMethod method, string? sensor, bool noMatch, bool connect, bool single)
    {
        var status = connect ? CommonText.NotConnected : open ? WorkspacesText.CredentialUnlocked
            : managed ? WorkspacesText.CredentialManagedExternally : WorkspacesText.CredentialLocked;
        var hint = noMatch ? WorkspacesText.CredentialNoSiteLogin : method switch
        {
            QuickUnlockMethod.Biometric => sensor,
            QuickUnlockMethod.Pin => WorkspacesText.CredentialPin,
            _ => null,
        };
        State.Text = hint is null ? status : status + " · " + hint;
        Indicator.Symbol = open ? Symbol.CheckmarkCircle : method == QuickUnlockMethod.Biometric
            ? Symbol.Fingerprint : managed ? Symbol.Shield : Symbol.LockClosed;
        Indicator.Foreground = open ? Tile.Foreground : State.Foreground;
        ToggleLabel.Text = Expanded ? CommonText.Cancel : open ? WorkspacesText.CredentialLockAction
            : connect ? CommonText.Connect : WorkspacesText.CredentialUnlock;
        var primary = single && !open && !Expanded;
        Toggle.Classes.Set("PrimaryButton", primary);
        Toggle.Classes.Set("SecondaryButton", !primary);
        AutomationProperties.SetName(Toggle, ToggleLabel.Text + " · " + SourceName.Text);
    }

    internal void BeginUnlock(WorkspaceCredentials stores, WorkspaceId? workspace)
    {
        var bitwarden = Store.Provider == CredentialFieldProvider.Bitwarden;
        PasswordLabel.Text = bitwarden ? WorkspacesText.CredentialMasterPassword : ConnectionsText.CredentialKindPassphrase;
        Quick.Configure(bitwarden ? stores : null, workspace, Store, Password, PasswordLabel);
        Form.IsVisible = true;
        Report(string.Empty);
    }

    internal void FocusAction() => Toggle.Focus();

    internal void FocusInput()
    {
        if (Password.IsVisible)
        {
            Password.Focus();
        }
        else
        {
            Quick.FocusUnlock(Submit);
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
