namespace Asura.Application;

/// <summary>
/// Recognizes only raw results that reproduce one complete catalog table without
/// aliases. Partial, computed, ambiguous, keyless, and view results deliberately
/// have no table provenance.
/// </summary>
public static class DatabaseQueryProvenanceResolver
{
    // A candidate only identifies which metadata to fetch. It does not authorize edits.
    public static DatabaseTableDescriptor? FindSourceTable(
        DatabaseQueryPage page,
        IEnumerable<DatabaseTableDescriptor> catalog)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(catalog);

        var source = page.Columns.FirstOrDefault()?.BaseObject;
        if (source is null || page.Columns.Any(column =>
            column.BaseObject != source
            || (column.BaseColumnName is not null && !string.Equals(
                column.Name, column.BaseColumnName, StringComparison.Ordinal))))
        {
            return null;
        }

        DatabaseTableDescriptor? table = null;
        foreach (var candidate in catalog)
        {
            if (!MatchesReportedIdentity(candidate.Id, source))
            {
                continue;
            }

            if (table is not null)
            {
                return null;
            }

            table = candidate;
        }

        return table is { Kind: DatabaseTableKind.Table } ? table : null;
    }

    public static DatabaseQueryTableProvenance? ResolveExactTableProjection(
        DatabaseQueryPage page,
        IReadOnlyList<DatabaseTableDescriptor> catalog,
        DatabaseObjectDetails details)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(details);

        if (page.Columns.Count == 0
            || page.Columns.Count != details.Columns.Count
            || details.PrimaryKey.Count == 0)
        {
            return null;
        }

        var table = FindSourceTable(page, catalog);
        if (table is null || details.Object != table)
        {
            return null;
        }

        var metadataColumns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in details.Columns)
        {
            if (!metadataColumns.Add(column.Name))
            {
                return null;
            }
        }

        var projectedColumns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in page.Columns)
        {
            // SqlClient may omit BaseColumnName. FindSourceTable already ruled
            // out mixed origins and reported aliases.
            if (string.IsNullOrWhiteSpace(column.Name)
                || !metadataColumns.Contains(column.Name)
                || !projectedColumns.Add(column.Name))
            {
                return null;
            }
        }

        if (!projectedColumns.SetEquals(metadataColumns)
            || details.PrimaryKey.Any(key => !projectedColumns.Contains(key.Name)))
        {
            return null;
        }

        return new DatabaseQueryTableProvenance(table, details);
    }

    private static bool MatchesReportedIdentity(
        DatabaseObjectId catalogObject,
        DatabaseObjectId reportedObject) =>
        string.Equals(catalogObject.Name, reportedObject.Name, StringComparison.Ordinal)
        && QualifierMatches(catalogObject.Schema, reportedObject.Schema)
        && QualifierMatches(catalogObject.Catalog, reportedObject.Catalog);

    private static bool QualifierMatches(string? catalogValue, string? reportedValue) =>
        string.Equals(catalogValue, reportedValue, StringComparison.Ordinal);
}
