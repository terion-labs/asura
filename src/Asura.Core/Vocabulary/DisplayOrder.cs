using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// The order of names, titles and labels a person reads in a list: the
/// region's alphabet (<see cref="CultureInfo.CurrentCulture"/>), ignoring
/// case, with digits compared as numbers, so "item2" comes before "item10"
/// and "Ärger" before "Zebra". Names that compare equal that way fall back to
/// ordinal order, so a sort is the same on every run.
///
/// Keys, identifiers, dictionary comparers and anything persisted or compared
/// for equality stay ordinal; this is only for what is shown.
/// </summary>
public sealed class DisplayOrder : IComparer<string?>
{
    private const CompareOptions Options = CompareOptions.IgnoreCase | CompareOptions.NumericOrdering;

    private DisplayOrder()
    {
    }

    /// <summary>The comparer for <c>OrderBy(item =&gt; item.Name, DisplayOrder.Instance)</c>.</summary>
    public static DisplayOrder Instance { get; } = new();

    /// <summary>Compares two names for display; null sorts first.</summary>
    public static int CompareIn(CultureInfo culture, string? x, string? y)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var order = culture.CompareInfo.Compare(x, y, Options);
        return order != 0 ? order : string.CompareOrdinal(x, y);
    }

    public int Compare(string? x, string? y) => CompareIn(CultureInfo.CurrentCulture, x, y);
}
