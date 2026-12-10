using System.Net.Sockets;
using Asura.Core.Vocabulary;
using Renci.SshNet;
using SshNet.Agent;

namespace Asura.Files;

internal sealed class SystemSshAgentIdentitySource : ISshAgentIdentitySource
{
    public async ValueTask<IPrivateKeySource[]> ReadAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var agent = new SshAgent();
            return [.. (await agent
                    .RequestIdentitiesAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Cast<IPrivateKeySource>()];
        }
        catch (Exception exception) when (exception is
            SshAgentException or IOException or SocketException or InvalidOperationException)
        {
            throw new RemoteFileSessionException(
                RemoteFileSessionErrorCode.AuthenticationFailed,
                FilesText.SshAgentUnavailable,
                innerException: exception);
        }
    }
}
