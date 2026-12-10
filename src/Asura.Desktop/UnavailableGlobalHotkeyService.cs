using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Desktop;

internal enum GlobalHotkeyUnavailableReason
{
    UnsupportedPlatform,
    Wayland,
    MissingX11Display,
}

internal sealed class UnavailableGlobalHotkeyService : IGlobalHotkeyService
{
    private readonly GlobalHotkeyUnavailableReason _reason;

    public UnavailableGlobalHotkeyService(
        GlobalHotkeyUnavailableReason reason = GlobalHotkeyUnavailableReason.UnsupportedPlatform)
    {
        _reason = reason;
    }

    public event EventHandler? Pressed
    {
        add { }
        remove { }
    }

    public KeyStroke? RegisteredGesture => null;

    public GlobalHotkeyRegistrationResult Register(KeyStroke gesture)
    {
        _ = gesture;
        return Failure();
    }

    public void Unregister()
    {
    }

    public void Dispose()
    {
    }

    private GlobalHotkeyRegistrationResult Failure()
    {
        var (stableCode, message) = _reason switch
        {
            GlobalHotkeyUnavailableReason.Wayland => (
                "global_hotkey_wayland_unsupported",
                TerminalText.ShortcutWaylandUnsupported),
            GlobalHotkeyUnavailableReason.MissingX11Display => (
                "global_hotkey_x11_display_unavailable",
                TerminalText.ShortcutX11DisplayUnavailable),
            _ => (
                "global_hotkey_unsupported",
                TerminalText.ShortcutBackendUnsupported),
        };

        return new GlobalHotkeyRegistrationResult.Failure(new(
            GlobalHotkeyRegistrationErrorCode.Unsupported,
            stableCode,
            message));
    }
}
