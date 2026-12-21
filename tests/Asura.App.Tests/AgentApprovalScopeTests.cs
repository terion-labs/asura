using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed partial class AgentChatViewModelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Starting_over_does_not_request_the_previous_runs_full_access(bool delete)
    {
        var provider = Provider("provider", "Provider", order: 0);
        using var runtime = new StubGovernedRuntime
        {
            SnapshotOnSend = FullAccessSnapshot(provider.Id),
            SnapshotOnClear = Snapshot(),
        };
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);

        await chat.SelectFullAccessAsync(CancellationToken.None);
        chat.Prompt = "First";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.True(chat.HasYoloAuthority);
        Assert.True(chat.IsFullAccessSelected);

        chat.Prompt = "Follow up";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(AgentApprovalMode.FullAccess, runtime.LastRequest!.ApprovalMode);

        runtime.SnapshotOnSend = null;
        if (delete)
        {
            await chat.ClearAsync(CancellationToken.None);
        }
        else
        {
            await chat.StartNewConversationAsync(CancellationToken.None);
        }

        Assert.False(chat.HasYoloAuthority);
        Assert.True(chat.IsAskForApprovalSelected);
        chat.Prompt = "New topic";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(3, runtime.SendCount);
        Assert.Equal(AgentApprovalMode.Ask, runtime.LastRequest.ApprovalMode);
        Assert.Equal(0, runtime.EnableFullAccessCount);
    }

    [Fact]
    public async Task Starting_over_with_an_unsent_draft_only_drops_approval_mode_after_success()
    {
        var provider = Provider("provider", "Provider", order: 0);
        using var runtime = new StubGovernedRuntime { ClearResult = false };
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);

        await chat.SelectFullAccessAsync(CancellationToken.None);
        await chat.StartNewConversationAsync(CancellationToken.None);
        Assert.True(chat.IsFullAccessSelected);

        runtime.ClearResult = true;
        await chat.StartNewConversationAsync(CancellationToken.None);
        Assert.True(chat.IsAskForApprovalSelected);
        chat.Prompt = "New topic";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(AgentApprovalMode.Ask, runtime.LastRequest!.ApprovalMode);
    }

    [Fact]
    public async Task A_draft_choice_does_not_follow_a_restored_or_forked_conversation()
    {
        var provider = Provider("provider", "Provider", order: 0);
        using var runtime = new StubGovernedRuntime();
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);

        await chat.SelectFullAccessAsync(CancellationToken.None);
        runtime.Snapshot = Snapshot(
            providerId: provider.Id,
            selectedConversationRunId: new AgentRunId("restored"),
            messages: [new AgentChatMessage(AgentChatMessageRole.User, "History")]);
        runtime.RaiseChanged();
        Assert.True(chat.IsAskForApprovalSelected);

        await chat.SelectFullAccessAsync(CancellationToken.None);
        runtime.Snapshot = runtime.Snapshot with { SelectedConversationRunId = new AgentRunId("fork") };
        await chat.ForkConversationAsync(new AgentConversationForkPoint(1), CancellationToken.None);
        Assert.True(chat.IsAskForApprovalSelected);
        chat.Prompt = "New topic";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(AgentApprovalMode.Ask, runtime.LastRequest!.ApprovalMode);
    }

    [Fact]
    public async Task A_restore_waiting_for_ui_dispatch_cannot_inherit_a_drafts_full_access()
    {
        var provider = Provider("provider", "Provider", order: 0);
        using var runtime = new StubGovernedRuntime();
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
        await chat.SelectFullAccessAsync(CancellationToken.None);
        chat.Prompt = "Draft";
        runtime.Snapshot = Snapshot(
            providerId: provider.Id, selectedConversationRunId: new AgentRunId("restored"));

        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(0, runtime.SendCount);
        Assert.True(chat.IsAskForApprovalSelected);
        Assert.Equal("Draft", chat.Prompt);
    }

    [Fact]
    public async Task A_delayed_policy_failure_cannot_reapply_full_access_after_a_run_switch()
    {
        var provider = Provider("provider", "Provider", order: 0);
        var pending = new TaskCompletionSource<GovernedAgentPolicyResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var runtime = new StubGovernedRuntime
        {
            Snapshot = Snapshot(runId: new AgentRunId("before"), providerId: provider.Id),
            PendingFullAccess = pending,
        };
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);

        var enabling = chat.SelectFullAccessAsync(CancellationToken.None);
        runtime.Snapshot = Snapshot(runId: new AgentRunId("after"), providerId: provider.Id);
        runtime.RaiseChanged();
        pending.SetResult(new(false, "agent_busy", "Stale failure"));
        await enabling;
        Assert.NotEqual("Stale failure", chat.Status, StringComparer.Ordinal);
        runtime.RaiseChanged();
        Assert.Equal(1, runtime.EnableFullAccessCount);
        Assert.True(chat.IsAskForApprovalSelected);
    }

    [Fact]
    public async Task Stopping_a_run_revokes_the_selection_before_resuming()
    {
        var provider = Provider("provider", "Provider", order: 0);
        using var runtime = new StubGovernedRuntime { Snapshot = FullAccessSnapshot(provider.Id) };
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var chat = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);

        runtime.Snapshot = runtime.Snapshot with
        {
            State = GovernedAgentState.Cancelled,
            YoloAuthority = null,
            TerminalMutationPermission = AgentPermission.Ask,
        };
        runtime.RaiseChanged();
        Assert.True(chat.IsAskForApprovalSelected);
        chat.Prompt = "Continue";
        await chat.SendAsync(Target(), Policy(provider), CancellationToken.None);
        Assert.Equal(AgentApprovalMode.Ask, runtime.LastRequest!.ApprovalMode);
    }

    private static GovernedAgentSnapshot FullAccessSnapshot(AiProviderProfileId providerId)
    {
        var runId = new AgentRunId("with-access");
        return Snapshot(
            runId: runId,
            providerId: providerId,
            target: Target(),
            terminalMutationPermission: AgentPermission.Yolo,
            yoloAuthority: new GovernedAgentYoloAuthority(
                runId, Target(), DateTimeOffset.UnixEpoch, AgentYoloConfirmation.RunLifetimeExpiry));
    }
}
