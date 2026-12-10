using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// One accent choice in the workspace editor.
/// </summary>
public sealed record WorkspaceAccentOption(string Name, string Hex);

/// <summary>
/// The workspace accent presets.
///
/// A workspace accent is an identity colour shown at small sizes — a tab chip, a
/// list tile — so the presets are chosen to stay distinguishable from each other
/// there rather than to cover the colour space evenly.
/// </summary>
internal static class WorkspaceAccents
{
    public static IReadOnlyList<WorkspaceAccentOption> All { get; } =
    [
        new(WorkspacesText.AccentBronze, "#B8793A"),
        new(WorkspacesText.AccentAmber, "#E08C2B"),
        new(WorkspacesText.AccentGreen, "#5FA97A"),
        new(WorkspacesText.AccentBlue, "#5B8FD1"),
        new(WorkspacesText.AccentViolet, "#8F7BD4"),
        new(WorkspacesText.AccentRose, "#C87BA4"),
        new(WorkspacesText.AccentTeal, "#4FA9A2"),
        new(WorkspacesText.AccentSlate, "#7E8794"),
    ];
}
