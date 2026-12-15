using System.Collections.Immutable;
using Asura.Agent;
using Asura.Agent.Runtime;

namespace Asura.Agent.Runtime.Tests;

internal static class ProviderRequestTools
{
    /// <summary>
    /// The internal tools the run advertised in this request. A provider is
    /// sent their compact spelling; which tools a scope offers, and each one's
    /// exact schema, are asserted against the internal manifest behind it.
    /// </summary>
    public static ImmutableArray<AgentToolDefinition> InternalTools(
        this AgentProviderRequest request) =>
        ProviderToolManifest.InternalToolsBehind(request.Tools);
}
