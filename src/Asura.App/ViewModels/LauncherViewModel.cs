using System.Collections.ObjectModel;
using Asura.Core;

namespace Asura.App.ViewModels;

/// <summary>
/// Owns the launcher's catalog projection, bounded home previews, search, and
/// selection. The window supplies one synchronous candidate snapshot per
/// refresh; launch execution and other side effects remain with that host.
/// </summary>
public sealed class LauncherViewModel : ObservableObject, IDisposable
{
    private const int HomePreviewConnectionCount = 8;
    private const int HomePreviewScreenCount = 4;
    private Func<IReadOnlyList<LauncherSearchResultViewModel>>? _candidateSource;
    private IReadOnlyList<LauncherConnectionViewModel> _terminalConnections = [];
    private IReadOnlyList<LauncherConnectionViewModel> _fileConnections = [];
    private IReadOnlyList<LauncherConnectionViewModel> _databaseConnections = [];
    private IReadOnlyList<LauncherConnectionViewModel> _kubernetesConnections = [];
    private WorkspaceId? _scope;
    private string _connectionSearchQuery = string.Empty;
    private string _searchQuery = string.Empty;
    private LauncherSearchResultViewModel? _selectedSearchResult;
    private bool _disposed;

    public LauncherViewModel(
        Func<IReadOnlyList<LauncherSearchResultViewModel>> candidateSource)
    {
        _candidateSource = candidateSource
            ?? throw new ArgumentNullException(nameof(candidateSource));
    }

    public ObservableCollection<LauncherWorkspaceViewModel> Workspaces { get; } = [];

    /// <summary>
    /// The workspace in front. The connection lists below hold the shared
    /// connections plus the ones this workspace owns; with no workspace they
    /// hold the shared ones only.
    /// </summary>
    public WorkspaceId? Scope
    {
        get => _scope;
        set
        {
            ThrowIfDisposed();
            if (_scope == value)
            {
                return;
            }

            _scope = value;
            ProjectConnections();
            NotifyCatalogStateChanged();
        }
    }

    public ObservableCollection<LauncherConnectionViewModel> Connections { get; } = [];

    /// <summary>
    /// Every saved terminal connection, whichever workspace is in front. For
    /// finding the card of a connection something already uses; a list
    /// people pick a connection to open from reads <see cref="Connections"/>.
    /// </summary>
    public ObservableCollection<LauncherConnectionViewModel> EveryTerminalConnection { get; } = [];

    /// <summary>
    /// The terminal connections every workspace shares, whichever workspace
    /// is in front: what a Settings page that covers the shared things
    /// offers to choose from.
    /// </summary>
    public ObservableCollection<LauncherConnectionViewModel> SharedTerminalConnections { get; } = [];

    public ObservableCollection<LauncherConnectionViewModel> FileConnections { get; } = [];

    public ObservableCollection<LauncherConnectionViewModel> DatabaseConnections { get; } = [];
    public ObservableCollection<LauncherConnectionViewModel> KubernetesConnections { get; } = [];

    public ObservableCollection<LauncherScreenViewModel> Screens { get; } = [];

    public ObservableCollection<LauncherConnectionViewModel> ConnectionsPreview { get; } = [];

    public ObservableCollection<LauncherScreenViewModel> ScreensPreview { get; } = [];

    public ObservableCollection<LauncherSearchResultViewModel> SearchResults { get; } = [];

    public string ConnectionSearchQuery
    {
        get => _connectionSearchQuery;
        set
        {
            if (SetProperty(ref _connectionSearchQuery, value))
            {
                OnPropertyChanged(nameof(FilteredConnections));
                OnPropertyChanged(nameof(HasNoFilteredConnections));
                OnPropertyChanged(nameof(HasNoMatchingConnections));
            }
        }
    }

    public bool HasNoFilteredConnections => FilteredConnections.Count == 0;

    /// <summary>There are shared connections, and the filter hides them all.</summary>
    public bool HasNoMatchingConnections => HasSharedConnections && HasNoFilteredConnections;

    public bool HasSharedConnections => AllConnections.Any(item => item.Owner is null);

    public bool HasNoSharedConnections => !HasSharedConnections;

    public int SharedConnectionCount => AllConnections.Count(item => item.Owner is null);

