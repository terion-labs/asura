using Asura.Application;

namespace Asura.App.ViewModels;

/// <summary>Supplies ephemeral, per-PTY routing information for local terminals.</summary>
public interface ICliAgentChannel
{
    IReadOnlyDictionary<string, string> Register(
        Func<string[], CancellationToken, Task<CliResponse>> handle,
        CancellationToken lifetime);
}
