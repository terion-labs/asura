using Asura.Core.Vocabulary;

namespace Asura.App.Views;

/// <summary>
/// Why a file Asura was asked to write couldn't be saved, said as the
/// person can act on it. The exception's own text names types and paths, not
/// causes, so it is never shown.
/// </summary>
internal static class SaveFailure
{
    public static string Describe(Exception exception) => exception switch
    {
        UnauthorizedAccessException => ShellText.SaveFailureNoPermission,
        NotSupportedException => ShellText.SaveFailureUnsupportedLocation,
        _ => ShellText.SaveFailureWriteFailed,
    };
}
