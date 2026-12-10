using System.Security.Cryptography;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Infrastructure;

public sealed class ProxyNetworkConnectionProvider : INetworkConnectionProvider
{
    private readonly IWorkspaceTcpConnector _connector;
    private readonly ISocksReachabilityProbe _reachabilityProbe;
    private readonly ISecretVault _secretVault;

    public ProxyNetworkConnectionProvider(
        ISecretVault secretVault,
        IWorkspaceIsolationProvider? isolationProvider = null)
        : this(
            secretVault,
            new WorkspaceTcpConnector(isolationProvider),
            new SocksReachabilityProbe())
    {
    }

    internal ProxyNetworkConnectionProvider(
        ISecretVault secretVault,
        IWorkspaceTcpConnector connector,
        ISocksReachabilityProbe reachabilityProbe)
    {
        _secretVault = secretVault ?? throw new ArgumentNullException(nameof(secretVault));
        _connector = connector ?? throw new ArgumentNullException(nameof(connector));
        _reachabilityProbe = reachabilityProbe
            ?? throw new ArgumentNullException(nameof(reachabilityProbe));
    }

    public NetworkConnectionKind Kind => NetworkConnectionKind.Proxy;

    public async ValueTask<NetworkConnectionResult<INetworkConnectionSession>> ConnectAsync(
        NetworkConnectionStartRequest request,
        IProgress<NetworkConnectionProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Connection.Configuration is not NetworkConnectionConfiguration.Proxy proxy)
        {
            return Fail(
                NetworkConnectionErrorCode.InvalidConfiguration,
                "proxy_configuration_invalid",
                ConnectionsText.NetworkProxyConfigurationInvalid,
                retryable: false);
        }

        if (request.Placement is WorkspaceNetworkPlacement.IsolatedPlacement)
        {
            return Fail(
                NetworkConnectionErrorCode.RouteUnavailable,
                "proxy_isolated_routing_unavailable",
                ConnectionsText.NetworkProxyIsolatedUnavailable,
                retryable: false);
        }

        progress?.Report(new NetworkConnectionProgress(ConnectionsText.NetworkProxyPreparingProgress));
        var password = await ResolvePasswordAsync(
                request.Connection.Id,
                proxy.PasswordSecret,
                request.TransientPassword,
                cancellationToken)
            .ConfigureAwait(false);
        if (password is NetworkConnectionResult<byte[]>.Failure secretFailure)
        {
            return NetworkConnectionResult<INetworkConnectionSession>.Fail(secretFailure.Error);
        }

        byte[]? passwordBytes = ((NetworkConnectionResult<byte[]>.Success)password).Value;
        ProxySocksAdapter? adapter = null;
        try
        {
            try
            {
                adapter = new ProxySocksAdapter(
                    _connector,
                    request.Placement,
                    proxy,
                    passwordBytes.Length == 0 ? null : passwordBytes);
                passwordBytes = null;
            }
            catch (Exception exception) when (exception is
                IOException or System.Net.Sockets.SocketException)
            {
                return Fail(
                    NetworkConnectionErrorCode.ConnectionFailed,
                    "proxy_adapter_start_failed",
                    ConnectionsText.NetworkProxyAdapterStartFailed,
                    retryable: true);
            }

            progress?.Report(new NetworkConnectionProgress(
                ConnectionsText.NetworkProxyVerifyingProgress));
            SocksReachabilityResult reachability;
            try
            {
                reachability = await _reachabilityProbe.ProbeAsync(
                        adapter.LocalPort,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Fail(
                    NetworkConnectionErrorCode.Cancelled,
                    "proxy_route_probe_cancelled",
                    ConnectionsText.NetworkProxyTestCanceled,
                    retryable: false);
            }

            if (!reachability.IsReachable)
            {
                if (adapter.AuthenticationRejected)
                {
                    return Fail(NetworkConnectionErrorCode.AuthenticationRejected,
                        "proxy_authentication_rejected", ConnectionsText.NetworkProxyPasswordRejected, retryable: false);
                }

                return Fail(
                    NetworkConnectionErrorCode.ConnectionFailed,
                    "proxy_route_probe_failed",
                    DescribeProbeFailure(reachability.Failure),
                    retryable: true);
            }

            INetworkConnectionSession session = new ProxySession(
                request.Connection.Id,
                adapter);
            adapter = null;
            return NetworkConnectionResult<INetworkConnectionSession>.Succeed(session);
        }
        finally
        {
            if (adapter is not null)
            {
                await adapter.DisposeAsync().ConfigureAwait(false);
            }

            if (passwordBytes is not null)
            {
                CryptographicOperations.ZeroMemory(passwordBytes);
            }
        }
    }

