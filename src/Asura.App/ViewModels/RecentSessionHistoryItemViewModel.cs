using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public sealed record RecentSessionHistoryItemViewModel(
    RecentSessionRecord Record,
    bool CanOpen,
    DateTimeOffset ObservedAt,
    string? SourceTransport = null,
    string? SourceEndpoint = null,
    bool IsListed = true)
{
    public SessionId SessionId => Record.SessionId;

    public DefinitionKey SourceDefinition => Record.SourceDefinition;

    public PanelKind PanelKind => Record.Kind;

    public RecentSessionOutcome Outcome => Record.Outcome;

    public string Title => Record.Title;

    public string PanelKindName => PanelKindLabel(PanelKind);

    public string OutcomeName => OutcomeLabel(Outcome);

    public string Detail => $"{PanelKindName} · {OutcomeName}";

    /// <summary>
    /// What reopening this row would actually connect to. A row identifies a
    /// session by the definition behind it, so the endpoint is resolved from the
    /// saved definition rather than stored in history — history keeps metadata,
    /// and an endpoint copied at session time would go stale the moment the
    /// connection was edited.
    /// </summary>
    public string Endpoint => SourceEndpoint ?? SourceIdentifier;

    public bool HasEndpoint => !string.IsNullOrWhiteSpace(Endpoint);

    /// <summary>
    /// The transport badge — SSH, Docker, Local — falling back to the definition
    /// kind for a session whose definition has since been deleted, where there is
    /// no transport left to name.
    /// </summary>
    public string SourceKind => SourceTransport ?? SourceKindLabel(SourceDefinition.Kind);

    /// <summary>
    /// Rows are scanned by shape before they are read, so the glyph has to track
    /// the transport rather than being a terminal icon on every row.
    /// </summary>
    public Symbol SourceGlyph => SourceTransport switch
    {
        "Docker" => Symbol.Box,
        "WSL" => Symbol.Desktop,
        _ when string.Equals(SourceTransport, KindBadges.Connection(ConnectionKind.Local), StringComparison.Ordinal) => Symbol.Desktop,
        null when SourceDefinition.Kind == ScreenDefinition.Kind => Symbol.Grid,
        null when SourceDefinition.Kind == WorkspaceDefinition.Kind => Symbol.Layer,
        _ => Symbol.WindowConsole,
    };

    public string SourceIdentifier => SourceDefinition.Value;

    public string SessionIdentifier => SessionId.Value;

    public string LastUsed => DateText.FormatRelative(Record.LastUsedAt, ObservedAt);

    public string Started => DateText.Format(Record.StartedAt);

    public string Ended => Record.EndedAt is { } endedAt
        ? DateText.Format(endedAt)
        : ShellText.HistoryInProgress;

    public string Duration => Record.EndedAt is { } endedAt
        ? DurationText.Abbreviated(endedAt - Record.StartedAt)
        : ShellText.HistoryInProgress;

    public string ReopenStatus => CanOpen
        ? ShellText.HistoryReopenAvailable
        : ShellText.HistoryReopenUnavailable;

    /// <summary>
    /// Whether the row would look identical.
    ///
    /// Record equality cannot say: every refresh stamps a new
    /// <see cref="ObservedAt"/>, so two projections of the same session never
    /// compare equal and the list rebuilds every row — which drops whatever the
    /// pointer was hovering.
    /// </summary>
    public bool PresentsSameAs(RecentSessionHistoryItemViewModel other) =>
        other is not null
        && SessionId == other.SessionId
        && CanOpen == other.CanOpen
        && IsListed == other.IsListed
        && string.Equals(Title, other.Title, StringComparison.Ordinal)
        && string.Equals(Endpoint, other.Endpoint, StringComparison.Ordinal)
        && string.Equals(SourceKind, other.SourceKind, StringComparison.Ordinal)
        && string.Equals(LastUsed, other.LastUsed, StringComparison.Ordinal)
        && SourceGlyph == other.SourceGlyph;


    private static string PanelKindLabel(PanelKind kind) => PanelTypes.Name(kind);

    private static string OutcomeLabel(RecentSessionOutcome outcome) => outcome switch
    {
        RecentSessionOutcome.Active => ShellText.HistoryOutcomeActive,
        RecentSessionOutcome.GracefullyClosed => ShellText.HistoryOutcomeClosed,
        RecentSessionOutcome.ForceTerminated => ShellText.HistoryOutcomeForceTerminated,
        RecentSessionOutcome.Failed => ShellText.HistoryOutcomeFailed,
        RecentSessionOutcome.Cancelled => ShellText.HistoryOutcomeCanceled,
        RecentSessionOutcome.Interrupted => ShellText.HistoryOutcomeInterrupted,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
    };

    private static string SourceKindLabel(DefinitionKind kind) => kind switch
    {
        var value when value == ConnectionProfile.Kind => ShellText.HistorySourceConnection,
        var value when value == ScreenDefinition.Kind => ShellText.HistorySourceScreen,
        var value when value == WorkspaceDefinition.Kind => ShellText.HistorySourceWorkspace,
        _ => kind.Value,
    };
}
