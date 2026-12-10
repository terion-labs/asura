using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class ShortcutRecorderDialog : DialogWindow
{
    public const int DefaultMaximumStrokes = 8;
    private readonly List<KeyStroke> _strokes = [];
    private readonly int _maximumStrokes;

    // Pressing a shortcut records it anew. The shortcut the dialog opened
    // with was kept and the new strokes appended, and for a one-stroke
    // terminal shortcut a press was refused outright ("exactly one stroke")
    // until Clear, so recording looked broken. Remove Last and Clear edit
    // the strokes instead, and the next press adds to what is left.
    private bool _replaceOnNextStroke;

    public ShortcutRecorderDialog()
        : this(initial: null, DefaultMaximumStrokes)
    {
    }

    public ShortcutRecorderDialog(KeySequence? initial)
        : this(initial, DefaultMaximumStrokes)
    {
    }

    public ShortcutRecorderDialog(KeySequence? initial, int maximumStrokes)
    {
        if (maximumStrokes is < 1 or > DefaultMaximumStrokes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumStrokes),
                $"Shortcut capture supports between 1 and {DefaultMaximumStrokes} strokes.");
        }

        _maximumStrokes = maximumStrokes;
        InitializeComponent();
        Opened += (_, _) => this.FindControl<SurfaceCard>("CaptureArea")?.Focus();
        if (initial is not null)
        {
            _strokes.AddRange(initial.Strokes);
            _replaceOnNextStroke = _strokes.Count > 0;
        }

        Refresh();
    }

    /// <summary>
    /// Escape cancels everywhere, as the status line says. ⌘. is a chord
    /// people bind, so while the capture area has focus it is recorded rather
    /// than taken as cancel.
    /// </summary>
    protected override bool LetsCancelGestureThrough(KeyEventArgs e) =>
        e.KeyModifiers == Avalonia.Input.KeyModifiers.Meta
        && this.FindControl<SurfaceCard>("CaptureArea") is { IsKeyboardFocusWithin: true };

    private void OnCaptureKeyDown(object? sender, KeyEventArgs e)
    {
        _ = sender;
        if (IsModifierKey(e.Key))
        {
            this.FindControl<TextBlock>("RecorderStatusText")!.Text =
                SettingsText.RecorderAddNonModifierKey;
            e.Handled = true;
            return;
        }

        if (_replaceOnNextStroke || _maximumStrokes == 1)
        {
            _strokes.Clear();
            _replaceOnNextStroke = false;
        }

        if (_strokes.Count >= _maximumStrokes)
        {
            this.FindControl<TextBlock>("RecorderStatusText")!.Text =
                SettingsText.RecorderTooManyStrokes(_maximumStrokes);
            e.Handled = true;
            return;
        }

        _strokes.Add(ApplicationKeyStrokeMapper.Map(e.Key, e.KeyModifiers, e.KeySymbol));
        Refresh();
        e.Handled = true;
    }

    private void OnRemoveLastClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (_strokes.Count > 0)
        {
            _strokes.RemoveAt(_strokes.Count - 1);
            _replaceOnNextStroke = false;
            Refresh();
        }

        // The status line asks for the next key press, which the capture area records.
        this.FindControl<SurfaceCard>("CaptureArea")?.Focus();
    }

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        _strokes.Clear();
        _replaceOnNextStroke = false;
        Refresh();
        this.FindControl<SurfaceCard>("CaptureArea")?.Focus();
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(null);
    }

    private void OnUseShortcutClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(_strokes.Count is 0 || _strokes.Count > _maximumStrokes
            ? null
            : new KeySequence(_strokes));
    }

    private void Refresh()
    {
        var hasStrokes = _strokes.Count > 0;
        this.FindControl<TextBlock>("RecordedShortcutText")!.Text = hasStrokes
            ? KeySequenceDisplay.Format(_strokes)
            : SettingsText.RecorderNoKeysRecordedText;
        var warning = hasStrokes ? ReservedWarning(_strokes[0]) : null;
        var warningText = this.FindControl<TextBlock>("ReservedShortcutText")!;
        warningText.Text = warning;
        warningText.IsVisible = warning is not null;
        this.FindControl<TextBlock>("StrokeCountText")!.Text =
            SettingsText.StrokesOfMaximum(_strokes.Count, _maximumStrokes);
        this.FindControl<DialogShell>("Shell")!.Subtitle = SettingsText.RecordStrokesSubtitle(_maximumStrokes);
        this.FindControl<TextBlock>("RecorderStatusText")!.Text =
            StatusText(_strokes.Count, _maximumStrokes, _replaceOnNextStroke);
        this.FindControl<Button>("RemoveLastButton")!.IsEnabled = hasStrokes;
        this.FindControl<Button>("ClearButton")!.IsEnabled = hasStrokes;
        this.FindControl<Button>("UseShortcutButton")!.IsEnabled =
            hasStrokes && _strokes.Count <= _maximumStrokes;
    }

    /// <summary>
    /// The line under the capture area. Before anything is recorded it says how
    /// to start; once a stroke is in, how to add the next one or finish.
    /// </summary>
    internal static string StatusText(int strokeCount, int maximumStrokes, bool nextStrokeReplaces = false)
    {
        if (strokeCount > maximumStrokes)
        {
            var extra = strokeCount - maximumStrokes;
            return SettingsText.RemoveExtraStrokes(extra);
        }

        if (strokeCount == 0)
        {
            return SettingsText.RecorderPressKeys;
        }

        if (nextStrokeReplaces || maximumStrokes == 1)
        {
            return SettingsText.RecorderPressToReplace;
        }

        return strokeCount == maximumStrokes
            ? SettingsText.RecorderShortcutReady
            : SettingsText.RecorderPressToAddStroke;
    }

    /// <summary>
    /// A shortcut macOS or Asura's menu bar answers first never reaches the
    /// keymap. Say so while recording, before the profile's validator does.
    /// </summary>
    private static string? ReservedWarning(KeyStroke first)
    {
        if (HostPlatform.Current != HostOperatingSystem.MacOS)
        {
            return null;
        }

        if (MacOsStandardShortcuts.TryFindSystem(first, out var system))
        {
            return SettingsText.RecorderReservedBySystem(KeySequenceDisplay.Format(first), system.Owner);
        }

        return MacOsStandardShortcuts.TryFindMenu(first, out var menu)
            ? SettingsText.RecorderMenuShortcut(KeySequenceDisplay.Format(first), menu.Owner)
            : null;
    }

    private static bool IsModifierKey(Key key) => key.ToString() is
        "LeftCtrl" or "RightCtrl"
        or "LeftAlt" or "RightAlt"
        or "LeftShift" or "RightShift"
        or "LWin" or "RWin";
}
