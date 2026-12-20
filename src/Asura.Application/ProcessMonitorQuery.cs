namespace Asura.Application;

public sealed record ProcessMonitorQuery(
    int MaximumResults = ProcessMonitorQuery.DefaultMaximumResults,
    ProcessMonitorSort Sort = ProcessMonitorSort.CpuDescending,
    int Offset = 0,
    string? NameContains = null,
    int? ProcessId = null,
    string? SearchText = null)
{
    public const int DefaultMaximumResults = 250;
    public const int MaximumAllowedResults = 512;

    public bool IsValid =>
        MaximumResults is > 0 and <= MaximumAllowedResults
        && Enum.IsDefined(Sort)
        && Offset is >= 0 and <= 1_000_000
        && (NameContains is null
            || NameContains.Length is > 0 and <= 128
            && !NameContains.Any(char.IsControl))
        && ProcessId is null or > 0
        && (SearchText is null || SearchText.Length <= 512 && !SearchText.Any(char.IsControl));

    public static IEnumerable<ProcessMonitorEntry> Search(
        IEnumerable<ProcessMonitorEntry> entries,
        string? text)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (string.IsNullOrWhiteSpace(text))
        {
            return entries;
        }

        var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return entries.Where(entry =>
        {
            string? pid = null;
            foreach (var term in terms)
            {
                if (!entry.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    && !(pid ??= entry.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .Contains(term, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        });
    }
}
