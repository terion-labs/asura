using Asura.Core.Vocabulary;
using Avalonia.Automation;
using FluentIcons.Common;

namespace Asura.App.Controls;

/// <summary>The reason a surface is showing status instead of ordinary content.</summary>
internal enum StateOverlayKind
{
    Empty,
    NoResults,
    Loading,
    Offline,
    PermissionRequired,
    Unsupported,
    Stale,
    Partial,
    Conflict,
    Retry,
    TerminalError,
    Cancelled,
    DestructiveAction,
}

/// <summary>Where focus moves when a state replaces the active content.</summary>
internal enum StateOverlayFocusTarget
{
    Preserve,
    PrimaryAction,
}

internal enum StateOverlayLayout
{
    Neutral,
    Working,
    Attention,
}

/// <summary>
/// The non-colour presentation contract for one state. Every state has a label
/// and glyph even when two states share a tone or layout.
/// </summary>
internal sealed record StateOverlayPresentation(
    Symbol Glyph,
    SurfaceTone Tone,
    StateOverlayLayout Layout,
    AutomationLiveSetting LiveSetting,
    string StateLabel)
{
    public static StateOverlayPresentation For(StateOverlayKind kind) => kind switch
    {
        StateOverlayKind.Empty =>
            new(Symbol.Info, SurfaceTone.Default, StateOverlayLayout.Neutral,
                AutomationLiveSetting.Polite, ShellText.StateEmpty),
        StateOverlayKind.NoResults =>
            new(Symbol.Search, SurfaceTone.Default, StateOverlayLayout.Neutral,
                AutomationLiveSetting.Polite, ShellText.StateNoResults),
        StateOverlayKind.Loading =>
            new(Symbol.ArrowSync, SurfaceTone.Default, StateOverlayLayout.Working,
                AutomationLiveSetting.Polite, CommonText.Loading),
        StateOverlayKind.Offline =>
            new(Symbol.Globe, SurfaceTone.Notice, StateOverlayLayout.Attention,
                AutomationLiveSetting.Polite, ShellText.StateOffline),
        StateOverlayKind.PermissionRequired =>
            new(Symbol.Shield, SurfaceTone.Warning, StateOverlayLayout.Attention,
                AutomationLiveSetting.Assertive, ShellText.StatePermissionRequired),
        StateOverlayKind.Unsupported =>
            new(Symbol.Warning, SurfaceTone.Notice, StateOverlayLayout.Neutral,
                AutomationLiveSetting.Polite, ShellText.StateUnsupported),
        StateOverlayKind.Stale =>
            new(Symbol.History, SurfaceTone.Notice, StateOverlayLayout.Attention,
                AutomationLiveSetting.Polite, ShellText.StateStale),
        StateOverlayKind.Partial =>
            new(Symbol.Info, SurfaceTone.Warning, StateOverlayLayout.Attention,
                AutomationLiveSetting.Polite, ShellText.StatePartial),
        StateOverlayKind.Conflict =>
            new(Symbol.Warning, SurfaceTone.Warning, StateOverlayLayout.Attention,
                AutomationLiveSetting.Assertive, ShellText.StateConflict),
        // Something failed and can be tried again: a failure first, so it
        // speaks in the warning tone behind the host's caution mark. It was
        // the information tone with a refresh arrow, which read as an offer
        // rather than as something having gone wrong.
        StateOverlayKind.Retry =>
            new(Symbol.Warning, SurfaceTone.Warning, StateOverlayLayout.Attention,
                AutomationLiveSetting.Polite, ShellText.StateRetry),
        StateOverlayKind.TerminalError =>
            new(Symbol.ErrorCircle, SurfaceTone.Danger, StateOverlayLayout.Attention,
                AutomationLiveSetting.Assertive, ShellText.StateFailed),
        StateOverlayKind.Cancelled =>
            new(Symbol.Dismiss, SurfaceTone.Default, StateOverlayLayout.Neutral,
                AutomationLiveSetting.Polite, CommonText.Canceled),
        // The host's caution mark, not a trash can: not every irreversible
        // action deletes something, and the alert that asks badges the app's
        // icon with this rather than replacing it.
        StateOverlayKind.DestructiveAction =>
            new(Symbol.Warning, SurfaceTone.Danger, StateOverlayLayout.Attention,
                AutomationLiveSetting.Assertive, ShellText.StateDestructive),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
