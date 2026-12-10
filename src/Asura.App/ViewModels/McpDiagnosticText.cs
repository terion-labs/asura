using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// What an MCP server's last diagnostic means, in the reader's words.
///
/// The Settings row showed the host's own sentence after a session ID
/// ("Live session 0123abcd · MCP initialization and bounded tool discovery
/// succeeded."). The host's stable code is the contract, so the row maps it
/// to a curated sentence with a next step where there is one, and the
/// session ID stays out of the row.
/// </summary>
internal static class McpDiagnosticText
{
    /// <summary>The sentence for a diagnostic's latest event.</summary>
    public static string Describe(McpServerDiagnosticSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var latest = summary.Events[^1];
        if (string.Equals(latest.StableCode, "mcp_healthy", StringComparison.Ordinal))
        {
            return summary.SessionKind == McpServerSessionKind.Test
                ? AgentText.McpConnectedLoadedTools
                : AgentText.McpRunningForAgentRun;
        }

        if (string.Equals(latest.StableCode, "mcp_stopped", StringComparison.Ordinal))
        {
            return latest.ObservedStderrBytes == 0
                ? AgentText.McpServerStopped
                : AgentText.McpServerStoppedWithErrors;
        }

        // A degraded session failed one call and kept running; say both.
        return latest.State == McpServerLifecycleState.Degraded
            ? (ForCode(latest.StableCode) ?? AgentText.McpToolCallFailed) + " " + AgentText.McpServerStillRunning
            : ForCode(latest.StableCode) ?? ForState(latest.State);
    }

    /// <summary>
    /// The sentence for a failed test's code, or the fallback when the code
    /// has no sentence of its own.
    /// </summary>
    public static string DescribeTestFailure(string stableCode) =>
        ForCode(stableCode) ?? AgentText.McpTestUnfinished;

    private static string? ForCode(string stableCode) => stableCode switch
    {
        "mcp_testing" => AgentText.McpTestingConnection,
        "mcp_starting" => AgentText.McpStartingForAgentRun,
        "mcp_cleanup_uncertain" =>
            AgentText.McpCleanupUncertain,
        "mcp_server_launch_failed" =>
            AgentText.McpLaunchFailed,
        "mcp_launch_path_invalid" =>
            AgentText.McpLaunchPathInvalid,
        "mcp_server_exited" or "mcp_server_closed" => AgentText.McpServerExited,
        "mcp_transport_closed" or "mcp_transport_failed" =>
            AgentText.McpTransportClosed,
        "mcp_transport_unsupported" => AgentText.McpTransportUnsupported,
        "mcp_protocol_unsupported" =>
            AgentText.McpProtocolUnsupported,
        "mcp_tools_unsupported" => AgentText.McpToolsUnsupported,
        "mcp_message_too_large" => AgentText.McpMessageTooLarge,
        "mcp_message_invalid" or "mcp_result_invalid" =>
            AgentText.McpMessageInvalid,
        "mcp_remote_error" or "mcp_tool_error" => AgentText.McpRemoteError,
        "mcp_arguments_invalid" => AgentText.McpArgumentsInvalid,
        "mcp_limit_exceeded" => AgentText.McpLimitExceeded,
        "mcp_tool_outcome_unknown" =>
            AgentText.McpToolOutcomeUnknown,
        "mcp_tool_not_listed" or "mcp_tool_catalog_changed" or "mcp_enabled_tool_missing" =>
            AgentText.McpToolsChanged,
        "mcp_tool_capacity_exceeded" or "mcp_schema_capacity_exceeded" =>
            AgentText.McpToolCapacityExceeded,
        "mcp_secret_unavailable" => AgentText.McpSecretUnavailable,
        "mcp_secret_invalid" => AgentText.McpSecretInvalid,
        "mcp_secret_limit_exceeded" => AgentText.McpSecretLimitExceeded,
        "mcp_workspace_route_unavailable" =>
            AgentText.McpWorkspaceRouteUnavailable,
        "workspace_network_kill_switch_blocked" =>
            AgentText.McpNetworkKillSwitch,
        "mcp_discovery_failed" => AgentText.McpDiscoveryFailed,
        "mcp_test_timed_out" => AgentText.McpTestTimedOut,
        "mcp_cancelled" => AgentText.McpRequestCanceled,
        "mcp_test_cancelled" => AgentText.McpTestCanceled,
        "mcp_profile_revision_mismatch" =>
            AgentText.McpProfileRevisionMismatch,
        "mcp_profile_not_found" => AgentText.McpProfileNotFound,
        "mcp_profile_untrusted" => AgentText.McpTrustBeforeTesting,
        _ => null,
    };

    private static string ForState(McpServerLifecycleState state) => state switch
    {
        McpServerLifecycleState.Testing => AgentText.McpTestingConnection,
        McpServerLifecycleState.Starting => AgentText.McpStartingServer,
        McpServerLifecycleState.Healthy => AgentText.McpConnectedLoadedTools,
        McpServerLifecycleState.Degraded => AgentText.McpDegraded,
        McpServerLifecycleState.Failed => AgentText.McpServerFailed,
        McpServerLifecycleState.CleanupUncertain =>
            AgentText.McpCleanupUncertain,
        McpServerLifecycleState.Stopped => AgentText.McpServerStopped,
        McpServerLifecycleState.Untrusted => AgentText.McpTrustBeforeUsing,
        McpServerLifecycleState.Disabled => AgentText.McpServerDisabled,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
