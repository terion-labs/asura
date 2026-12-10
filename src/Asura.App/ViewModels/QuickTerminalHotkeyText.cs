using Asura.App.Controls;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Reads and writes the Quick Terminal hotkey field. The field shows the same
/// notation as every other shortcut surface and accepts it back, along with the
/// spelled-out form people type ("Control+`").
/// </summary>
internal static class QuickTerminalHotkeyText
{
    public static string Example => Format(QuickTerminalSettings.Default.Hotkey);

    public static string FormatApplicationCommand(
        string key,
        HostOperatingSystem host) =>
        ShortcutText.Format(
            new KeyStroke(
                key,
                host == HostOperatingSystem.MacOS ? KeyModifiers.Meta : KeyModifiers.Control),
            host);

    public static string FormatApplicationCommand(string key) =>
        FormatApplicationCommand(key, HostPlatform.Current);

    /// <summary>
    /// The shortcut in <paramref name="text"/>. A refusal is written for the
    /// person typing it and marked readable, so Settings shows it as written.
    /// </summary>
    public static KeyStroke Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw FailureReason.Readable(new FormatException(
                TerminalText.ShortcutEmpty(Example)));
        }

        if (!ShortcutText.TryParseStroke(text, out var stroke))
        {
            throw FailureReason.Readable(new FormatException(
                TerminalText.ShortcutUnreadable(Example)));
        }

        if (stroke.Modifiers == KeyModifiers.None)
        {
            throw FailureReason.Readable(new FormatException(
                TerminalText.ShortcutNeedsModifier(Example)));
        }

        return stroke;
    }

    public static string Format(KeyStroke stroke) => Format(stroke, HostPlatform.Current);

    public static string Format(KeyStroke stroke, HostOperatingSystem host) =>
        ShortcutText.Format(stroke, host);

    /// <summary>
    /// Explains why a global shortcut would take a key from other apps or from
    /// Asura's own menu bar, or returns <see langword="null"/> when it is free.
    /// </summary>
    public static string? ReservedWarning(KeyStroke stroke, HostOperatingSystem host)
    {
        if (host != HostOperatingSystem.MacOS)
        {
            return null;
        }

        if (MacOsStandardShortcuts.TryFindSystem(stroke, out var system))
        {
            return TerminalText.ShortcutReservedBySystem(Format(stroke, host), system.Owner);
        }

        return MacOsStandardShortcuts.TryFindMenu(stroke, out var menu)
            ? TerminalText.ShortcutReservedByMenu(Format(stroke, host), menu.Owner)
            : null;
    }
}
