using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Edits the Auto route: the decision model and the models it chooses
/// between. Every complete edit is saved at once; an incomplete one stays a
/// draft on the page and what is stored keeps working.
/// </summary>
public sealed class AgentAutoRouteSettingsViewModel : ObservableObject, IDisposable
{
    private static readonly IReadOnlyList<ProtocolOption> AllProtocols =
    [
        new(AgentDecisionProtocol.SystemOne, SettingsText.AiAutoProtocolSystemOne),
        new(AgentDecisionProtocol.OpenAiDecisions, SettingsText.AiAutoProtocolOpenAiDecisions),
        new(AgentDecisionProtocol.ChatModel, SettingsText.AiAutoProtocolChatModel),
    ];

    private readonly IAgentAutoRouteStore? _store;
    private readonly IUiThreadDispatcher _dispatcher;
    private readonly Action<string> _setError;
    private readonly Action _clearError;
    private readonly CancellationTokenSource _lifetime = new();
    private IReadOnlyList<AiProviderProfileDescriptor> _providers = [];
    private IReadOnlyList<ModelOption> _modelOptions = [];
    private AiProviderProfileDescriptor? _decisionProvider;
    private string _decisionModelId = string.Empty;
    private ProtocolOption _selectedProtocol = AllProtocols[0];
    private AgentAutoRoute? _stored;
    private Draft? _unsaved;
    private bool _isOn;
    private bool _applying;
    private bool _saving;
    private bool _disposed;

    public AgentAutoRouteSettingsViewModel(
        IAgentAutoRouteStore? store,
        IReadOnlyList<AiProviderProfileDescriptor>? providers,
        IUiThreadDispatcher dispatcher,
        Action<string> setError,
        Action clearError)
    {
        _store = store;
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _setError = setError ?? throw new ArgumentNullException(nameof(setError));
        _clearError = clearError ?? throw new ArgumentNullException(nameof(clearError));
        AddModelCommand = new AsyncActionCommand(
            () =>
            {
                AddModel();
                return Task.CompletedTask;
            },
            () => CanAddModel);
        Apply(Draft.Empty, providers);
        if (_store is not null)
        {
            _store.Changed += OnStoreChanged;
            _ = LoadAsync(_store, _lifetime.Token);
        }
    }

