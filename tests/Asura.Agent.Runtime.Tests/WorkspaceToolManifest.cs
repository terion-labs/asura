using System.Collections.Immutable;
using Asura.Agent;
using Asura.Agent.Runtime;
using Asura.Application;
using Asura.Core;

namespace Asura.Agent.Runtime.Tests;

/// <summary>
/// The internal tools a workspace-scoped run advertises when no panel is open
/// yet: every panel family at once, which is the largest manifest a
/// conversation starts with.
/// </summary>
internal static class WorkspaceToolManifest
{
    public static ImmutableArray<AgentToolDefinition> InternalTools()
    {
        var context = Context();
        var tools = ImmutableArray.CreateBuilder<AgentToolDefinition>();
        tools.Add(AgentAskUserIntrinsic.Definition);
        tools.Add(AgentReportProgressIntrinsic.Definition);
        tools.AddRange(WorkspaceGraphAgentToolSet.ForWorkspace());
        tools.AddRange(WorkspaceLayoutAgentToolSet.For(
            context,
            Enum.GetValues<PanelKind>().ToHashSet()));
        tools.AddRange(PanelAgentToolSet.ForWorkspace());
        tools.AddRange(TerminalAgentToolSet.ForWorkspace());
        tools.AddRange(BrowserAgentToolSet.ForWorkspace());
        tools.AddRange(WebAgentToolSet.Tools);
        tools.AddRange(ProcessAgentToolSet.ForWorkspace());
        tools.AddRange(StatisticsAgentToolSet.ForWorkspace());
        tools.AddRange(DatabaseAgentToolSet.ForWorkspace());
        tools.AddRange(DockerAgentToolSet.ForWorkspace(context.Panels));
        tools.AddRange(KubernetesAgentToolSet.ForWorkspace(context.Panels));
        tools.AddRange(GitAgentToolSet.ForWorkspace(context.Panels));
        tools.AddRange(FileAgentToolSet.ForWorkspace(
            context.Panels,
            new Dictionary<PanelInstanceId, FileSessionMetadata>()));
        tools.AddRange(DesktopAgentToolSet.Tools);
        tools.Add(AgentSequenceIntrinsic.Build(tools.ToImmutable()));
        return tools.ToImmutable();
    }

    public static int Characters(AgentToolDefinition tool) =>
        tool.ProviderName.Length
        + tool.Description.Length
        + tool.InputSchema.GetRawText().Length;

    private static AgentContextSnapshot Context()
    {
        var window = new WindowInstanceId("manifest-window");
        var workspace = new WorkspaceInstanceId("manifest-workspace");
        var tab = new TabInstanceId("manifest-tab");
        var panel = new PanelInstanceId("manifest-panel");
        var graph = new WorkspaceGraphSnapshot(
            window,
            new WorkspaceInstance(
                workspace,
                "Workspace",
                [new TabInstance(
                    tab,
                    "Tab",
                    [new PanelInstance(panel, PanelKind.Statistics, "Panel")],
                    panel)],
                tab),
            revision: 3,
            lastSequence: 4);
        return new AgentContextSnapshot(
            new AgentTarget.Workspace(window, workspace),
            [AgentContextPanel.ForGraphPanel(graph, tab, panel, null)],
            DateTimeOffset.UnixEpoch);
    }
}
