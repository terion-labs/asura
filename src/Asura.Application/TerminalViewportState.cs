namespace Asura.Application;

/// <summary>Input and accessibility state captured under the same lock as the viewport.</summary>
public sealed record TerminalViewportState(
    bool IsAlternateScreen,
    bool IsMouseTrackingEnabled,
    bool IsBracketedPasteEnabled,
    string? WindowTitle,
    int ScrollbackLinesAbove,
    int ScrollbackLinesBelow);
