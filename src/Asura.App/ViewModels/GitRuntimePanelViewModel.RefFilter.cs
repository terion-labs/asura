using Asura.Core.Vocabulary;
using Asura.Git;

namespace Asura.App.ViewModels;

public sealed partial class GitRuntimePanelViewModel
{
    private string _refFilter = "";
    private readonly Dictionary<string, bool> _refFolderExpansion = new(StringComparer.Ordinal);
    private IReadOnlyList<GitRefTreeNodeViewModel> _localBranchTree = [];
    private IReadOnlyList<GitRefTreeNodeViewModel> _remoteBranchTree = [];
    private IReadOnlyList<GitRefTreeNodeViewModel> _tagTree = [];
    private (IReadOnlyList<GitRefItem> Refs, string? DefaultRemote, string Filter)? _presentedRefs;

    public IReadOnlyList<GitRefTreeNodeViewModel> LocalBranchTree
    {
        get => _localBranchTree;
        private set
        {
            if (SetProperty(ref _localBranchTree, value))
            {
                LocalBranchRows.Reset(value);
            }
        }
    }

    public IReadOnlyList<GitRefTreeNodeViewModel> RemoteBranchTree
    {
        get => _remoteBranchTree;
        private set
        {
            if (SetProperty(ref _remoteBranchTree, value))
            {
                RemoteBranchRows.Reset(value);
            }
        }
    }

    public IReadOnlyList<GitRefTreeNodeViewModel> TagTree
    {
        get => _tagTree;
        private set
        {
            if (SetProperty(ref _tagTree, value))
            {
                TagRows.Reset(value);
            }
        }
    }

    /// <summary>
    /// The ref trees as the rows they show, which the sidebar lists in
    /// virtualizing lists: a TreeView builds a row with its menu for every
    /// ref, and eight hundred branches took seconds to show.
    /// </summary>
    public TreeRows<GitRefTreeNodeViewModel> LocalBranchRows { get; } = new([]);

    public TreeRows<GitRefTreeNodeViewModel> RemoteBranchRows { get; } = new([]);

    public TreeRows<GitRefTreeNodeViewModel> TagRows { get; } = new([]);

    public string? GetReviewedRemoteSha(string remote, string destination)
    {
        if (_snapshot is not { } snapshot || !snapshot.Remotes.Any(item => string.Equals(item.Name, remote, StringComparison.Ordinal)))
        {
            return null;
        }
        var branch = destination.StartsWith("refs/heads/", StringComparison.Ordinal) ? destination[11..] : destination;
        return snapshot.Refs.FirstOrDefault(item => item.Kind == GitRefKind.RemoteBranch
            && string.Equals(item.ShortName, remote + "/" + branch, StringComparison.Ordinal))?.TargetSha ?? "";
    }

    public string RefFilter
    {
        get => _refFilter;
        set
        {
            if (SetProperty(ref _refFilter, value) && _snapshot is { } snapshot)
            {
                PresentRefs(snapshot);
            }
        }
    }

    private void PresentRefs(GitRepositorySnapshot snapshot)
    {
        var defaultRemote = snapshot.Remotes.FirstOrDefault()?.Name;
        // Every ref becomes a row in three trees; a poll that reads the same
        // refs under the same filter keeps the rows already shown.
        if (_presentedRefs is { } presented
            && presented.Refs.SequenceEqual(snapshot.Refs)
            && string.Equals(presented.DefaultRemote, defaultRemote, StringComparison.Ordinal)
            && string.Equals(presented.Filter, RefFilter, StringComparison.Ordinal))
        {
            return;
        }

        _presentedRefs = (snapshot.Refs, defaultRemote, RefFilter);
        var refs = snapshot.Refs.Where(item => item.ShortName.Contains(RefFilter, StringComparison.OrdinalIgnoreCase));
        LocalBranches = [.. refs.Where(item => item.Kind == GitRefKind.LocalBranch)
            .Select(item => new GitRefItemViewModel(item, defaultRemote))];
        RemoteBranches = [.. refs.Where(item => item.Kind == GitRefKind.RemoteBranch)
            .Select(item => new GitRefItemViewModel(item, defaultRemote))];
        Tags = [.. refs.Where(item => item.Kind == GitRefKind.Tag)
            .Select(item => new GitRefItemViewModel(item, defaultRemote))];
        LocalBranchTree = BuildRefFolders(LocalBranches, "branches");
        RemoteBranchTree = BuildRefFolders(RemoteBranches, "remotes");
        TagTree = BuildRefFolders(Tags, "tags");
    }

    private IReadOnlyList<GitRefTreeNodeViewModel> BuildRefFolders(IReadOnlyList<GitRefItemViewModel> refs, string section)
    {
        List<GitRefTreeNodeViewModel> roots = [];
        var folders = new Dictionary<string, GitRefTreeNodeViewModel>(StringComparer.Ordinal);
        foreach (var item in refs.OrderBy(item => item.Name, DisplayOrder.Instance))
        {
            GitRefTreeNodeViewModel? parent = null;
            var segments = item.Name.Split('/');
            var path = "";
            for (var index = 0; index < segments.Length - 1; index++)
            {
                path = path.Length == 0 ? segments[index] : path + "/" + segments[index];
                if (!folders.TryGetValue(path, out var folder))
                {
                    var key = RepositoryRoot + "\n" + section + "\n" + path;
                    folder = new GitRefTreeNodeViewModel(segments[index], key,
                        RefFilter.Length > 0 || _refFolderExpansion.GetValueOrDefault(key, true),
                        (folderPath, expanded) => _refFolderExpansion[folderPath] = expanded);
                    folders.Add(path, folder);
                    if (parent is null)
                    {
                        roots.Add(folder);
                    }
                    else
                    {
                        parent.Add(folder);
                    }
                }
                parent = folder;
            }
            var leaf = new GitRefTreeNodeViewModel(segments[^1], item.Name, false, static (_, _) => { }, item);
            if (parent is null)
            {
                roots.Add(leaf);
            }
            else
            {
                parent.Add(leaf);
            }
        }
        return roots;
    }
}
