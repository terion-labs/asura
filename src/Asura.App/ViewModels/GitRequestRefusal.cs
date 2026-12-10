using Asura.App.Controls;
using Asura.Core.Vocabulary;
using Asura.Git;

namespace Asura.App.ViewModels;

/// <summary>
/// The Git panel's words for a request the Git layer refused before running
/// it. Those refusals are argument checks ("A governed branch target is
/// invalid.", "Value cannot be null. (Parameter 'revision')"), written for
/// developers and offering no next step, so they go to diagnostics and the
/// panel says what to check instead. A refusal the panel wrote for people is
/// shown as written.
/// </summary>
internal static class GitRequestRefusal
{
    public static string OpenRepository => GitText.RefusalOpenRepository;

    public static string HistoryFilter => GitText.RefusalHistoryFilter;

    public static string Operation => GitText.RefusalOperation;

    public static string RepositoryDestination => GitText.RefusalRepositoryDestination;

    public static string Commit => GitText.RefusalCommit;

    public static string RebaseRange => GitText.RefusalRebaseRange;

    public static string Comparison => GitText.RefusalComparison;

    public static string Specialist => GitText.RefusalSpecialist;

    public static string FileHistory => GitText.RefusalFileHistory;

    public static string RecentRepositories => GitText.RefusalRecentRepositories;

    public static string HostedRepositories => GitText.RefusalHostedRepositories;

    /// <summary>The sentence for <paramref name="exception"/>; <paramref name="fallback"/> unless it was written for people.</summary>
    public static string Describe(Exception exception, string fallback) =>
        FailureReason.Refusal("git.request.refused", exception, fallback);

    /// <summary>A panel issue for <paramref name="exception"/>.</summary>
    public static GitError Error(Exception exception, string fallback, bool retryable = false) =>
        new(GitErrorCode.CommandFailed, Describe(exception, fallback), Retryable: retryable);
}