    public bool IsAvailable => _store is not null;

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (SetProperty(ref _isOn, value))
            {
                OnEdited();
            }
        }
    }

    public IReadOnlyList<AiProviderProfileDescriptor> Providers => _providers;

    public AiProviderProfileDescriptor? DecisionProvider
    {
        get => _decisionProvider;
        set
        {
            if (value is null || !SetProperty(ref _decisionProvider, value))
            {
                return;
            }

            if (!_applying)
            {
                SelectedProtocol = AllProtocols.First(option =>
                    option.Value == UsualProtocol(value.ProviderKind));
            }

            OnEdited();
        }
    }

    public string DecisionModelId
    {
        get => _decisionModelId;
        set
        {
            if (SetProperty(ref _decisionModelId, value ?? string.Empty))
            {
                OnEdited();
            }
        }
    }

    public IReadOnlyList<ProtocolOption> Protocols => AllProtocols;

    public ProtocolOption SelectedProtocol
    {
        get => _selectedProtocol;
        set
        {
            if (value is not null && SetProperty(ref _selectedProtocol, value))
            {
                OnEdited();
            }
        }
    }

    public ObservableCollection<CandidateViewModel> Candidates { get; } = [];

    public AsyncActionCommand AddModelCommand { get; }

    public bool CanAddModel =>
        _modelOptions.Count > 0 && Candidates.Count < AgentAutoRoute.MaximumCandidates;

    /// <summary>True when Auto is on and what is on the page cannot be saved yet.</summary>
    public bool ShowsIncomplete => IsOn && Build() is null;

    public void AddModel()
    {
        if (!CanAddModel)
        {
            return;
        }

        var used = Candidates.Select(candidate => candidate.SelectedModel).ToHashSet();
        var model = _modelOptions.FirstOrDefault(option => !used.Contains(option))
            ?? _modelOptions[0];
        Candidates.Add(new CandidateViewModel(
            _modelOptions,
            model,
            AgentReasoningEffort.Automatic,
            string.Empty,
            OnEdited,
            RemoveModel));
        OnEdited();
    }

    public void RemoveModel(CandidateViewModel candidate)
    {
        if (Candidates.Remove(candidate))
        {
            OnEdited();
        }
    }

    public void RefreshProviders(IReadOnlyList<AiProviderProfileDescriptor>? providers)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Apply(Capture(), providers);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _store?.Changed -= OnStoreChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    /// <summary>The route on the page, or null while it is incomplete.</summary>
    internal AgentAutoRoute? Build()
    {
        if (_decisionProvider is null
            || string.IsNullOrWhiteSpace(_decisionModelId)
            || Candidates.Any(candidate => candidate.SelectedModel is null))
        {
            return null;
        }

        try
        {
            return new AgentAutoRoute(
                new AgentModelSelection(_decisionProvider.Id.Value, _decisionModelId.Trim()),
                _selectedProtocol.Value,
                [.. Candidates.Select(candidate => new AgentRouteCandidate(
                    candidate.SelectedModel!.Selection,
                    candidate.SelectedEffort.Value,
                    candidate.UseFor))])
            {
                IsEnabled = _isOn,
            };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static AgentDecisionProtocol UsualProtocol(AiProviderKind kind) => kind switch
    {
        AiProviderKind.OpenAi or AiProviderKind.GitHubCopilot =>
            AgentDecisionProtocol.OpenAiDecisions,
        AiProviderKind.OpenRouter or AiProviderKind.OpenAiCompatible =>
            AgentDecisionProtocol.SystemOne,
        _ => AgentDecisionProtocol.ChatModel,
    };

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        if (_store is not null && !_disposed)
        {
            _ = LoadAsync(_store, _lifetime.Token);
        }
    }

    private async Task LoadAsync(IAgentAutoRouteStore store, CancellationToken cancellationToken)
    {
        try
        {
            var result = await store.ReadAsync(cancellationToken);
            await _dispatcher.InvokeAsync(
                () =>
                {
                    if (_disposed)
                    {
                        return;
                    }

                    if (!result.IsSuccess)
                    {
                        _setError(SettingsText.AiAutoLoadFailed);
                        return;
                    }

                    // Our own save comes back through the store's event.
                    if (Equals(result.Value, _stored) && (_stored is not null || _saving))
                    {
                        return;
                    }

                    _stored = result.Value;
                    if (result.Value is { } route)
                    {
                        Apply(Draft.From(route), _providers);
                    }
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

    private void OnEdited()
    {
        if (_applying)
        {
            return;
        }

        OnPropertyChanged(nameof(CanAddModel));
        AddModelCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(ShowsIncomplete));
        if (_store is null)
        {
            return;
        }

        // An incomplete page saves nothing, except that switching Auto off
        // always takes effect on what is stored.
        var route = Build()
            ?? (!_isOn && _stored is { IsEnabled: true } stored
                ? stored with { IsEnabled = false }
                : null);
        if (route is null || Equals(route, _stored))
        {
            return;
        }

        _unsaved = new Draft(route);
        if (!_saving)
        {
            _ = SaveAsync(_store, _lifetime.Token);
        }
    }

    private async Task SaveAsync(IAgentAutoRouteStore store, CancellationToken cancellationToken)
    {
        _saving = true;
        try
        {
            while (_unsaved is { Route: { } route })
            {
                _unsaved = null;
                var previous = _stored;
                _stored = route;
                var result = await store.WriteAsync(route, cancellationToken);
                if (result.IsSuccess)
                {
                    _clearError();
                }
                else
                {
                    _stored = previous;
                    _setError(SettingsText.AiAutoSaveFailed);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            _saving = false;
        }
    }

    private Draft Capture() => new(
        Route: null,
        IsOn: _isOn,
        DecisionProvider: _decisionProvider?.Id.Value,
        DecisionModelId: _decisionModelId,
        Protocol: _selectedProtocol.Value,
        Candidates: [.. Candidates.Select(candidate => new DraftCandidate(
            candidate.SelectedModel?.Selection,
            candidate.SelectedEffort.Value,
            candidate.UseFor))]);

    private void Apply(Draft draft, IReadOnlyList<AiProviderProfileDescriptor>? providers)
    {
        _applying = true;
        try
        {
            _providers = [.. (providers ?? []).Where(profile => profile.IsEnabled)];
            var options = _providers
                .SelectMany(provider => provider.Models.Select(model => new ModelOption(
                    new AgentModelSelection(provider.Id.Value, model.Id),
                    model.DisplayName,
                    provider.Name,
                    model.SupportedReasoningEfforts)))
                .ToList();
            // A model the page already names stays selectable while its
            // provider has not listed it, or is switched off.
            foreach (var selection in draft.Candidates
                .Select(candidate => candidate.Model)
                .OfType<AgentModelSelection>()
                .Distinct()
                .Where(selection => options.All(option => option.Selection != selection)))
            {
                options.Add(new ModelOption(
                    selection,
                    selection.Model,
                    _providers.FirstOrDefault(provider => string.Equals(
                        provider.Id.Value,
                        selection.Provider,
                        StringComparison.Ordinal))?.Name ?? selection.Provider,
                    [AgentReasoningEffort.Automatic]));
            }

            _modelOptions = options;
            _decisionProvider = _providers.FirstOrDefault(provider => string.Equals(
                provider.Id.Value,
                draft.DecisionProvider,
                StringComparison.Ordinal));
            _decisionModelId = draft.DecisionModelId;
            _selectedProtocol = AllProtocols.First(option => option.Value == draft.Protocol);
            _isOn = draft.IsOn;
            Candidates.Clear();
            foreach (var candidate in draft.Candidates)
            {
                Candidates.Add(new CandidateViewModel(
                    _modelOptions,
                    _modelOptions.FirstOrDefault(option => option.Selection == candidate.Model),
                    candidate.Effort,
                    candidate.UseFor,
                    OnEdited,
                    RemoveModel));
            }
        }
        finally
        {
            _applying = false;
        }

        OnPropertyChanged(nameof(Providers));
        OnPropertyChanged(nameof(DecisionProvider));
        OnPropertyChanged(nameof(DecisionModelId));
        OnPropertyChanged(nameof(SelectedProtocol));
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(CanAddModel));
        AddModelCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(ShowsIncomplete));
    }

    public sealed record ProtocolOption(AgentDecisionProtocol Value, string Label);

    public sealed record ModelOption(
        AgentModelSelection Selection,
        string ModelName,
        string ProviderName,
        IReadOnlyList<AgentReasoningEffort> Efforts)
    {
        public string DisplayName => $"{ModelName} · {ProviderName}";
    }

    /// <summary>One model Auto may choose, with the effort it runs at and what it is for.</summary>
    public sealed class CandidateViewModel : ObservableObject
    {
        private readonly Action _edited;
        private ModelOption? _selectedModel;
        private IReadOnlyList<AgentReasoningEffortOption> _efforts = [];
        private AgentReasoningEffortOption _selectedEffort;
        private string _useFor;

        internal CandidateViewModel(
            IReadOnlyList<ModelOption> models,
            ModelOption? selectedModel,
            AgentReasoningEffort effort,
            string useFor,
            Action edited,
            Action<CandidateViewModel> remove)
        {
            Models = models;
            RemoveCommand = new AsyncActionCommand(
                () =>
                {
                    remove(this);
                    return Task.CompletedTask;
                },
                () => true);
            _edited = edited;
            _selectedModel = selectedModel;
            _useFor = useFor;
            _selectedEffort = AgentChatViewModel.ReasoningEffortOption(effort);
            OfferEfforts(effort);
        }

        public IReadOnlyList<ModelOption> Models { get; }

        public AsyncActionCommand RemoveCommand { get; }

        public ModelOption? SelectedModel
        {
            get => _selectedModel;
            set
            {
                if (value is null || !SetProperty(ref _selectedModel, value))
                {
                    return;
                }

                OfferEfforts(_selectedEffort.Value);
                _edited();
            }
        }

        public IReadOnlyList<AgentReasoningEffortOption> Efforts => _efforts;

        public AgentReasoningEffortOption SelectedEffort
        {
            get => _selectedEffort;
            set
            {
                if (value is not null && SetProperty(ref _selectedEffort, value))
                {
                    _edited();
                }
            }
        }

        public string UseFor
        {
            get => _useFor;
            set
            {
                if (SetProperty(ref _useFor, value ?? string.Empty))
                {
                    _edited();
                }
            }
        }

        public int MaximumUseForLength => AgentRouteCandidate.MaximumUseForLength;

        private void OfferEfforts(AgentReasoningEffort wanted)
        {
            IReadOnlyList<AgentReasoningEffort> supported =
                _selectedModel?.Efforts ?? [AgentReasoningEffort.Automatic];
            _efforts = [.. supported.Select(AgentChatViewModel.ReasoningEffortOption)];
            _selectedEffort = _efforts.FirstOrDefault(option => option.Value == wanted)
                ?? _efforts[0];
            OnPropertyChanged(nameof(Efforts));
            OnPropertyChanged(nameof(SelectedEffort));
        }
    }

    private sealed record DraftCandidate(
        AgentModelSelection? Model,
        AgentReasoningEffort Effort,
        string UseFor);

    private sealed record Draft(
        AgentAutoRoute? Route,
        bool IsOn = false,
        string? DecisionProvider = null,
        string DecisionModelId = "",
        AgentDecisionProtocol Protocol = AgentDecisionProtocol.SystemOne,
        ImmutableArray<DraftCandidate> Candidates = default)
    {
        public static Draft Empty { get; } = new(Route: null, Candidates: []);

        public static Draft From(AgentAutoRoute route) => new(
            route,
            route.IsEnabled,
            route.DecisionModel.Provider,
            route.DecisionModel.Model,
            route.Protocol,
            [.. route.Candidates.Select(candidate => new DraftCandidate(
                candidate.Model,
                candidate.Effort,
                candidate.UseFor))]);
    }
}
