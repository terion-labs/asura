using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>A slash-delimited ref tree keeps folder expansion through snapshot refreshes.</summary>
public sealed class GitRefTreeNodeViewModel(string name, string path, bool expanded, Action<string, bool> expansionChanged, GitRefItemViewModel? item = null)
    : TreeRowNode(expanded)
{
    private readonly List<GitRefTreeNodeViewModel> _children = [];

    public string Name { get; } = name;
    public GitRefItemViewModel? Item { get; } = item;
    public bool IsFolder => Item is null;
    public bool HasRef => Item is not null;
    public string Path { get; } = path;

    /// <summary>What VoiceOver reads for the row: the ref's full name, or the folder's.</summary>
    public string AccessibleName => Item?.Name ?? Name;

    /// <summary>The current branch's status, said beside its name; nothing for any other row.</summary>
    public string? AccessibleStatus => Item is { IsCurrent: true } ? GitText.RefCurrentBranch : null;
    public IReadOnlyList<GitRefTreeNodeViewModel> Children => _children;
    internal void Add(GitRefTreeNodeViewModel item) => _children.Add(item);

    public override bool CanExpand => IsFolder;

    internal override IEnumerable<TreeRowNode> ChildRows => _children;

    protected override void OnExpandedChanged(bool isExpanded) => expansionChanged(Path, isExpanded);
}
