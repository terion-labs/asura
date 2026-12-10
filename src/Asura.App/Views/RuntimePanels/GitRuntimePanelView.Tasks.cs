using System.Globalization;
using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Asura.Git;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views.RuntimePanels;

public sealed partial class GitRuntimePanelView
{
    private void OnCancelGitOperation(object? sender, RoutedEventArgs e) => ViewModel?.CancelOperation();

    private async void OnActivityLog(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow is not { } window)
        {
            return;
        }

        var output = string.Join("\n\n", viewModel.Activity.Select(item => $"{DateText.Format(item.StartedAt)} · {item.Outcome}\n{item.Detail}"));
        await new GitOutputDialog(GitText.ActivityLogTitle, output.Length == 0 ? GitText.ActivityLogEmpty : output).ShowDialog(window);
    }
    private async void OnRepositoryTask(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow is not { } window || sender is not MenuItem { Tag: string name }
            || !Enum.TryParse<GitRepositoryTask>(name, out var task))
        {
            return;
        }

        var selection = viewModel.SelectedChange?.Path ?? viewModel.SelectedCommitChange?.Path ?? "";
        if (task == GitRepositoryTask.Statistics)
        {
            if (TryActivateInspector(StatisticsInspector))
            {
                return;
            }

            var statistics = await viewModel.ReadStatisticsAsync();
            if (statistics is not null)
            {
                // Consulted, not answered: it opens beside the panel.
                ShowInspector(StatisticsInspector, window, () => new GitStatisticsDialog(statistics));
            }

            return;
        }
        var revision = viewModel.SelectedCommit?.Commit.Sha ?? "HEAD";
        var fields = TaskFields(task, selection, revision, RemoteNames(viewModel));
        var values = fields.Length == 0 ? new Dictionary<string, string>(StringComparer.Ordinal)
            : await ShowGitFormAsync(new GitWorkflowForm(TaskTitle(task), TaskDetail(task), new GitWorkflowAction(TaskAction(task)), fields)
            {
                Validate = TaskValidation(task),
            });
        if (values is null)
        {
            return;
        }

        var first = task == GitRepositoryTask.RangeHistory
            ? GitRuntimePanelViewModel.LineRangeArgument(
                GitRuntimePanelViewModel.ParseLineNumber(values["start"]) ?? 1,
                GitRuntimePanelViewModel.ParseLineNumber(values["end"]) ?? 1,
                values["path"])
            : values.GetValueOrDefault("first");
        var output = await viewModel.RunRepositoryTaskAsync(new(task, first,
            values.GetValueOrDefault("second"), values.GetValueOrDefault("content")));
        if (output is { Length: > 0 })
        {
            await new GitOutputDialog(TaskTitle(task), output).ShowDialog(window);
        }
    }

    internal static GitWorkflowField[] TaskFields(GitRepositoryTask task, string path, string revision, IReadOnlyList<string> remotes) => task switch
    {
        GitRepositoryTask.Statistics or GitRepositoryTask.Benchmark or GitRepositoryTask.LfsInstall or GitRepositoryTask.LfsFetch or GitRepositoryTask.LfsPull or GitRepositoryTask.LfsStatus => [],
        GitRepositoryTask.SetUpstream => [new("first", GitText.TrackingBranchField, "origin/main"), new("second", GitText.LocalBranchField, "main")],
        GitRepositoryTask.UnsetUpstream => [new("first", GitText.LocalBranchField, "main")],
        GitRepositoryTask.PruneRemote => [GitWorkflowField.ChoiceOrText("first", GitText.RemoteField, remotes, "origin")],
        GitRepositoryTask.IgnorePattern => [new("first", GitText.IgnorePatternField, path)],
        GitRepositoryTask.ApplyPatch => [new("content", GitText.PatchContentField, Multiline: true)],
        GitRepositoryTask.ExportPatch => [new("first", GitText.RevisionRangeField, revision + "^.." + revision)],
        GitRepositoryTask.BisectStart => [new("first", GitText.BisectBadRevisionField, revision), new("second", GitText.BisectGoodRevisionField)],
        GitRepositoryTask.Signature => [new("first", GitText.RevisionField, revision)],
        GitRepositoryTask.ConflictForecast => [new("first", GitText.CurrentRevisionField, "HEAD"), new("second", GitText.IncomingRevisionField, revision)],
        GitRepositoryTask.RangeHistory => [new("start", GitText.FirstLineField, "1"), new("end", GitText.LastLineField, "20"), new("path", GitText.FilePathField, path)],
        _ => [new("first", task is GitRepositoryTask.LfsTrack or GitRepositoryTask.LfsUntrack ? GitText.PathPatternField : GitText.FilePathField, path)],
    };

    /// <summary>
    /// The check a task form runs before it closes. Line History asks for its
    /// lines and file as three fields and checks them where they are typed, as
    /// File History's own Line History does.
    /// </summary>
    internal static Func<IReadOnlyDictionary<string, string>, GitWorkflowFieldError?>? TaskValidation(GitRepositoryTask task) =>
        task == GitRepositoryTask.RangeHistory
            ? values => GitRuntimePanelViewModel.ValidateLineRange(values["start"], values["end"], values["path"]) is { } error
                ? new GitWorkflowFieldError(error.Field, error.Message)
                : null
            : null;

    private static string TaskTitle(GitRepositoryTask task) => task switch
    {
        GitRepositoryTask.SetUpstream => GitText.TaskSetUpstreamTitle,
        GitRepositoryTask.UnsetUpstream => GitText.TaskUnsetUpstreamTitle,
        GitRepositoryTask.PruneRemote => GitText.TaskPruneRemoteTitle,
        GitRepositoryTask.IgnorePattern => GitText.TaskIgnorePatternTitle,
        GitRepositoryTask.ApplyPatch => GitText.TaskApplyPatchTitle,
        GitRepositoryTask.ExportPatch => GitText.TaskExportPatchTitle,
        GitRepositoryTask.BisectStart => GitText.TaskBisectStartTitle,
        GitRepositoryTask.Statistics => GitText.TaskStatisticsTitle,
        GitRepositoryTask.Blame => GitText.TaskBlameTitle,
        GitRepositoryTask.RangeHistory => GitText.TaskRangeHistoryTitle,
        GitRepositoryTask.Signature => GitText.TaskSignatureTitle,
        GitRepositoryTask.ConflictForecast => GitText.TaskConflictForecastTitle,
        GitRepositoryTask.ExternalDiff => GitText.TaskExternalDiffTitle,
        GitRepositoryTask.ExternalMerge => GitText.TaskExternalMergeTitle,
        GitRepositoryTask.Benchmark => GitText.TaskBenchmarkTitle,
        _ => GitText.TaskLfsTitle(task.ToString()),
    };

    /// <summary>The verb on a task form's button: what pressing it does.</summary>
    private static string TaskAction(GitRepositoryTask task) => task switch
    {
        GitRepositoryTask.SetUpstream => GitText.TaskSetUpstreamAction,
        GitRepositoryTask.UnsetUpstream => GitText.TaskUnsetUpstreamAction,
        GitRepositoryTask.PruneRemote => GitText.TaskPruneAction,
        GitRepositoryTask.IgnorePattern => GitText.TaskAddPatternAction,
        GitRepositoryTask.ApplyPatch => GitText.TaskApplyPatchAction,
        GitRepositoryTask.ExportPatch => GitText.TaskExportPatchAction,
        GitRepositoryTask.BisectStart => GitText.TaskBisectStartAction,
        GitRepositoryTask.Blame => GitText.TaskBlameAction,
        GitRepositoryTask.RangeHistory => GitText.TaskRangeHistoryAction,
        GitRepositoryTask.Signature => GitText.TaskSignatureAction,
        GitRepositoryTask.ConflictForecast => GitText.TaskPreviewAction,
        GitRepositoryTask.ExternalDiff => GitText.TaskExternalDiffAction,
        GitRepositoryTask.ExternalMerge => GitText.TaskExternalMergeAction,
        GitRepositoryTask.LfsTrack => GitText.TaskLfsTrackAction,
        GitRepositoryTask.LfsUntrack => GitText.TaskLfsUntrackAction,
        GitRepositoryTask.LfsLock => GitText.TaskLfsLockAction,
        GitRepositoryTask.LfsUnlock => GitText.TaskLfsUnlockAction,
        _ => GitText.TaskRunAction,
    };

    private static string TaskDetail(GitRepositoryTask task) => task switch
    {
        GitRepositoryTask.ApplyPatch => GitText.TaskApplyPatchDetail,
        GitRepositoryTask.IgnorePattern => GitText.TaskIgnorePatternDetail,
        GitRepositoryTask.BisectStart => GitText.TaskBisectStartDetail,
        GitRepositoryTask.ConflictForecast => GitText.TaskConflictForecastDetail,
        _ => GitText.TaskDefaultDetail,
    };

    private async void OnReflog(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow is not { } window)
        {
            return;
        }

        var entries = await viewModel.ReadReflogAsync();
        var values = await ShowGitFormAsync(GitText.ReflogFormTitle, GitText.ReflogCreateBranchAction, GitText.ReflogFormDetail,
            new("sha", GitText.ReflogEntryField, Choices: [.. entries.Select(item => item.Sha + " · " + item.Selector + " · " + item.Subject)]),
            new("name", GitText.RecoveryBranchField, "recovered"));
        if (values is null)
        {
            return;
        }

        await viewModel.HistoryActionAsync(new(GitHistoryAction.CreateBranch, [values["sha"].Split(' ')[0]], Name: values["name"]));
    }
}
