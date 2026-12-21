using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

internal static class LauncherSearchProjection
{
    private const int NoMatch = int.MaxValue;

    public static IReadOnlyList<LauncherSearchResultViewModel> Search(
        string? query,
        IEnumerable<LauncherSearchResultViewModel> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var normalizedQuery = query?.Trim() ?? string.Empty;

        var words = normalizedQuery.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return [.. candidates
            .Select((candidate, sourceIndex) => new
            {
                Candidate = candidate,
                SourceIndex = sourceIndex,
                Score = Score(candidate, normalizedQuery, words),
            })
            .Where(item => item.Score != NoMatch)
            .OrderBy(item => item.Score)
            .ThenBy(item => item.Candidate.IsAvailable ? 0 : 1)
            .ThenBy(item => item.Candidate.Kind)
            .ThenBy(item => item.Candidate.Kind == LauncherSearchResultKind.RecentSession
                ? item.SourceIndex
                : 0)
            .ThenBy(item => item.Candidate.Group, DisplayOrder.Instance)
            .ThenBy(item => item.Candidate.Title, DisplayOrder.Instance)
            .ThenBy(item => StableTargetId(item.Candidate.Target), StringComparer.Ordinal)
            .Select(item => item.Candidate)];
    }

    public static int FindNextAvailableIndex(
        IReadOnlyList<LauncherSearchResultViewModel> items,
        int currentIndex,
        int direction)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0 || direction == 0)
        {
            return -1;
        }

        var step = Math.Sign(direction);
        var start = currentIndex < 0
            ? step > 0 ? 0 : items.Count - 1
            : Mod(currentIndex + step, items.Count);
        for (var visited = 0; visited < items.Count; visited++)
        {
            var index = Mod(start + (visited * step), items.Count);
            if (items[index].IsAvailable)
            {
                return index;
            }
        }

        return -1;
    }

    public static LauncherSearchResultViewModel? ResolveAvailableSelection(
        IReadOnlyList<LauncherSearchResultViewModel> items,
        LauncherSearchTarget? preferredTarget)
    {
        ArgumentNullException.ThrowIfNull(items);
        return preferredTarget is null
            ? items.FirstOrDefault(item => item.IsAvailable)
            : items.FirstOrDefault(item =>
                item.IsAvailable
                && item.Target.IdentifiesSameAs(preferredTarget))
                ?? items.FirstOrDefault(item => item.IsAvailable);
    }

    public static LauncherSearchTarget? ConfirmSelection(
        LauncherSearchResultViewModel? selected) =>
        selected is { IsAvailable: true } ? selected.Target : null;

    private static int Score(LauncherSearchResultViewModel candidate, string query, string[] words)
    {
        if (query.Length == 0)
        {
            return 0;
        }

        var titleScore = MatchScore(candidate.Title, query);
        if (titleScore != NoMatch)
        {
            return titleScore == 0 && candidate.Target is LauncherSearchTarget.OpenPanel ? -1 : titleScore;
        }

        // The group label is in the current language, so "Verbindung" finds a
        // connection as "connection" does.
        var secondaryScore = candidate.SearchTerms
            .Prepend(candidate.Group)
            .Select(term => MatchScore(term, query))
            .DefaultIfEmpty(NoMatch)
            .Min();
        if (secondaryScore != NoMatch)
        {
            return secondaryScore + 30;
        }

        // Rank an exact phrase above words scattered across workspace, tab,
        // panel or connection names. Every word must occur somewhere.
        return words.Length > 1 && words.All(word =>
            candidate.Title.Contains(word, StringComparison.OrdinalIgnoreCase)
            || candidate.Group.Contains(word, StringComparison.OrdinalIgnoreCase)
            || candidate.SearchTerms.Any(term => term.Contains(word, StringComparison.OrdinalIgnoreCase)))
            ? 60
            : NoMatch;
    }

    private static int MatchScore(string value, string query)
    {
        if (string.Equals(value, query, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (value.StartsWith(query, StringComparison.OrdinalIgnoreCase))
        {
            return 10;
        }

        return value.Contains(query, StringComparison.OrdinalIgnoreCase) ? 20 : NoMatch;
    }

    private static string StableTargetId(LauncherSearchTarget target) => target switch
    {
        LauncherSearchTarget.OpenPanel panel =>
            $"open:{panel.WorkspaceId.Value}:{panel.TabId.Value}:{panel.PanelId.Value}",
        LauncherSearchTarget.CreatePanel createPanel => $"create:{createPanel.Kind}",
        LauncherSearchTarget.Command command =>
            $"command:{command.Id.Value}{command.InvocationKey}",
        LauncherSearchTarget.Connection connection => $"connection:{connection.Id.Value}",
        LauncherSearchTarget.FileConnection fileConnection =>
            $"file-connection:{fileConnection.Id.Value}",
        LauncherSearchTarget.DatabaseConnection databaseConnection =>
            $"database-connection:{databaseConnection.Id.Value}",
        LauncherSearchTarget.KubernetesConnection kubernetes => $"kubernetes-connection:{kubernetes.Id.Value}",
        LauncherSearchTarget.Screen screen => $"screen:{screen.Id.Value}",
        LauncherSearchTarget.Workspace workspace => $"workspace:{workspace.Id.Value}",
        LauncherSearchTarget.RecentSession recent => $"recent:{recent.Id.Value}",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };

    private static int Mod(int value, int modulus) => (value % modulus + modulus) % modulus;
}
