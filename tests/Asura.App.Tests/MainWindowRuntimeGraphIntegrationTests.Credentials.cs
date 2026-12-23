using System.Reflection;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Avalonia.Controls;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Browser_credential_request_binds_the_code_to_the_original_active_panel(bool switchAwayAndBack)
    {
        var reader = new PendingCodeReader();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), reader);
        var files = new EmptyFileClients();
        var (client, _) = CreateSessionClient();
        using var host = new MainWindowViewModel(
            client, CreateFixedCatalog(CreateCatalogSnapshot()), new SuccessfulConnectionRuntime(),
            new EmptySecretVault(), files, files,
            new TerminalStartupCommandDispatcher(new SuccessfulAuditStore(), TimeProvider.System),
            browserRendererViewFactory: new CredentialBrowserFactory(), workspaceCredentials: stores);

        Assert.True(await host.OpenLocalBrowserWorkspaceAsync());
        var panel = Assert.IsType<BrowserRuntimePanelViewModel>(host.ActivePanel);
        var renderer = Assert.IsAssignableFrom<CredentialRenderer>(panel.RendererView!.Renderer);
        panel.ApplyBrowserState(BrowserSessionState.Initial(new BrowserAddress(new Uri("https://example.test/login?fixture"))));
        Assert.True(host.IsWorkspaceCanvasVisible);
        Assert.True(host.HasDirectCredentialRoute);

        using var request = new CredentialPanelRequest(host);
        var site = new CredentialDestination("https://example.test");
        Assert.Equal(site, request.Destination);
        Assert.True(request.CanUse && request.IsCurrent);
        var registration = new CredentialRegistration("Test", site, CredentialFieldProvider.OnePassword, "account", "vault/item");
        Assert.True(await stores.AddAsync(request.Owner, global: true, registration, null, CancellationToken.None));
        var entry = Assert.Single((await stores.ListAsync(request.Owner, CancellationToken.None))!);

        var dispatch = request.DispatchAsync(entry, CredentialFieldKind.OneTimeCode, input: null);
        Assert.Equal(new Uri(site.Authority), renderer.PreparedSite);
        Assert.Equal(CredentialFieldKind.OneTimeCode, renderer.PreparedKind);
        Assert.Equal(CredentialFieldKind.OneTimeCode, reader.Request?.Field);
        if (switchAwayAndBack)
        {
            Assert.True(await host.AddBrowserPanelAsync());
            Assert.NotSame(panel, host.ActivePanel);
            Assert.True(host.RuntimeWorkspace!.ActiveTab!.ActivatePanel(panel.Id));
            Assert.Same(panel, host.ActivePanel);
            Assert.True(request.Token.IsCancellationRequested);
        }

        using var code = SecretMaterial.CopyFrom("012345"u8);
        reader.Result.SetResult(code);
        Assert.Equal(!switchAwayAndBack, await dispatch);
        Assert.Equal(!switchAwayAndBack, renderer.Filled);
        Assert.True(renderer.Released);
        Assert.True(code.IsDisposed);
    }

    private sealed class PendingCodeReader : ICredentialFieldReader
    {
        public TaskCompletionSource<SecretMaterial?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CredentialFieldRequest? Request { get; private set; }
        public bool CanRead(CredentialFieldRequest request) => true;
        public bool IsAvailable(CredentialFieldProvider provider) => true;

        public ValueTask<SecretMaterial?> ReadAsync(
            CredentialFieldRequest request, SecretMaterial? unlock, CancellationToken cancellationToken)
        {
            Request = request;
            return new(Result.Task);
        }
    }

    private sealed class CredentialBrowserFactory : IBrowserRendererViewFactory
    {
        public BrowserRendererView Create() =>
            new(new Border(), DispatchProxy.Create<IBrowserRenderer, CredentialRenderer>());

        public BrowserRendererView CreateIsolatedHtmlPreview() => throw new NotSupportedException();

        public ValueTask<BrowserRendererView> CreateAsync(ConnectionProfile connection, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Create());
    }

    public class CredentialRenderer : MainWindowTabReorderTests.EmptyDependency, IBrowserCredentialTarget, IBrowserCredentialField
    {
        public Uri? PreparedSite { get; private set; }
        public CredentialFieldKind? PreparedKind { get; private set; }
        public bool Filled { get; private set; }
        public bool Released { get; private set; }

        public Task<IBrowserCredentialField?> PrepareCredentialAsync(
            Uri storedUri, CredentialFieldKind kind, CancellationToken cancellationToken)
        {
            PreparedSite = storedUri;
            PreparedKind = kind;
            return Task.FromResult<IBrowserCredentialField?>(this);
        }

        public Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken)
        {
            Span<byte> bytes = stackalloc byte[6];
            secret.CopyTo(bytes);
            Assert.True(bytes.SequenceEqual("012345"u8));
            Filled = true;
            return Task.FromResult(true);
        }

        public ValueTask DisposeAsync()
        {
            Released = true;
            GC.SuppressFinalize(this);
            return ValueTask.CompletedTask;
        }
    }
}
