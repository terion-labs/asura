namespace Asura.Core.Vocabulary;

/// <summary>
/// The menu label of each <see cref="TerminalCompatibilityProfile"/>. It lives
/// in Core because the presentation layer may not name the terminal engine.
/// </summary>
public static class TerminalProfileLabel
{
    /// <summary>The label for <paramref name="profile"/>, or null for a value with none.</summary>
    public static string? For(TerminalCompatibilityProfile profile) => profile switch
    {
        TerminalCompatibilityProfile.Ghostty => TerminalText.TerminalCompatibilityProfileGhostty,
        TerminalCompatibilityProfile.Xterm256Color => TerminalText.TerminalCompatibilityProfileXterm256Color,
        TerminalCompatibilityProfile.Legacy => TerminalText.TerminalCompatibilityProfileLegacy,
        _ => null,
    };
}
