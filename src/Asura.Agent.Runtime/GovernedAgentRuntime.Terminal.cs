using System.Collections.Immutable;
using Asura.Agent;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime;

public sealed partial class GovernedAgentRuntime
{
    private ValueTask<AgentToolResult> ExecuteTerminalProposalAsync(
        AgentToolExecutionRequest request,
        AgentPanelToolContext panelContext,
        CancellationToken cancellationToken) =>
        ExecuteTerminalProposalAttemptAsync(request, panelContext, cancellationToken, attempt: 0);

    private async ValueTask<AgentToolResult> ExecuteTerminalProposalAttemptAsync(
        AgentToolExecutionRequest request,
        AgentPanelToolContext panelContext,
        CancellationToken cancellationToken,
        int attempt)
    {
        var proposal = request.Proposal;
        var descriptor = request.Descriptor;
        var context = panelContext.Context;
        var resizeAttachments = panelContext.ResizeAttachments;
        var resizeEligiblePanelIds =
            panelContext.ResizeEligiblePanelIds;
        var exactTarget = context.Target
            is AgentTarget.Panel or AgentTarget.ConnectionSession
            && context.Panels.Count == 1;
        var parsed = exactTarget
            ? TerminalAgentToolParser.Parse(
                proposal,
                context.Panels[0],
                resizeEligiblePanelIds)
            : TerminalAgentToolParser.Parse(
                proposal,
                context.Panels,
                resizeEligiblePanelIds);
        if (parsed is TerminalAgentIntentResult.Rejected rejected)
        {
            return CreateRejectedResult(proposal, rejected.StableCode);
        }

        var selected = (TerminalAgentIntentResult.Parsed)parsed;
        var panel = context.Panels.SingleOrDefault(
            candidate => candidate.PanelId == selected.PanelId);
        var delivery = _cliDelivery;
        if (panel?.SessionId is not { } sessionId || (delivery is not null && delivery.Session != sessionId))
        {
            return CreateRejectedResult(proposal, "target_changed");
        }

        var intent = selected.Intent;
        UpdateTargetPresentation(
            context,
            resizeEligiblePanelIds,
            panelContext.BrowserEligiblePanelIds,
            panelContext.FileMetadata);

        AgentTerminalAction action;
        try
        {
            var now = _timeProvider.GetUtcNow();
            var proposalLifetime = intent is TerminalAgentIntent.WaitForDelay
                or TerminalAgentIntent.WaitForText
                or TerminalAgentIntent.WaitForChange
                or TerminalAgentIntent.WaitForStable
                or TerminalAgentIntent.WaitForPromptReady
                or TerminalAgentIntent.WaitForCommandFinished
                    ? descriptor.MaximumExecutionLifetime
                        + TimeSpan.FromMinutes(5)
                    : ActionLifetime;
            var envelope = new AgentActionEnvelope(
                AgentActionId.New(),
                GetRequiredSession().RunId,
                GetOrCreateAgent(),
                GetPolicyGeneration(),
                now,
                now + proposalLifetime);
            action = _composer.Prepare(
                envelope,
                context,
                CreateRequest(
                    intent,
                    sessionId,
                    resizeAttachments.GetValueOrDefault(panel.PanelId)));
        }
        catch (AgentTerminalInputRejectedException exception)
        {
            return CreateFailedResult(
                proposal,
                "terminal_input_contains_credentials",
                TerminalAgentToolResultJson.InputRejected(panel.PanelId, exception.Message));
        }
        catch (Exception exception)
            when (exception is ArgumentException or InvalidOperationException)
        {
            return CreateRejectedResult(
                proposal,
                "tool_request_rejected",
                panel.PanelId);
        }

        var authorization = await RequestActionAuthorizationAsync(action.Proposal, cancellationToken)
            .ConfigureAwait(false);
        if (authorization is AgentAuthorizationResult.ApprovalRequired required)
        {
            authorization = await AwaitApprovalAsync(
                    required.Approval,
                    YieldsTerminalInput(intent),
                    cancellationToken)
                .ConfigureAwait(false);
            descriptor = required.Approval.Tool;
        }

        if (authorization is AgentAuthorizationResult.Denied denied)
        {
            return CreateRejectedResult(
                proposal,
                StableCode(denied.Error.Code),
                panel.PanelId);
        }

        if (authorization is not AgentAuthorizationResult.Authorized authorizedResult)
        {
            return CreateRejectedResult(
                proposal,
                "approval_still_required",
                panel.PanelId);
        }

        var authorized = authorizedResult.Authorization;
        var actionCancellation = BeginToolActivity(
            descriptor,
            action.Proposal.Presentation,
            cancellationToken,
            selected.PanelId);
        HostResult<AgentTerminalActionResult> hostResult;
        try
        {
            try
            {
                delivery?.OnDispatch();
                actionCancellation.Token.ThrowIfCancellationRequested();
                hostResult = await _agentTerminalHost.RunAgentTerminalActionAsync(
                        authorized.Id,
                        action,
                        actionCancellation.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
                when (actionCancellation.Token.IsCancellationRequested)
            {
                hostResult = HostResult<AgentTerminalActionResult>.Fail(
                    new HostError(
                        HostErrorCode.Cancelled,
                        "caller_cancelled",
                        "The terminal action was canceled."),
                    context.Revision);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _ = exception;
                return CreateRejectedResult(
                    proposal,
                    "terminal_host_failed",
                    panel.PanelId);
            }
        }
        finally
        {
            await EndToolActivityAsync(actionCancellation).ConfigureAwait(false);
        }

        hostResult = NormalizeRequestedActionCancellation(
            hostResult,
            actionCancellation.CancellationRequested
                && !cancellationToken.IsCancellationRequested);
        // An observation has not executed when consumption rejects its stale
        // context. Reinspect and obtain a new permit; never reuse the rejected
        // permit, replay input, or transfer a one-action human approval.
        if (attempt < 2
            && descriptor.Capability == AgentCapability.TerminalRead
            && authorized.Source is AgentAuthorizationSource.AutoPolicy or AgentAuthorizationSource.YoloPolicy
            && hostResult is HostResult<AgentTerminalActionResult>.Failure
            {
                Error.StableCode: "terminal_authorization_stale",
            })
        {
            var refreshed = await InspectRunTargetContextAsync(
                context.Target, action.Proposal.Actor, cancellationToken).ConfigureAwait(false);
            var refreshedPanel = refreshed?.Panels.SingleOrDefault(candidate => candidate.PanelId == panel.PanelId);
            if (refreshed is not null && MatchesPinnedScope(refreshed)
                && refreshedPanel is not null
                && refreshedPanel.SessionId == sessionId
                && refreshedPanel.WindowId == panel.WindowId
                && refreshedPanel.WorkspaceId == panel.WorkspaceId
                && refreshedPanel.TabId == panel.TabId
                && refreshedPanel.ConnectionId == panel.ConnectionId
                && string.Equals(refreshedPanel.ConnectionBoundary, panel.ConnectionBoundary, StringComparison.Ordinal)
                && string.Equals(refreshedPanel.KubernetesBindingFingerprint, panel.KubernetesBindingFingerprint, StringComparison.Ordinal))
            {
                return await ExecuteTerminalProposalAttemptAsync(
                    request with { Context = refreshed },
                    panelContext with { Context = refreshed },
                    cancellationToken, attempt + 1).ConfigureAwait(false);
            }
        }
        if (hostResult is HostResult<AgentTerminalActionResult>.Success)
        {
            await RefreshTargetPresentationBestEffortAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return hostResult switch
        {
            HostResult<AgentTerminalActionResult>.Success success =>
                CreateSucceededResult(
                    proposal,
                    success.Value,
                    panel.PanelId),
            HostResult<AgentTerminalActionResult>.Failure failure =>
                CreateFailedResult(
                    proposal,
                    StableCode(failure.Error.StableCode, "terminal_action_failed"),
                    TerminalAgentToolResultJson.Failure(
                        failure.Error,
                        panel.PanelId)),
            _ => CreateRejectedResult(
                proposal,
                "terminal_action_failed",
                panel.PanelId),
        };
    }

    private sealed class TerminalToolContribution(
        GovernedAgentRuntime runtime) : IAgentToolContribution
    {
        public ImmutableArray<AgentToolDefinition> BuildTools(
            AgentToolBuildContext context) =>
            context.Context.Target is AgentTarget.Workspace
                ? TerminalAgentToolSet.ForWorkspace()
                : context.HasExactTarget
                && context.Context.Panels.Count == 1
                    ? TerminalAgentToolSet.For(
                        context.Context.Panels[0],
                        context.ResizeEligiblePanelIds)
                    : TerminalAgentToolSet.For(
                        context.Context.Panels,
                        context.ResizeEligiblePanelIds);

        public ResolvedAgentToolContribution? Resolve(string toolName) =>
            TerminalAgentToolSet.IsToolName(toolName)
                ? new ResolvedAgentToolContribution(
                    toolName,
                    ExecuteAsync)
                : null;

        private ValueTask<AgentToolResult> ExecuteAsync(
            AgentToolExecutionRequest request,
            CancellationToken cancellationToken) =>
            runtime.ExecutePanelToolContributionAsync(
                request,
                runtime.ExecuteTerminalProposalAsync,
                cancellationToken);
    }
}
