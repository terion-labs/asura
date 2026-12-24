using System.Text;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class BitwardenUnlockOptions : UserControl
{
    private WorkspaceCredentials? _stores;
    private CredentialStore? _store;
    private WorkspaceId? _workspace;
    private TextBox? _password;
    private TextBlock? _label;

    public BitwardenUnlockOptions() => InitializeComponent();

    private sealed record Choice(QuickUnlockMethod Method, string Label)
    {
        public override string ToString() => Label;
    }

    internal QuickUnlockMethod Active { get; private set; }
    internal QuickUnlockMethod Selection => !IsVisible ? QuickUnlockMethod.Off : Active != QuickUnlockMethod.Off ? Active
        : (Method.SelectedItem as Choice)?.Method ?? QuickUnlockMethod.Off;

    internal string? BiometricLabel => SensorLabel.Text;
    internal event EventHandler? Submitted;

    internal void Configure(WorkspaceCredentials? stores, WorkspaceId? workspace, CredentialStore? store, TextBox password, TextBlock label, bool separateActions = false)
    {
        var active = store is null ? QuickUnlockMethod.Off : stores?.QuickMethod(workspace, store) ?? QuickUnlockMethod.Off;
        if (IsVisible && _stores == stores && _store == store && _workspace == workspace && Active == active)
        {
            return;
        }

        Reset();
        if (stores is null)
        {
            return;
        }

        _stores = stores;
        _workspace = workspace;
        _store = store;
        _password = password;
        _label = label;
        var sensor = stores.BiometricMethod;
        if (active == QuickUnlockMethod.Biometric && sensor is null)
        {
            stores.ForgetQuickUnlock(workspace, store!);
            active = QuickUnlockMethod.Off;
        }
        Active = active;
        IsVisible = true;
        Setup.IsVisible = password.IsVisible = label.IsVisible = active == QuickUnlockMethod.Off;
        Fallback.IsVisible = !separateActions && !Setup.IsVisible;
        Sensor.IsVisible = !separateActions && active == QuickUnlockMethod.Biometric;
        SensorLabel.Text = sensor is null ? string.Empty : ShellText.LockUnlockWith(sensor);
        List<Choice> methods = [new(QuickUnlockMethod.Off, CommonText.Off), new(QuickUnlockMethod.Pin, WorkspacesText.CredentialPin)];
        if (sensor is not null)
        {
            methods.Add(new(QuickUnlockMethod.Biometric, sensor));
        }
        methods.Add(new(QuickUnlockMethod.KeepUnlocked, WorkspacesText.CredentialKeepUnlocked));
        Method.ItemsSource = methods;
        Method.SelectedIndex = 0;
        UpdateInputs();
    }

    internal void Reset()
    {
        if (_password is not null && _label is not null)
        {
            _password.IsVisible = _label.IsVisible = true;
        }
        _password = null;
        _label = null;
        _store = null;
        _workspace = null;
        _stores = null;
        IsVisible = false;
        Active = QuickUnlockMethod.Off;
        Pin.Clear();
        Repeat.Clear();
    }

    private void OnMethod(object? sender, SelectionChangedEventArgs args)
    {
        UpdateInputs();
        if (Digits.IsEffectivelyVisible)
        {
            Pin.Focus();
        }
    }

    private void UpdateInputs()
    {
        Pin.Clear();
        Repeat.Clear();
        var persistent = Selection == QuickUnlockMethod.Biometric && _stores?.SupportsPersistentBiometrics == true;
        MethodLabel.Text = persistent || Selection == QuickUnlockMethod.Off
            ? WorkspacesText.CredentialUnlockMethod : WorkspacesText.CredentialQuickUnlock;
        Hint.Text = persistent ? WorkspacesText.CredentialTouchHint : WorkspacesText.CredentialQuickHint;
        Hint.IsVisible = Setup.IsVisible && Selection != QuickUnlockMethod.Off;
        Digits.IsVisible = Selection == QuickUnlockMethod.Pin;
        Repeat.IsVisible = Setup.IsVisible;
        PinLabel.Text = Setup.IsVisible ? WorkspacesText.CredentialQuickPin : ShellText.LockPinLabel;
        AutomationProperties.SetName(Pin, PinLabel.Text);
    }

    internal bool TryTakePin(Action<string> error, out SecretMaterial? pin)
    {
        pin = null;
        if (Selection != QuickUnlockMethod.Pin)
        {
            return true;
        }
        if (Pin.Text is not { Length: >= 6 and <= 12 } text || !text.All(char.IsAsciiDigit))
        {
            error(Setup.IsVisible ? WorkspacesText.CredentialQuickPin : ShellText.LockPinRefused);
            return false;
        }
        if (Setup.IsVisible && !string.Equals(text, Repeat.Text, StringComparison.Ordinal))
        {
            Repeat.Clear();
            error(ShellText.LockPinMismatch);
            return false;
        }

        pin = SecretMaterial.TakeOwnership(Encoding.ASCII.GetBytes(text));
        Pin.Clear();
        Repeat.Clear();
        return true;
    }

    internal void FocusUnlock(Control action)
    {
        if (Active == QuickUnlockMethod.Pin)
        {
            Pin.Focus();
        }
        else
        {
            action.Focus();
        }
    }

    private void OnFallback(object? sender, RoutedEventArgs args) => UseMasterPassword();

    internal void UseMasterPassword()
    {
        if (_stores is not null && _store is not null && _password is not null && _label is not null)
        {
            var password = _password;
            _stores.ForgetQuickUnlock(_workspace, _store);
            Configure(_stores, _workspace, _store, password, _label);
            password.Focus();
        }
    }

    private void OnPinKey(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            args.Handled = true;
            if (ReferenceEquals(sender, Pin) && Repeat.IsVisible)
            {
                Repeat.Focus();
            }
            else
            {
                Submitted?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
