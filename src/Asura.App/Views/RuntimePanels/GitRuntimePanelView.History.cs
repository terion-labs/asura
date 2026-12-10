using System.Globalization;
using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Asura.Git;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views.RuntimePanels;

public sealed partial class GitRuntimePanelView
{
    private bool _isSyncingHistorySelection;
    private readonly Dictionary<string, string> _conflictResolutionDrafts = new(StringComparer.Ordinal);

    private async void OnHideHistoryRef(object? sender, RoutedEventArgs e)
    {
        if (RefItem(sender) is { } item && ViewModel is { } viewModel)
        {
            await viewModel.HideHistoryRefAsync(item.Item.FullName);
        }
    }

    private async void OnShowAllHistoryRefs(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            await viewModel.ShowAllHistoryRefsAsync();
        }
    }

    private void OnFileContextAction(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string tag } menu || ViewModel is not { } viewModel)
        {
            return;
        }
        var change = menu.DataContext switch
        {
            GitChangeItemViewModel item => item,
            GitChangeTreeNodeViewModel node => node.Item,
            _ => null,
        };
        if (change is not null)
        {
            if (viewModel.IsAllCommitsSection)
            {
                viewModel.SelectedCommitChange = change;
            }
            else
            {
                viewModel.SelectedChange = change;
            }
        }
        else if (menu.DataContext is GitTreeNodeViewModel node)
        {
            viewModel.SelectedTreeNode = node;
        }
        switch (tag)
        {
            case "History": OnFileHistory(sender, e); break;
            case "ExternalDiff": OnSelectedExternalDiff(sender, e); break;
            case "CopyPatch": OnCopySelectedPatch(sender, e); break;
            case "SavePatch": OnSaveSelectedPatch(sender, e); break;
        }
    }

    private void OnHistorySelection(object? sender, SelectionChangedEventArgs e)
    {
        if (!_isSyncingHistorySelection && sender is ListBox { SelectedItems: { } items } list && ViewModel is { } viewModel)
        {
            var selected = items.OfType<GitCommitItemViewModel>().ToArray();
            viewModel.SelectedCommits = selected;

            // The current commit stays while it is still selected, so adding
            // a row with Command or Shift keeps the one being read; once it
            // leaves the selection, the list's own current row takes over.
            if (viewModel.SelectedCommit is not { } current || !selected.Contains(current))
            {
                viewModel.SelectedCommit = list.SelectedItem as GitCommitItemViewModel;
            }
        }
    }

    // The view model's current commit inside the list's selection leaves the
    // selection alone; outside it, the commit becomes the selection. A view
    // model that already holds its history reaches the view before the list
    // has its rows: rows added to SelectedItems then are dropped when the rows
    // arrive, while SelectedItem is kept, so until then the commit is always
    // handed over as the SelectedItem.
    private void PresentHistoryCurrent()
    {
        if (_isSyncingHistorySelection || ViewModel is not { } viewModel)
        {
            return;
        }

        var current = viewModel.SelectedCommit;
        var selection = CommitHistory.SelectedItems;
        var hasRows = CommitHistory.Selection.Source is not null;
        if (!hasRows || (current is null ? selection?.Count > 0 : selection?.Contains(current) != true))
        {
            CommitHistory.SelectedItem = current;
        }
    }

    private void PresentHistorySelection()
    {
        if (_isSyncingHistorySelection || CommitHistory.SelectedItems is not { } items || ViewModel is not { } viewModel)
        {
            return;
        }
        _isSyncingHistorySelection = true;
        try
        {
            items.Clear();
            foreach (var selected in viewModel.SelectedCommits)
            {
                items.Add(selected);
            }
        }
        finally { _isSyncingHistorySelection = false; }
    }
    private async void OnHistorySearch(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            await viewModel.ApplyHistoryFilterAsync();
        }
    }

    private async void OnHistorySearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || ViewModel is not { } viewModel)
        {
            return;
        }

        e.Handled = true;
        await viewModel.ApplyHistoryFilterAsync();
    }

    private async void OnOperationControl(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || sender is not Button { Tag: string tag }
            || !Enum.TryParse<GitOperationControl>(tag, out var control))
        {
            return;
        }

        if (control == GitOperationControl.Abort && OwnerWindow is { } window
            && !await new ConfirmationDialog(new ConfirmationDialogOptions
            {
                Heading = GitText.AbortOperationHeading(viewModel.Operation.Kind.ToString()),
                Detail = GitText.AbortOperationDetail,
                ConfirmLabel = GitText.AbortOperationConfirm,
                Intent = ConfirmationIntent.Destructive,
            }).ShowDialog<bool>(window))
        {
            return;
        }

        await viewModel.ControlOperationAsync(control);
    }

    private void OnNavigateConflict(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || sender is not Button { Tag: string direction })
        {
            return;
        }

        viewModel.NavigateConflict(string.Equals(direction, "Previous", StringComparison.Ordinal));
        if (viewModel.SelectedChange is not { } selected)
        {
            return;
        }

        if (!viewModel.UnstagedViewIsTree)
        {
            _isSyncingSelection = true;
            try
            {
                UnstagedList.SelectedItems?.Clear();
                UnstagedList.SelectedItems?.Add(selected);
                StagedList.SelectedItems?.Clear();
            }
            finally
            {
                _isSyncingSelection = false;
            }
            UnstagedList.ScrollIntoView(selected);
            return;
        }

        var node = RevealConflictNode(viewModel.UnstagedTreeRoots, selected.Path);
        _isSyncingSelection = true;
        try
        {
            UnstagedTree.SelectedItem = node;
            if (node is not null)
            {
                UnstagedTree.ScrollIntoView(node);
            }
            StagedTree.SelectedItem = null;
        }
        finally
        {
            _isSyncingSelection = false;
        }
    }

    private static GitChangeTreeNodeViewModel? RevealConflictNode(IEnumerable<GitChangeTreeNodeViewModel> nodes, string path)
    {
        foreach (var node in nodes)
        {
            if (!node.IsDirectory && string.Equals(node.RelativePath, path, StringComparison.Ordinal))
            {
                return node;
            }

            if (node.IsDirectory && path.StartsWith(node.RelativePath + "/", StringComparison.Ordinal)
                && RevealConflictNode(node.Children, path) is { } child)
            {
                node.IsExpanded = true;
                return child;
            }
        }

        return null;
    }

    private async void OnResolveConflict(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { SelectedChange.IsConflicted: true } viewModel || OwnerWindow is not { } window)
        {
            return;
        }

        var conflict = await viewModel.ReadConflictAsync(viewModel.SelectedChange.Change.Path);
        if (conflict is null)
        {
            return;
        }

        var draftKey = viewModel.RepositoryRoot + "\n" + conflict.Path;
        var request = await new GitConflictDialog(conflict, _conflictResolutionDrafts.GetValueOrDefault(draftKey),
            viewModel.Operation.Kind, viewModel.CurrentBranchName).ShowDialog<GitConflictRequest?>(window);
        if (request is not null)
        {
            if (await viewModel.ResolveConflictAsync(request))
            {
                _conflictResolutionDrafts.Remove(draftKey);
            }
            else if (request.Resolution == GitConflictResolution.Edited && request.Text is { } text)
            {
                _conflictResolutionDrafts[draftKey] = text;
            }
        }
    }

    private async void OnHistoryAction(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || sender is not MenuItem { Tag: string tag }
            || OwnerWindow is not { } window)
        {
            return;
        }

        var selected = sender is MenuItem { DataContext: GitCommitItemViewModel item } ? item : viewModel.SelectedCommit;
        if (selected is null)
        {
            return;
        }

        var sha = selected.Commit.Sha;
        var items = viewModel.SelectedCommits.Contains(selected)
            ? viewModel.Commits.Where(item => viewModel.SelectedCommits.Contains(item)).ToArray() : [selected];
        GitHistoryRequest request;
        if (Enum.TryParse<GitResetMode>(tag, out var mode))
        {
            request = new(GitHistoryAction.Reset, [sha], mode);
        }
        else if (Enum.TryParse<GitHistoryAction>(tag, out var action))
        {
            var sequence = action == GitHistoryAction.CherryPick ? items.Reverse() : items;
            request = new(action, action is GitHistoryAction.CherryPick or GitHistoryAction.Revert
                ? [.. sequence.Select(item => item.Commit.Sha)] : [sha]);
            if (action is GitHistoryAction.CherryPick or GitHistoryAction.Revert && items.Any(item => item.IsMerge))
            {
                var parentCount = items.Min(item => item.Commit.ParentShas.Count);
                if (parentCount == 0)
                {
                    await Confirmations.Problem(GitText.MainlineRootCommitTitle, GitText.MainlineRootCommitDetail).ShowDialog(window);
                    return;
                }
                var mainline = await ShowGitFormAsync(GitText.MainlineFormTitle, GitText.MainlineAction,
                    GitText.MainlineFormDetail,
                    new GitWorkflowField("parent", GitText.MainlineField, "1", Choices: [.. Enumerable.Range(1, parentCount).Select(index => index.ToString(CultureInfo.InvariantCulture))]));
                if (mainline is null)
                {
                    return;
                }
                request = request with { Mainline = int.Parse(mainline["parent"], CultureInfo.InvariantCulture) };
            }
        }
        else
        {
            return;
        }

        if (request.Action is GitHistoryAction.Reset or GitHistoryAction.Revert or GitHistoryAction.CherryPick or GitHistoryAction.Checkout)
        {
            var actionKey = request.Action == GitHistoryAction.Reset ? $"{mode}Reset" : request.Action.ToString();
            var verb = GitText.HistoryConfirmVerb(actionKey);
            if (!await new ConfirmationDialog(new ConfirmationDialogOptions
            {
                Heading = GitText.HistoryConfirmHeading(actionKey, request.Revisions.Count, selected.Commit.ShortSha),
                Detail = request.Revisions.Count == 1 ? selected.Commit.Subject : string.Join("\n", items.Select(item => item.ShortSha + " " + item.Subject)),
                Notice = request.Action == GitHistoryAction.Reset
                    ? GitText.ResetNotice(mode.ToString(), viewModel.BranchName)
                    : GitText.HistoryActionNotice(viewModel.BranchName),
                ConfirmLabel = verb,
                // Only a hard reset throws work away; the rest move refs or
                // add commits that the reflog and history keep.
                Intent = request.Action == GitHistoryAction.Reset && mode == GitResetMode.Hard
                    ? ConfirmationIntent.Destructive
                    : ConfirmationIntent.Confirm,
            }).ShowDialog<bool>(window))
            {
                return;
            }
        }
        await viewModel.HistoryActionAsync(request);
    }

    private async void OnCommitAndPush(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel)
        {
            await viewModel.CommitAndPushAsync();
        }
    }
}