    /// <summary>
    /// What Settings lists under Connections: the connections every workspace
    /// shares, whichever workspace is in front, narrowed by the filter.
    /// </summary>
    public IReadOnlyList<LauncherConnectionViewModel> FilteredConnections =>
        [.. AllConnections
            .Where(item => item.Owner is null)
            .Where(item => string.IsNullOrWhiteSpace(ConnectionSearchQuery)
                || item.Name.Contains(ConnectionSearchQuery.Trim(), StringComparison.OrdinalIgnoreCase)
                || item.Kind.Contains(ConnectionSearchQuery.Trim(), StringComparison.OrdinalIgnoreCase)
                || item.Detail.Contains(ConnectionSearchQuery.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The terminal connections one workspace lists, whether or not it is the
    /// workspace in front.
    /// </summary>
    public IReadOnlyList<LauncherConnectionViewModel> TerminalConnectionsIn(WorkspaceId? workspace) =>
        [.. _terminalConnections.Where(item => item.Owner is not { } owner || owner == workspace)];

    /// <summary>The connections one workspace keeps to itself, by name.</summary>
    public IReadOnlyList<LauncherConnectionViewModel> OwnedBy(WorkspaceId workspace) =>
        [.. AllConnections
            .Where(item => item.Owner == workspace)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// A saved connection by family and id, whether or not the workspace in
    /// front lists it.
    /// </summary>
    public LauncherConnectionViewModel? Find(SavedConnectionFamily family, string targetId) =>
        AllConnections.FirstOrDefault(item =>
            item.Family == family
            && string.Equals(item.TargetId, targetId, StringComparison.Ordinal));

    private IEnumerable<LauncherConnectionViewModel> AllConnections =>
        _terminalConnections
            .Concat(_fileConnections)
            .Concat(_databaseConnections)
            .Concat(_kubernetesConnections);

    public bool HasWorkspaces => Workspaces.Count > 0;

    public bool HasNoWorkspaces => !HasWorkspaces;

    public bool HasConnections => TotalConnectionCount > 0;

    public bool HasNoConnections => !HasConnections;

    public bool HasTerminalConnections => Connections.Count > 0;

    public bool HasFileConnections => FileConnections.Count > 0;

    public bool HasDatabaseConnections => DatabaseConnections.Count > 0;

    public int TotalConnectionCount =>
        Connections.Count + FileConnections.Count + DatabaseConnections.Count + KubernetesConnections.Count;

    public bool HasScreens => Screens.Count > 0;

    public bool HasNoScreens => !HasScreens;

    public bool HasMoreConnectionsThanPreview => TotalConnectionCount > ConnectionsPreview.Count;

    public bool HasMoreScreensThanPreview => Screens.Count > ScreensPreview.Count;

    public bool HasSearchResults => SearchResults.Count > 0;

    public bool HasNoSearchResults => !HasSearchResults;

    public string SearchEmptyState => string.IsNullOrWhiteSpace(SearchQuery)
        ? "No commands or saved launch targets are available."
        : $"No commands or launch targets match ‘{SearchQuery.Trim()}’.";

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            ThrowIfDisposed();
            if (SetProperty(ref _searchQuery, value))
            {
                OnPropertyChanged(nameof(SearchEmptyState));
                RefreshSearchResults(preserveSelection: false);
            }
        }
    }

    public LauncherSearchResultViewModel? SelectedSearchResult
    {
        get => _selectedSearchResult;
        set
        {
            ThrowIfDisposed();
            SetProperty(ref _selectedSearchResult, value);
        }
    }

    public void ApplyCatalog(
        IReadOnlyList<LauncherWorkspaceViewModel> workspaces,
        IReadOnlyList<LauncherConnectionViewModel> connections,
        IReadOnlyList<LauncherConnectionViewModel> fileConnections,
        IReadOnlyList<LauncherConnectionViewModel> databaseConnections,
        IReadOnlyList<LauncherScreenViewModel> screens,
        IReadOnlyList<LauncherConnectionViewModel>? kubernetesConnections = null)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(workspaces);
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(fileConnections);
        ArgumentNullException.ThrowIfNull(databaseConnections);
        ArgumentNullException.ThrowIfNull(screens);

        ReplaceIfChanged(Workspaces, workspaces, static (a, b) => a.PresentsSameAs(b));
        _terminalConnections = connections;
        _fileConnections = fileConnections;
        _databaseConnections = databaseConnections;
        _kubernetesConnections = kubernetesConnections ?? [];
        ProjectConnections();
        ReplaceIfChanged(Screens, screens, static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(
            ScreensPreview,
            [.. Screens.Take(HomePreviewScreenCount)],
            static (a, b) => a.PresentsSameAs(b));

        NotifyCatalogStateChanged();
    }

    public void RefreshSearchResults(bool preserveSelection = true)
    {
        ThrowIfDisposed();
        var selectedTarget = preserveSelection ? SelectedSearchResult?.Target : null;
        var candidates = _candidateSource!();
        var results = LauncherSearchProjection.Search(SearchQuery, candidates);

        // A refresh that presents the same rows must not rebuild the list. That
        // would destroy realized controls and move the row under the pointer.
        if (!PresentsSameResults(SearchResults, results))
        {
            Replace(SearchResults, results);
            SelectedSearchResult = LauncherSearchProjection.ResolveAvailableSelection(
                results,
                selectedTarget);
        }

        OnPropertyChanged(nameof(HasSearchResults));
        OnPropertyChanged(nameof(HasNoSearchResults));
        OnPropertyChanged(nameof(SearchEmptyState));
    }

    public void SelectFirstAvailableSearchResult()
    {
        ThrowIfDisposed();
        var index = LauncherSearchProjection.FindNextAvailableIndex(
            SearchResults,
            currentIndex: -1,
            direction: 1);
        SelectedSearchResult = index < 0 ? null : SearchResults[index];
    }

    public void MoveSearchSelection(int direction)
    {
        ThrowIfDisposed();
        var currentIndex = SelectedSearchResult is null
            ? -1
            : SearchResults.IndexOf(SelectedSearchResult);
        var nextIndex = LauncherSearchProjection.FindNextAvailableIndex(
            SearchResults,
            currentIndex,
            direction);
        SelectedSearchResult = nextIndex < 0 ? null : SearchResults[nextIndex];
    }

    public LauncherSearchTarget? ConfirmSearchSelection()
    {
        ThrowIfDisposed();
        return LauncherSearchProjection.ConfirmSelection(SelectedSearchResult);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _candidateSource = null;
    }

    /// <summary>
    /// Fills the lists the workspace in front sees from every saved
    /// connection: a connection another workspace owns is left out.
    /// </summary>
    private void ProjectConnections()
    {
        ReplaceIfChanged(EveryTerminalConnection, _terminalConnections, static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(
            SharedTerminalConnections,
            [.. _terminalConnections.Where(item => item.Owner is null)],
            static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(Connections, Visible(_terminalConnections), static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(FileConnections, Visible(_fileConnections), static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(
            DatabaseConnections,
            Visible(_databaseConnections),
            static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(
            KubernetesConnections,
            Visible(_kubernetesConnections),
            static (a, b) => a.PresentsSameAs(b));
        ReplaceIfChanged(
            ConnectionsPreview,
            [.. Connections
                .Concat(FileConnections)
                .Concat(DatabaseConnections)
                .Concat(KubernetesConnections)
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Take(HomePreviewConnectionCount)],
            static (a, b) => a.PresentsSameAs(b));
    }

    private IReadOnlyList<LauncherConnectionViewModel> Visible(
        IReadOnlyList<LauncherConnectionViewModel> connections) =>
        connections.All(item => item.Owner is null)
            ? connections
            : [.. connections.Where(item => item.Owner is not { } owner || owner == _scope)];

    private void NotifyCatalogStateChanged()
    {
        OnPropertyChanged(nameof(FilteredConnections));
        OnPropertyChanged(nameof(HasNoFilteredConnections));
        OnPropertyChanged(nameof(HasNoMatchingConnections));
        OnPropertyChanged(nameof(HasSharedConnections));
        OnPropertyChanged(nameof(HasNoSharedConnections));
        OnPropertyChanged(nameof(HasWorkspaces));
        OnPropertyChanged(nameof(HasNoWorkspaces));
        OnPropertyChanged(nameof(HasConnections));
        OnPropertyChanged(nameof(HasNoConnections));
        OnPropertyChanged(nameof(HasTerminalConnections));
        OnPropertyChanged(nameof(HasFileConnections));
        OnPropertyChanged(nameof(HasDatabaseConnections));
        OnPropertyChanged(nameof(TotalConnectionCount));
        OnPropertyChanged(nameof(HasScreens));
        OnPropertyChanged(nameof(HasNoScreens));
        OnPropertyChanged(nameof(HasMoreConnectionsThanPreview));
        OnPropertyChanged(nameof(HasMoreScreensThanPreview));
    }

    private static bool PresentsSameResults(
        IReadOnlyList<LauncherSearchResultViewModel> current,
        IReadOnlyList<LauncherSearchResultViewModel> candidate)
    {
        if (current.Count != candidate.Count)
        {
            return false;
        }

        for (var index = 0; index < current.Count; index++)
        {
            if (!current[index].PresentsSameAs(candidate[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static void ReplaceIfChanged<T>(
        ObservableCollection<T> target,
        IReadOnlyList<T> values,
        Func<T, T, bool> presentsSame)
    {
        if (target.Count == values.Count)
        {
            var unchanged = true;
            for (var index = 0; index < values.Count; index++)
            {
                if (!presentsSame(target[index], values[index]))
                {
                    unchanged = false;
                    break;
                }
            }

            if (unchanged)
            {
                return;
            }
        }

        Replace(target, values);
    }

    private static void Replace<T>(
        ObservableCollection<T> target,
        IEnumerable<T> values)
    {
        target.Clear();
        foreach (var value in values)
        {
            target.Add(value);
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
