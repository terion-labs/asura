using Asura.Core;

namespace Asura.Application;

/// <summary>A user-authored launcher. Arguments never come from a program's status reports.</summary>
public sealed record CliAgentProfile(
    Guid Id,
    ConnectionId Connection,
    string Name,
    string Executable,
    string Arguments,
    string Directory);

public interface ICliAgentProfileStore
{
    ValueTask<IReadOnlyList<CliAgentProfile>> LoadAsync(CancellationToken cancellationToken);
    ValueTask SaveAsync(CliAgentProfile profile, CancellationToken cancellationToken);
    ValueTask DeleteAsync(Guid id, CancellationToken cancellationToken);
}