    private static string DescribeProbeFailure(SocksReachabilityFailure failure) =>
        failure switch
        {
            SocksReachabilityFailure.ListenerUnavailable =>
                ConnectionsText.NetworkProxyProbeListenerUnavailable,
            SocksReachabilityFailure.SocksHandshakeRejected =>
                ConnectionsText.NetworkProxyProbeHandshakeRejected,
            SocksReachabilityFailure.DestinationRejected =>
                ConnectionsText.NetworkProxyProbeDestinationRejected,
            SocksReachabilityFailure.TlsRejected =>
                ConnectionsText.NetworkProxyProbeTlsRejected,
            SocksReachabilityFailure.InvalidHttpResponse =>
                ConnectionsText.NetworkProxyProbeInvalidResponse,
            SocksReachabilityFailure.TimedOut =>
                ConnectionsText.NetworkProxyProbeTimedOut,
            _ =>
                ConnectionsText.NetworkProxyProbeFailed,
        };

    private async ValueTask<NetworkConnectionResult<byte[]>> ResolvePasswordAsync(
        NetworkConnectionId connectionId,
        SecretRef? passwordReference,
        SecretMaterial? transientPassword,
        CancellationToken cancellationToken)
    {
        if (passwordReference is null)
        {
            if (transientPassword is null)
            {
                return NetworkConnectionResult<byte[]>.Succeed([]);
            }

            var transientBytes = GC.AllocateUninitializedArray<byte>(transientPassword.Length);
            transientPassword.CopyTo(transientBytes);
            return NetworkConnectionResult<byte[]>.Succeed(transientBytes);
        }

        SecretVaultResult<SecretMaterial> resolved;
        try
        {
            resolved = await _secretVault.ResolveAsync(
                    new ResolveSecretRequest(
                        passwordReference.Value,
                        new SecretScope(
                            SecretScopeKind.NetworkConnection,
                            connectionId.Value),
                        new SecretUsePurpose(
                            SecretUseKind.NetworkConnectionAuthentication,
                            connectionId.Value)),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Fail<byte[]>(
                NetworkConnectionErrorCode.Cancelled,
                "proxy_secret_cancelled",
                ConnectionsText.NetworkProxyCredentialCanceled,
                retryable: false);
        }

        if (resolved is SecretVaultResult<SecretMaterial>.Failure failure)
        {
            var authenticationRequired = failure.Error.Code is
                SecretVaultErrorCode.AuthenticationRequired or SecretVaultErrorCode.UserCancelled;
            return Fail<byte[]>(
                authenticationRequired
                    ? NetworkConnectionErrorCode.AuthenticationRequired
                    : NetworkConnectionErrorCode.InvalidConfiguration,
                "proxy_secret_unavailable",
                authenticationRequired
                    ? ConnectionsText.NetworkProxyCredentialAuthenticationRequired
                    : ConnectionsText.NetworkProxyCredentialUnavailable,
                failure.Error.Retryable || authenticationRequired);
        }

        using var material = ((SecretVaultResult<SecretMaterial>.Success)resolved).Value;
        var bytes = new byte[material.Length];
        material.CopyTo(bytes);
        return NetworkConnectionResult<byte[]>.Succeed(bytes);
    }

    private static NetworkConnectionResult<INetworkConnectionSession> Fail(
        NetworkConnectionErrorCode code,
        string stableCode,
        string message,
        bool retryable) =>
        Fail<INetworkConnectionSession>(code, stableCode, message, retryable);

    private static NetworkConnectionResult<T> Fail<T>(
        NetworkConnectionErrorCode code,
        string stableCode,
        string message,
        bool retryable) =>
        NetworkConnectionResult<T>.Fail(
            new NetworkConnectionError(code, stableCode, message, retryable));

    private sealed class ProxySession(
        NetworkConnectionId connectionId,
        ProxySocksAdapter adapter) : INetworkConnectionSession
    {
        public NetworkConnectionSnapshot Snapshot { get; } = new(
            connectionId,
            NetworkConnectionState.Connected,
            ConnectionsText.NetworkProxyEnabledStatus);

        public WorkspaceNetworkEgress Egress { get; } =
            WorkspaceNetworkEgress.ViaProxy(
                new Uri($"socks5://127.0.0.1:{adapter.LocalPort}", UriKind.Absolute));

        public event EventHandler<NetworkConnectionSnapshot>? Changed
        {
            add { }
            remove { }
        }

        public ValueTask DisposeAsync() => adapter.DisposeAsync();
    }
}
