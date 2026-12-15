using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed class AgentAutoRouteSettingsViewModelTests
{
    private static readonly AiProviderProfileDescriptor OpenRouter = Provider(
        "openrouter",
        "OpenRouter",
        AiProviderKind.OpenRouter,
        new AiProviderModelDescriptor("small", "Small"),
        new AiProviderModelDescriptor(
            "large",
            "Large",
            [AgentReasoningEffort.Automatic, AgentReasoningEffort.High]));

    private static readonly AiProviderProfileDescriptor OpenAi = Provider(
        "openai",
        "OpenAI",
        AiProviderKind.OpenAi,
        new AiProviderModelDescriptor("gpt", "GPT"));

    private static readonly AgentAutoRoute Stored = new(
        new AgentModelSelection("openrouter", "typesafe/jev"),
        AgentDecisionProtocol.SystemOne,
        [
            new AgentRouteCandidate(
                new AgentModelSelection("openrouter", "small"),
                AgentReasoningEffort.Automatic,
                "Quick questions"),
            new AgentRouteCandidate(
                new AgentModelSelection("openrouter", "large"),
                AgentReasoningEffort.High,
                "Hard problems"),
        ]);

    [Fact]
    public void A_stored_route_fills_the_page_and_is_not_saved_again()
    {
        var store = new InMemoryAgentAutoRouteStore(Stored);
        using var settings = Create(store);

        Assert.True(settings.IsOn);
        Assert.Equal("OpenRouter", settings.DecisionProvider?.Name);
        Assert.Equal("typesafe/jev", settings.DecisionModelId);
        Assert.Equal(AgentDecisionProtocol.SystemOne, settings.SelectedProtocol.Value);
        Assert.Equal(
            "Small · OpenRouter|Large · OpenRouter",
            string.Join('|', settings.Candidates.Select(candidate => candidate.SelectedModel!.DisplayName)));
        Assert.Equal(AgentReasoningEffort.High, settings.Candidates[1].SelectedEffort.Value);
        Assert.False(settings.ShowsIncomplete);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void An_incomplete_page_saves_nothing_and_a_complete_one_saves_at_once()
    {
        var store = new InMemoryAgentAutoRouteStore();
        using var settings = Create(store);

        settings.IsOn = true;
        settings.DecisionProvider = settings.Providers.Single(provider => provider.Name == "OpenAI");
        settings.DecisionModelId = " gpt-6-luna ";
        settings.AddModel();
        settings.Candidates[0].UseFor = "Quick questions";
        settings.AddModel();

        Assert.Equal(AgentDecisionProtocol.OpenAiDecisions, settings.SelectedProtocol.Value);
        Assert.True(settings.ShowsIncomplete);
        Assert.Empty(store.Writes);

        settings.Candidates[1].UseFor = "Hard problems";

        var saved = Assert.Single(store.Writes);
        Assert.NotNull(saved);
        Assert.True(saved.IsEnabled);
        Assert.Equal(new AgentModelSelection("openai", "gpt-6-luna"), saved.DecisionModel);
        Assert.Equal(
            "openrouter/small|openrouter/large",
            string.Join('|', saved.Candidates.Select(candidate =>
                $"{candidate.Model.Provider}/{candidate.Model.Model}")));
        Assert.False(settings.ShowsIncomplete);
    }

    [Fact]
    public void Switching_Auto_off_keeps_what_was_set_up()
    {
        var store = new InMemoryAgentAutoRouteStore(Stored);
        using var settings = Create(store);

        settings.IsOn = false;

        Assert.Equal(Stored with { IsEnabled = false }, Assert.Single(store.Writes));
        Assert.Equal(2, settings.Candidates.Count);

        settings.IsOn = true;

        Assert.Equal(Stored, store.Route);
    }

    [Fact]
    public void Switching_Auto_off_takes_effect_even_when_the_page_is_incomplete()
    {
        var store = new InMemoryAgentAutoRouteStore(Stored);
        using var settings = Create(store);

        settings.Candidates[0].UseFor = string.Empty;
        Assert.True(settings.ShowsIncomplete);
        Assert.Empty(store.Writes);

        settings.IsOn = false;

        Assert.Equal(Stored with { IsEnabled = false }, store.Route);
    }

    [Fact]
    public void A_model_whose_provider_stopped_listing_it_stays_on_the_page()
    {
        var store = new InMemoryAgentAutoRouteStore(Stored);
        using var settings = Create(store);

        settings.RefreshProviders([OpenAi]);

        Assert.Equal(
            "small · openrouter|large · openrouter",
            string.Join('|', settings.Candidates.Select(candidate => candidate.SelectedModel!.DisplayName)));
        Assert.Null(settings.DecisionProvider);
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void A_failed_save_is_reported_and_tried_again_on_the_next_edit()
    {
        var store = new InMemoryAgentAutoRouteStore(Stored) { FailWrites = true };
        var errors = new List<string>();
        using var settings = new AgentAutoRouteSettingsViewModel(
            store,
            [OpenRouter, OpenAi],
            ImmediateDispatcher.Instance,
            errors.Add,
            () => errors.Clear());

        settings.Candidates[0].UseFor = "Small talk";
        Assert.Single(errors);

        store.FailWrites = false;
        settings.Candidates[0].UseFor = "Small edits";

        Assert.Empty(errors);
        Assert.Equal("Small edits", store.Route!.Candidates[0].UseFor);
    }

    private static AgentAutoRouteSettingsViewModel Create(InMemoryAgentAutoRouteStore store) => new(
        store,
        [OpenRouter, OpenAi],
        ImmediateDispatcher.Instance,
        _ => { },
        () => { });

    private static AiProviderProfileDescriptor Provider(
        string id,
        string name,
        AiProviderKind kind,
        params AiProviderModelDescriptor[] models) => new(
            new AiProviderProfileId(id),
            name,
            kind,
            new Uri("https://provider.example.test/v1/"),
            models[0].Id,
            Order: 0,
            IsEnabled: true,
            RequiresCredential: true,
            Models: models);

    private sealed class ImmediateDispatcher : IUiThreadDispatcher
    {
        public static ImmediateDispatcher Instance { get; } = new();

        public Task InvokeAsync(Action action, CancellationToken cancellationToken)
        {
            action();
            return Task.CompletedTask;
        }
    }
}
