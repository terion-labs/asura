using System.Text;
using Asura.App.Controls;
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
    private LabeledField? _field;

    public BitwardenUnlockOptions() => InitializeComponent();

    private sealed record Choice(QuickUnlockMethod Method, string Label)
    {
        public override string ToString() => Label;
    }

    // The person can answer with the master password instead. That ends a PIN,
    // Keep Unlocked or temporary sensor at once. Touch ID kept across restarts
    // gives nothing without a fingerprint, so only a successful unlock replaces it.
    private bool _master;
    private bool _forced;
    private bool _separateActions;

    internal QuickUnlockMethod Active { get; private set; }

    /// <summary>What this password manager has set up, whichever way it is being unlocked now.</summary>
    internal QuickUnlockMethod Configured { get; private set; }

    private bool Lasting => Configured == QuickUnlockMethod.Biometric && _stores?.SupportsPersistentBiometrics == true;
    internal bool CanSwitch => IsVisible && !_forced && Configured != QuickUnlockMethod.Off;
    internal string SwitchLabel => _master ? WorkspacesText.CredentialQuickInstead : WorkspacesText.CredentialMasterInstead;
    internal QuickUnlockMethod Selection => !IsVisible ? QuickUnlockMethod.Off : Active != QuickUnlockMethod.Off ? Active
        : (Method.SelectedItem as Choice)?.Method ?? QuickUnlockMethod.Off;

    internal string? BiometricLabel => SensorLabel.Text;
    internal event EventHandler? Submitted;
    internal event EventHandler? Switched;

    internal void Configure(WorkspaceCredentials? stores, WorkspaceId? workspace, CredentialStore? store, TextBox password, LabeledField field, bool separateActions = false, bool master = false)
    {
        var configured = store is null ? QuickUnlockMethod.Off : stores?.QuickMethod(workspace, store) ?? QuickUnlockMethod.Off;
        if (configured == QuickUnlockMethod.Biometric && stores is { BiometricMethod: null, SupportsPersistentBiometrics: false })
        {
            stores.ForgetQuickUnlock(workspace, store!);
            configured = QuickUnlockMethod.Off;
        }

        if (IsVisible && _stores == stores && _store == store && _workspace == workspace && Configured == configured)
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
        _field = field;
        var sensor = stores.BiometricMethod;
        Configured = configured;
        _separateActions = separateActions;
        // A sensor can be out of reach for a while, for example with the lid closed.
        _forced = master || configured == QuickUnlockMethod.Biometric && sensor is null;
        _master = _forced;
        IsVisible = true;
        Arrange();
    }

    private void Arrange()
    {
        if (_stores is not { } stores || _password is not { } password || _field is not { } field)
        {
            return;
        }

        var sensor = stores.BiometricMethod;
        var active = _master ? QuickUnlockMethod.Off : Configured;
        Active = active;
        Setup.IsVisible = password.IsVisible = field.IsVisible = active == QuickUnlockMethod.Off;
        Fallback.IsVisible = !_separateActions && CanSwitch;
        FallbackText.Text = SwitchLabel;
        Sensor.IsVisible = !_separateActions && active == QuickUnlockMethod.Biometric;
        SensorLabel.Text = sensor is null ? string.Empty : WorkspacesText.CredentialUnlockWith(sensor);
        List<Choice> methods = [new(QuickUnlockMethod.Off, CommonText.Off), new(QuickUnlockMethod.Pin, WorkspacesText.CredentialPin)];
        if (sensor is not null)
        {
            methods.Add(new(QuickUnlockMethod.Biometric, sensor));
        }
        methods.Add(new(QuickUnlockMethod.KeepUnlocked, WorkspacesText.CredentialKeepUnlocked));
        Method.ItemsSource = methods;
        // A master-password unlock sets the method anew. A new 15 minutes always
        // takes a choice of its own, so only a lasting Touch ID starts selected.
        Method.SelectedItem = Lasting ? methods.Find(choice => choice.Method == Configured) ?? methods[0] : methods[0];
        UpdateInputs();
    }

    internal void Reset()
    {
        if (_password is not null && _field is not null)
        {
            _password.IsVisible = _field.IsVisible = true;
        }
        _password = null;
        _field = null;
        _store = null;
        _workspace = null;
        _stores = null;
        IsVisible = false;
        Active = Configured = QuickUnlockMethod.Off;
        _master = _forced = false;
        PinField.Error = null;
        ClearInput();
    }

    internal void ClearInput()
    {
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
        ClearInput();
        var persistent = Selection == QuickUnlockMethod.Biometric && _stores?.SupportsPersistentBiometrics == true;
        Hint.Text = Selection switch
        {
            QuickUnlockMethod.Pin => WorkspacesText.CredentialQuickPinHint,
            QuickUnlockMethod.Biometric when persistent => WorkspacesText.CredentialTouchHint,
            QuickUnlockMethod.Biometric => WorkspacesText.CredentialQuickSensorHint(_stores?.BiometricMethod ?? string.Empty),
            QuickUnlockMethod.KeepUnlocked => WorkspacesText.CredentialQuickKeepHint,
            _ => WorkspacesText.CredentialQuickOff,
        };
        if (Selection == QuickUnlockMethod.Off && Configured != QuickUnlockMethod.Off)
        {
            Hint.Text = WorkspacesText.CredentialQuickEnds;
        }
        Hint.IsVisible = Setup.IsVisible;
        Digits.IsVisible = Selection == QuickUnlockMethod.Pin;
        Repeat.IsVisible = Setup.IsVisible;
        PinField.Label = Setup.IsVisible ? WorkspacesText.CredentialQuickPin : WorkspacesText.CredentialPinField;
        AutomationProperties.SetName(Pin, PinField.Label);
    }

    internal bool TryTakePin(out SecretMaterial? pin)
    {
        pin = null;
        if (Selection != QuickUnlockMethod.Pin)
        {
            return true;
        }
        if (Pin.Text is not { Length: >= 6 and <= 12 } text || !text.All(char.IsAsciiDigit))
        {
            Refuse(Setup.IsVisible ? WorkspacesText.CredentialPinRule : WorkspacesText.CredentialPinRefused);
            return false;
        }
        if (Setup.IsVisible && !string.Equals(text, Repeat.Text, StringComparison.Ordinal))
        {
            Repeat.Clear();
            Refuse(WorkspacesText.CredentialPinMismatch);
            return false;
        }

        pin = SecretMaterial.TakeOwnership(Encoding.ASCII.GetBytes(text));
        ClearInput();
        return true;
    }

    internal void FocusUnlock(Control action, NavigationMethod method)
    {
        if (Active == QuickUnlockMethod.Pin)
        {
            Pin.Focus();
        }
        else
        {
            action.Focus(method);
        }
    }

    private void Refuse(string message) => FieldValidation.Show(this, nameof(Pin), message);

    private void OnFallback(object? sender, RoutedEventArgs args) => Switch();

    /// <summary>Goes from the configured method to the master password. Only lasting Touch ID can be gone back to.</summary>
    internal void Switch()
    {
        if (!CanSwitch)
        {
            return;
        }

        _master = !_master;
        if (_master && !Lasting && _store is { } store)
        {
            _stores?.ForgetQuickUnlock(_workspace, store);
            Configured = QuickUnlockMethod.Off;
        }

        _password?.Clear();
        PinField.Error = null;
        Arrange();
        if (_master)
        {
            _password?.Focus();
        }
        else if (Active == QuickUnlockMethod.Pin)
        {
            Pin.Focus();
        }

        Switched?.Invoke(this, EventArgs.Empty);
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
