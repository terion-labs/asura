using System.Collections.Immutable;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Auto: before a message is sent, the conversation's runtime asks the
/// decision model which of the person's models fits it, and the message goes
/// to that one. The selection stays on Auto; each run records the model used.
/// </summary>
public sealed partial class AgentChatViewModel
{
    private const int EarlierMessagesForRouting = 3;

    private readonly IAgentAutoRouteRuntime? _autoRuntime;
    private AgentAutoRoute? _autoRoute;
    private AgentRouteCandidate? _autoChoice;
    private bool _autoWanted = true;
    private bool _autoRouteInFlight;

    /// <summary>True when an Auto route is set up in Settings.</summary>
    public bool IsAutoAvailable => _autoRoute is not null;

    /// <summary>
    /// Auto is on for a panel until its person picks a model there, and can
    /// be turned back on from the model menu.
    /// </summary>
    public bool IsAutoSelected
    {
        get => _autoWanted && _autoRoute is not null;
        set
        {
            if (_autoWanted == value)
            {
                return;
            }

            _autoWanted = value;
            NotifyAutoChanged();
        }
    }

    public bool IsChoosingModel => _autoRouteInFlight;

    private string AutoModelName =>
        _autoChoice is not null && SelectedModel is { } model && HasConversation
            ? AgentText.AutoModelChosenName(model.DisplayName)
            : AgentText.AutoModelName;

    private void WatchAutoRoute()
    {
        if (_autoRuntime?.AutoRoutes is { } store)
        {
            store.Changed += OnAutoRouteChanged;
            _ = LoadAutoRouteAsync(store, _lifetime.Token);
        }
    }

    private void UnwatchAutoRoute()
    {
        if (_autoRuntime?.AutoRoutes is { } store)
        {
            store.Changed -= OnAutoRouteChanged;
        }
    }

    private void OnAutoRouteChanged(object? sender, EventArgs e)
    {
        _ = e;
        if (sender is IAgentAutoRouteStore store)
        {
            _ = LoadAutoRouteAsync(store, _lifetime.Token);
        }
    }

    private async Task LoadAutoRouteAsync(
        IAgentAutoRouteStore store,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await store.ReadAsync(cancellationToken);
            // A route that cannot be read leaves Auto off; Settings reports why.
            var route = result is { IsSuccess: true, Value.IsEnabled: true } ? result.Value : null;
            await _dispatcher.InvokeAsync(
                () =>
                {
                    if (_disposed || Equals(_autoRoute, route))
                    {
                        return;
                    }

                    _autoRoute = route;
                    _autoChoice = null;
                    NotifyAutoChanged();
                },
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException) when (_disposed)
        {
        }
    }

    /// <summary>
    /// Asks which model fits the draft, selects it, and sends. Whatever the
    /// router answers, the message is sent: with no usable answer it goes to
    /// the model already selected. The draft and its attachments cannot be
    /// changed while the router is asked, so what is sent is what was routed.
    /// </summary>
    private async Task SendRoutedAsync(
        AgentAutoRoute route,
        IAgentAutoRouteRuntime router,
        AgentTarget target,
        AgentPolicy policy,
        CancellationToken cancellationToken)
    {
        var context = new AgentRouteContext(
            Prompt,
            [.. Messages
                .Where(message => message.IsUserMessage)
                .Select(message => message.Content)
                .TakeLast(EarlierMessagesForRouting)],
            HasConversation ? _autoChoice : null);
        _autoRouteInFlight = true;
        OnPropertyChanged(nameof(IsChoosingModel));
        NotifyAvailabilityChanged();
        Status = AgentText.AutoChoosingModel;
        AgentRouteDecision? decision = null;
        try
        {
            decision = await router.RouteAsync(route, context, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ObjectDisposedException)
        {
            return;
        }
        finally
        {
            _autoRouteInFlight = false;
            OnPropertyChanged(nameof(IsChoosingModel));
            NotifyAvailabilityChanged();
            if (!_disposed)
            {
                Status = _runtime.Snapshot.Status;
            }
        }

        if (_disposed)
        {
            return;
        }

        if (decision is not null && IsAutoSelected)
        {
            SelectRouted(decision.Candidate);
        }

        await SendWithPolicyAsync(target, policy, cancellationToken, routed: true);
    }

    private void SelectRouted(AgentRouteCandidate candidate)
    {
        var provider = Providers.FirstOrDefault(profile => string.Equals(
            profile.Id.Value,
            candidate.Model.Provider,
            StringComparison.Ordinal));
        // A choice that cannot take the draft's images is not applied: the
        // message goes to the model already selected, which can.
        if (provider is null
            || !CanChangeProvider
            || (HasPendingImages && !provider.SupportsImageInput))
        {
            return;
        }

        _modelSelectionExplicit = true;
        SetSelectedProvider(provider);
        UpdateModels(provider, candidate.Model.Model);
        // A model that does not offer the candidate's effort keeps its own.
        if (ReasoningEfforts.FirstOrDefault(option => option.Value == candidate.Effort)
            is { } effort)
        {
            SelectedReasoningEffort = effort;
        }

        _autoChoice = candidate;
        OnPropertyChanged(nameof(SelectedModelName));
    }

    private void NotifyAutoChanged()
    {
        OnPropertyChanged(nameof(IsAutoAvailable));
        OnPropertyChanged(nameof(IsAutoSelected));
        OnPropertyChanged(nameof(SelectedModelName));
    }
}
