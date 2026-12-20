using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Asura.App.ViewModels;

/// <summary>
/// Bound both the row count and the UTF-16 text retained by log follow or
/// search. Publish one reset per page to avoid per-line container churn.
/// </summary>
internal sealed class DockerLogWindow(int rowLimit = 5_000, int byteLimit = 32 * 1024 * 1024)
    : ObservableCollection<DockerLogRowViewModel>
{
    public string? OldestTimestamp => this.FirstOrDefault(row => row.Timestamp.Length > 0)?.Timestamp;

    public string? NewestTimestamp => this.LastOrDefault(row => row.Timestamp.Length > 0)?.Timestamp;

    public bool Replace(IEnumerable<DockerLogRowViewModel> source, bool keepNewest)
    {
        var rows = source.ToArray();
        var remaining = byteLimit;
        var retained = 0;
        while (retained < rows.Length && retained < rowLimit)
        {
            var row = keepNewest ? rows[^(retained + 1)] : rows[retained];
            var bytes = checked((row.Timestamp.Length + row.Message.Length) * sizeof(char));
            if (bytes > remaining)
            {
                break;
            }

            remaining -= bytes;
            retained++;
        }

        var first = keepNewest ? rows.Length - retained : 0;
        CheckReentrancy();
        Items.Clear();
        for (var index = first; index < first + retained; index++)
        {
            Items.Add(rows[index]);
        }

        // Both the count and every indexed item can change in one page.
        OnPropertyChanged(new PropertyChangedEventArgs(null));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        return retained != rows.Length;
    }
}
