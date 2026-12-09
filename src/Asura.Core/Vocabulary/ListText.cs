namespace Asura.Core.Vocabulary;

/// <summary>
/// Lists in prose, with the separators and the final conjunction of the
/// language (<see cref="FormatsText"/>). A list of names, paths or values that
/// is not prose, such as a command line or text for the model, uses
/// <see cref="string.Join(string, IEnumerable{string})"/> instead.
/// </summary>
public static class ListText
{
    /// <summary>A list without a conjunction: "web, api, db".</summary>
    public static string Join(IEnumerable<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        string? list = null;
        foreach (var item in items)
        {
            list = list is null ? item : FormatsText.ListItem(list, item);
        }

        return list ?? string.Empty;
    }

    /// <summary>A list in a sentence: "camera", "camera and microphone", "camera, microphone and location".</summary>
    public static string JoinAnd(IEnumerable<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        IReadOnlyList<string> all = [.. items];
        switch (all.Count)
        {
            case 0:
                return string.Empty;
            case 1:
                return all[0];
            case 2:
                return FormatsText.ListAndPair(all[0], all[1]);
        }

        var list = all[0];
        for (var index = 1; index < all.Count - 1; index++)
        {
            list = FormatsText.ListAndMiddle(list, all[index]);
        }

        return FormatsText.ListAndEnd(list, all[^1]);
    }
}
