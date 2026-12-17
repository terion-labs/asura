using System.Text.Json.Nodes;
using Asura.Application;
using Asura.Core;

namespace Asura.App.ViewModels;

/// <summary>Ephemeral delegation tree. Display names and terminal output never confer access.</summary>
internal sealed class CliParticipant
{
    private readonly List<JsonObject> _messages = [];
    private readonly Queue<JsonObject> _history = [];
    private TaskCompletionSource _changed = NewSignal();
    private long _sequence;
    private readonly CancellationTokenSource _revocation;
    private bool _revoked;
    private string? _lastState;

    internal CliParticipant(WorkspaceInstanceId workspace, SessionId session, string name, CliParticipant? parent = null)
    {
        Workspace = workspace;
        Session = session;
        Name = name;
        Parent = parent;
        _revocation = parent is null ? new CancellationTokenSource()
            : CancellationTokenSource.CreateLinkedTokenSource(parent.Lifetime);
        Lifetime = _revocation.Token;
    }

    internal WorkspaceInstanceId Workspace { get; }
    internal SessionId Session { get; }
    internal string Name { get; }
    internal CliParticipant? Parent { get; }
    internal CancellationToken Lifetime { get; }
    internal int Depth => (Parent?.Depth ?? -1) + 1;
    internal int MaxDepth { get; private set; } = 3;
    internal int MaxWorkers { get; private set; } = 8;
    internal bool AwaitingTurn { get; set; }

    internal bool Limit(int workers, int depth)
    {
        if (Parent is not null || workers < 0 || workers > MaxWorkers || depth < 0 || depth > MaxDepth)
        {
            return false;
        }

        MaxWorkers = workers;
        MaxDepth = depth;
        return true;
    }
    internal CliParticipant Root => Parent?.Root ?? this;
    internal int PendingStarts { get; set; }
    internal Task Changed => _changed.Task;

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal void Revoke()
    {
        if (!_revoked)
        {
            _revoked = true;
            Notify("ended");
            _revocation.Cancel();
            _revocation.Dispose();
            _messages.Clear();
            _history.Clear();
        }
    }

    internal void Notify(string state)
    {
        if (!string.Equals(state, _lastState, StringComparison.Ordinal))
        {
            AwaitingTurn = false;
            _lastState = state;
            if (state is "blocked" or "done" or "error" or "ended")
            {
                Parent?.Post(this, state, null);
            }
        }
    }

    internal bool Post(CliParticipant sender, string kind, string? text)
    {
        if (Lifetime.IsCancellationRequested || sender.Workspace != Workspace)
        {
            return false;
        }

        if (_messages.Count == 64)
        {
            // Never silently displace a reply with a status notification.
            var index = _messages.FindIndex(item => item["text"] is null);
            if (index < 0)
            {
                return false;
            }

            _messages.RemoveAt(index);
        }

        var message = Remember(sender, kind, text);
        _messages.Add(message);
        _changed.TrySetResult();
        _changed = NewSignal();
        return true;
    }

    internal JsonObject Remember(CliParticipant sender, string kind, string? text)
    {
        var message = new JsonObject
        {
            ["sequence"] = ++_sequence,
            ["from"] = sender.Session.Value,
            ["name"] = sender.Name,
            ["kind"] = kind,
            ["text"] = text,
        };
        _history.Enqueue(message);
        if (_history.Count > 64)
        {
            _history.Dequeue();
        }

        return message;
    }

    private static bool Matches(JsonObject item, CliParticipant? sender) =>
        sender is null || string.Equals(item["from"]?.GetValue<string>(), sender.Session.Value, StringComparison.Ordinal);

    internal bool HasMessages(CliParticipant? sender) => _messages.Exists(item => Matches(item, sender));

    internal JsonArray Messages(bool history, CliParticipant? sender = null)
    {
        var result = new JsonArray();
        IEnumerable<JsonObject> source = history ? _history : _messages.Where(item => Matches(item, sender));
        foreach (var item in source)
        {
            result.Add(item.DeepClone());
        }

        if (!history)
        {
            _messages.RemoveAll(item => Matches(item, sender));
        }

        return result;
    }

    internal static string Status(TerminalActivitySnapshot snapshot)
    {
        if (snapshot.IsExited)
        {
            return "ended";
        }

        var state = "unknown";
        foreach (var item in snapshot.Records)
        {
            if (!item.IsLive || item.Source != TerminalActivitySource.Program)
            {
                continue;
            }

            if (item.State == TerminalActivityState.Blocked)
            {
                return "blocked";
            }

            if (item.State == TerminalActivityState.Working)
            {
                state = "working";
            }
            else if (item.State is TerminalActivityState.Error or TerminalActivityState.Paused)
            {
                state = "error";
            }
            else if (state is "unknown" && item.Id.Length == 0)
            {
                state = item.State.ToString().ToLowerInvariant();
            }
        }

        return state;
    }
}
