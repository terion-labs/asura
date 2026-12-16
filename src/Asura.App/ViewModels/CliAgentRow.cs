using Asura.Application;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public sealed class CliAgentRow : ObservableObject
{
    private readonly DateTimeOffset _createdAt;
    private TerminalActivitySnapshot? _displayed;
    private string _label = string.Empty;
    private string _path = string.Empty;
    private string _state = string.Empty;
    private string _group = string.Empty;
    private string _provider = string.Empty;
    private ActivitySummary _activity;
    private TerminalActivityRecord? _primary;
    private bool _expanded;
    private bool _hasUnseen;

    internal CliAgentRow(TerminalRuntimePanelViewModel panel, DateTimeOffset now)
    {
        Panel = panel;
        Session = panel.TerminalActivity;
        _createdAt = now;
    }

    internal TerminalRuntimePanelViewModel Panel { get; }
    internal TerminalActivityView Session { get; }
    internal DateTimeOffset WaitingSince => _primary?.ChangedAtUtc ?? _createdAt;
    internal bool Blocked => _primary?.State == TerminalActivityState.Blocked;
    internal bool Running => Session.Snapshot.Records.Any(item => item.State == TerminalActivityState.Working);
    internal bool Idle => _primary?.State is TerminalActivityState.Idle;
    internal int Priority => Blocked ? 0 : HasUnseen && Activity.Failed > 0 ? 1 : Running ? 2 : HasUnseen ? 3 : 4;
    public bool HasUnseen => _hasUnseen;
    public string Label => _label;
    public string Path => _path;
    public string State => _state;
    public string Provider => _provider;
    public ActivitySummary Activity => _activity;
    public Symbol Icon => Provider switch
    {
        var name when string.Equals(name, ShellText.CliCodex, StringComparison.Ordinal) => Symbol.Code,
        var name when string.Equals(name, ShellText.CliClaude, StringComparison.Ordinal) => Symbol.Star,
        _ => Symbol.WindowConsole,
    };

    public string Group
    {
        get => _group;
        internal set => SetProperty(ref _group, value);
    }

    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (SetProperty(ref _expanded, value))
            {
                OnPropertyChanged(nameof(Details));
            }
        }
    }

    public string? Name
    {
        get => Session.Name;
        set
        {
            if (!string.Equals(value, Session.Name, StringComparison.Ordinal))
            {
                Session.Name = value;
                OnPropertyChanged();
            }
        }
    }

    public bool Pinned
    {
        get => Session.IsPinned;
        set
        {
            Session.IsPinned = value;
            OnPropertyChanged();
        }
    }

    public bool Muted
    {
        get => Session.IsMuted;
        set
        {
            Session.IsMuted = value;
            OnPropertyChanged();
        }
    }

    public string Details => !Expanded ? string.Empty : string.Join(
        Environment.NewLine,
        Session.Snapshot.Records
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .Select(DescribeRecord));

    private static string DescribeRecord(TerminalActivityRecord record)
    {
        var indent = record.Id.Length == 0 ? string.Empty : new string(' ', 2 + (record.Id.Count(c => c == '/') * 2));
        return indent + string.Join(" · ", new[]
        {
            record.Id, record.Title, TerminalActivityView.StateLabel(record),
            record.Progress is { } value ? PercentText.Format(value) : null,
            record.Message,
        }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    // Protocol identifiers select presentation only. They cannot select a
    // command, grant a lease or choose a terminal to send input to.
    internal static string? KnownProvider(string? app) => app?.ToUpperInvariant() switch
    {
        "CODEX" or "CODEX-CLI" or "OPENAI-CODEX" => ShellText.CliCodex,
        "CLAUDE" or "CLAUDE-CODE" or "CLAUDE_CODE" => ShellText.CliClaude,
        _ => null,
    };

    internal static string? Identify(TerminalActivityView session)
    {
        string? retained = null;
        foreach (var item in session.Snapshot.Records)
        {
            if (item.Source == TerminalActivitySource.Program
                && (item.IsLive || session.HasUnseen(item))
                && KnownProvider(item.App) is { } name)
            {
                if (item.IsLive)
                {
                    return name;
                }

                retained ??= name;
            }
        }

        return KnownProvider(session.IncludedApp) ?? session.IncludedApp ?? retained;
    }

    internal void Refresh(string provider, string workspace, string tab, DateTimeOffset now)
    {
        if (SetProperty(ref _provider, provider, nameof(Provider)))
        {
            OnPropertyChanged(nameof(Icon));
        }

        SetProperty(ref _label, string.IsNullOrWhiteSpace(Name) ? Panel.Title : Name.Trim(), nameof(Label));
        SetProperty(ref _path, string.Equals(tab, Panel.Title, StringComparison.Ordinal)
            ? $"{workspace} › {tab}"
            : $"{workspace} › {tab} › {Panel.Title}", nameof(Path));
        SetProperty(ref _activity, Panel.LiveActivity, nameof(Activity));
        var snapshot = Session.Snapshot;
        var unseen = snapshot.Records.Any(Session.HasUnseen);
        if (!ReferenceEquals(snapshot, _displayed) || unseen != HasUnseen)
        {
            _displayed = snapshot;
            SetProperty(ref _hasUnseen, unseen, nameof(HasUnseen));
            _primary = snapshot.Records
                .Where(item => item.Source is TerminalActivitySource.Program or TerminalActivitySource.Interactive
                    && (item.IsLive || Session.HasUnseen(item)))
                .OrderBy(item => item.State switch
                {
                    TerminalActivityState.Blocked => 0,
                    TerminalActivityState.Error when Session.HasUnseen(item) => 1,
                    TerminalActivityState.Working => 2,
                    TerminalActivityState.Done when Session.HasUnseen(item) => 3,
                    _ => 4,
                })
                .ThenBy(item => item.ChangedAtUtc)
                .FirstOrDefault();
            OnPropertyChanged(nameof(Details));
        }

        var status = _primary is null ? ShellText.CliUnavailable : TerminalActivityView.StateLabel(_primary);
        var percent = _primary?.Progress is { } progress ? $" · {PercentText.Format(progress)}" : string.Empty;
        SetProperty(ref _state, $"{status}{percent} · {DurationText.Abbreviated(now - WaitingSince)}", nameof(State));
    }

    internal void MarkSeen() => Session.MarkSeen(_displayed?.Revision ?? 0);
}
