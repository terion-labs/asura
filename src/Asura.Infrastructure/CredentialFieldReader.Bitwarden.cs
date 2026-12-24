using Asura.Application;

namespace Asura.Infrastructure;

public sealed partial class CredentialFieldReader
{
    private readonly string? _dataDirectory;

    public CredentialFieldReader(string dataDirectory)
        : this()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        _dataDirectory = dataDirectory;
    }

    public async Task<bool> SignOutAsync(string source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return Bitwarden() is { } cli && await cli.SignOutAsync(source, token).ConfigureAwait(false);
        }
        catch (Exception error) when (IsToolFailure(error))
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    private Task<CredentialDiscovery> DiscoverBitwardenAsync(CredentialSearch search, SecretMaterial? unlock,
        SecretMaterial? code, SecretMaterial? session, CancellationToken token) =>
        Bitwarden()?.DiscoverAsync(search, unlock, code, session, token)
            ?? Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.MissingTool, []));

    private ValueTask<SecretMaterial?> ReadBitwardenAsync(CredentialFieldRequest request, SecretMaterial? session,
        CancellationToken cancellationToken) =>
        session is not null && Bitwarden() is { } cli
            ? cli.ReadAsync(request, session, cancellationToken)
            : ValueTask.FromResult<SecretMaterial?>(null);

    private BitwardenCli? Bitwarden() =>
        _findExecutable(CredentialFieldProvider.Bitwarden) is { } executable
            ? new(executable, _dataDirectory ?? AsuraDataPaths.CreateDefault().DataDirectory, _timeout)
            : null;
}
