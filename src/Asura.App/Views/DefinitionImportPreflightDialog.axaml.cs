using Asura.App.Controls;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class DefinitionImportPreflightDialog : DialogWindow
{
    private readonly bool _canCommit;
    private bool _executionReviewed;
    public DefinitionImportPreflightDialog()
    {
        InitializeComponent();
    }

    public DefinitionImportPreflightDialog(DefinitionBundleImportPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        FileName = Path.GetFileName(plan.Path);
        Directory = Path.GetDirectoryName(plan.Path) ?? plan.Path;
        ModeLabel = plan.Mode == DefinitionImportMode.ReplaceExisting
            ? ShellText.DefinitionImportReplaceMatching
            : ShellText.DefinitionImportStopOnConflicts;
        Summary = $"{CommonText.ItemCount(plan.DefinitionCount)} · {CommonText.ConflictCountOrNone(plan.Conflicts.Count)} · {CommonText.BlockingIssueCountOrNone(plan.Issues.Count(issue => issue.IsBlocking))}";
        CommitHint = plan.CanApply
            ? plan.Mode == DefinitionImportMode.ReplaceExisting
                ? ShellText.DefinitionImportReplaceHint
                : ShellText.DefinitionImportStopHint
            : ShellText.DefinitionImportBlockedHint;
        _canCommit = plan.CanApply;
        ExecutionReview = plan.ExecutionReview;
        Issues = [.. plan.Issues.Select(DefinitionImportIssueItem.From)];
        HasIssues = Issues.Count > 0;
        HasNoIssues = !HasIssues;
        InitializeComponent();
        DataContext = this;
    }

    public string FileName { get; } = ShellText.DefinitionImportDefaultFileName;

    public string Directory { get; } = string.Empty;

    public string ModeLabel { get; } = string.Empty;

    public string Summary { get; } = string.Empty;

    public string CommitHint { get; } = string.Empty;

    public bool CanApply => _canCommit && (!HasExecutionReview || _executionReviewed);

    public IReadOnlyList<DefinitionExecutionReviewItem> ExecutionReview { get; } = [];

    public bool HasExecutionReview => ExecutionReview.Count > 0;

    public double IssuesMaximumHeight => HasExecutionReview ? 120 : 330;

    private void OnExecutionAcknowledged(object? sender, RoutedEventArgs e)
    {
        _executionReviewed = ExecutionAcknowledgement.IsChecked == true;
        ImportButton.IsEnabled = CanApply;
    }

    public bool HasIssues { get; }

    public bool HasNoIssues { get; } = true;

    public IReadOnlyList<DefinitionImportIssueItem> Issues { get; } = [];

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(false);
    }

    private void OnImportClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(CanApply);
    }
}

public sealed record DefinitionImportIssueItem(string Label, string Heading, string Message)
{
    public static DefinitionImportIssueItem From(DefinitionImportIssue issue) => new(
        issue.IsBlocking ? ShellText.DefinitionIssueBlocking : ShellText.DefinitionIssueNotice,
        Humanize(issue.Code),
        issue.Message);

    private static string Humanize(DefinitionImportIssueCode code) => code switch
    {
        DefinitionImportIssueCode.ExistingIdentity => ShellText.DefinitionIssueExistingIdentity,
        DefinitionImportIssueCode.MissingDependency => ShellText.DefinitionIssueMissingDependency,
        DefinitionImportIssueCode.UnsupportedKind => ShellText.DefinitionIssueUnsupportedKind,
        DefinitionImportIssueCode.UnsupportedSchema => ShellText.DefinitionIssueUnsupportedSchema,
        DefinitionImportIssueCode.UnsafePayload => ShellText.DefinitionIssueUnsafePayload,
        DefinitionImportIssueCode.DuplicateIdentity => ShellText.DefinitionIssueDuplicateIdentity,
        DefinitionImportIssueCode.InvalidPayload => ShellText.DefinitionIssueInvalidPayload,
        DefinitionImportIssueCode.ImportedMcpProfileDisabled =>
            ShellText.DefinitionIssueMcpDisabled,
        DefinitionImportIssueCode.ImportedAiProviderProfileDisabled =>
            ShellText.DefinitionIssueAiProviderDisabled,
        _ => ShellText.DefinitionIssueDamagedFile,
    };
}
