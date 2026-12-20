using System.Globalization;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// A preview belongs to this editor only. Refresh never writes into the
/// connection draft, even when the same alias now points at another host.
/// </summary>
public sealed class SshConfigPickerViewModel : ObservableObject
{
    private SshConfigAlias? _selected;

    public string? Source { get; private set; }

    public IReadOnlyList<SshConfigAlias> Aliases { get; private set; } = [];

    public string? Notice { get; private set; }

    public bool IsLoading { get; private set; }

    public bool HasSource => Source is not null;

    public bool HasAliases => Aliases.Count > 0;

    public bool HasNotice => Notice is not null;

    public SshConfigAlias? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(Destination));
                OnPropertyChanged(nameof(CanApply));
            }
        }
    }

    public bool CanApply => Selected is not null && Aliases.Contains(Selected);

    public string? Destination => Selected?.Endpoint is { } endpoint
        ? ConnectionsText.EditorEndpointSummary(
            $"{endpoint.Username}@{endpoint.Host}", endpoint.Port.ToString(CultureInfo.InvariantCulture))
        : null;

    internal async Task ReadAsync(
        string source,
        Func<Task<Stream>> open,
        CancellationToken cancellationToken)
    {
        if (IsLoading)
        {
            return;
        }

        var previous = string.Equals(Source, source, StringComparison.Ordinal) ? Selected?.Name : null;
        Source = source;
        IsLoading = true;
        Selected = null;
        Aliases = [];
        Notice = null;
        NotifyState();
        try
        {
            await using var stream = await open();
            var preview = await Task.Run(
                () => SshConfigDiscovery.ReadAsync(stream, Environment.UserName, cancellationToken),
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ShowPreview(source, preview, previous);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException
            or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            Notice = ConnectionsText.SshConfigUnreadable;
        }
        finally
        {
            IsLoading = false;
            NotifyState();
        }
    }

    internal void ShowPreview(string source, SshConfigPreview preview, string? previous = null)
    {
        Source = source;
        Aliases = preview.Aliases;
        var messages = new List<string>();
        if (!HasAliases)
        {
            messages.Add(ConnectionsText.SshConfigEmpty);
        }

        if (preview.HasSkippedSettings)
        {
            messages.Add(ConnectionsText.SshConfigSkipped);
        }

        if (preview.SkippedDirectives.Count > 0)
        {
            messages.Add(string.Join(", ", preview.SkippedDirectives));
        }

        Notice = messages.Count > 0 ? string.Join(Environment.NewLine, messages) : null;
        NotifyState();
        Selected = previous is null
            ? Aliases.FirstOrDefault()
            : Aliases.FirstOrDefault(alias => string.Equals(alias.Name, previous, StringComparison.OrdinalIgnoreCase));
    }

    private void NotifyState()
    {
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(HasSource));
        OnPropertyChanged(nameof(Aliases));
        OnPropertyChanged(nameof(HasAliases));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(CanApply));
    }
}
