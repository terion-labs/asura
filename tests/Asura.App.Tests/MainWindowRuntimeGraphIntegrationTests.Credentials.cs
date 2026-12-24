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
        using var host = CreateCredentialBrowserHost(stores);
        var (panel, renderer) = await OpenCredentialBrowserAsync(host);
        using var request = new CredentialPanelRequest(host);
        var site = new CredentialDestination("https://example.test");
        Assert.Equal(site, request.Destination);
        Assert.True(request.CanUse && request.IsCurrent);
        var registration = new CredentialRegistration("Test", site, CredentialFieldProvider.OnePassword, "account", "vault/item");
        Assert.True(await stores.AddAsync(request.Owner, global: true, registration, null, CancellationToken.None));
        var entry = Assert.Single((await stores.ListAsync(request.Owner, CancellationToken.None))!);

        Assert.Equal(new BrowserCredentialActions(false, false, true), await request.InspectAsync());
        Assert.Null(reader.Request);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Browser_login_pairs_the_password_with_the_selected_or_manual_username(bool manual)
    {
        var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new PendingCodeReader(),
            passwords: passwords);
        using var host = CreateCredentialBrowserHost(stores);
        var (_, renderer) = await OpenCredentialBrowserAsync(host);
        renderer.Actions = new(Password: true, Username: true, OneTimeCode: false);
        using var request = new CredentialPanelRequest(host);
        var site = new CredentialDestination("https://example.test");
        var selected = manual ? null : await SaveBrowserLoginAsync(stores, request.Owner, site);
        using var input = manual ? SecretMaterial.CopyFrom("manual-password"u8) : null;

        Assert.Equal(renderer.Actions, await request.InspectAsync());
        Assert.Equal(new Uri(site.Authority), renderer.InspectedSite);
        Assert.Null(renderer.PreparedSite);
        Assert.Equal(0, passwords.ResolveCount);

        Assert.True(await request.DispatchAsync(selected, CredentialFieldKind.Password, input,
            manualUsername: "manual@example.test"));
        Assert.Equal(renderer.InspectedSite, renderer.PreparedSite);
        Assert.Equal(CredentialFieldKind.Password, renderer.PreparedKind);
        Assert.Equal(manual ? "manual@example.test" : "saved@example.test", renderer.PairedUsername);
        Assert.True(renderer.Filled && renderer.Released);
        Assert.False(request.FormUnavailable);
        Assert.Equal(manual ? 0 : 1, passwords.ResolveCount);
        Assert.Equal(manual ? 0 : 1, passwords.Creates);
        if (manual)
        {
            Assert.NotNull(input);
            Assert.False(input.IsDisposed);
            Assert.Empty((await stores.ListAsync(request.Owner, CancellationToken.None))!);
        }
    }

    [Fact]
    public async Task Browser_username_step_uses_the_registration_without_reading_a_password()
    {
        var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new PendingCodeReader(),
            passwords: passwords);
        using var host = CreateCredentialBrowserHost(stores);
        var (_, renderer) = await OpenCredentialBrowserAsync(host);
        renderer.Actions = new(Password: false, Username: true, OneTimeCode: false);
        using var request = new CredentialPanelRequest(host);
        var selected = await SaveBrowserLoginAsync(stores, request.Owner, new CredentialDestination("https://example.test"));

        Assert.Equal(renderer.Actions, await request.InspectAsync());
        Assert.True(await request.DispatchAsync(selected, CredentialFieldKind.Username, input: null));
        Assert.Equal(CredentialFieldKind.Username, renderer.PreparedKind);
        Assert.Null(renderer.PairedUsername);
        Assert.True(renderer.Filled && renderer.Released);
        Assert.Equal(0, passwords.ResolveCount);
    }

    [Theory]
    [InlineData("https://example.test", true)]
    [InlineData("https://example.test:8443", false)]
    [InlineData("https://other.example.test", false)]
    public async Task Browser_rechecks_the_form_and_exact_origin_before_reading_the_password(
        string savedOrigin, bool formRemoved)
    {
        var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new PendingCodeReader(),
            passwords: passwords);
        using var host = CreateCredentialBrowserHost(stores);
        var (_, renderer) = await OpenCredentialBrowserAsync(host);
        renderer.Actions = new(Password: true, Username: true, OneTimeCode: false);
        using var request = new CredentialPanelRequest(host);
        var selected = await SaveBrowserLoginAsync(stores, request.Owner, new CredentialDestination(savedOrigin));

        Assert.Equal(renderer.Actions, await request.InspectAsync());
        Assert.Equal(new Uri("https://example.test"), renderer.InspectedSite);
        if (formRemoved)
        {
            // The passive hint may already be stale when the person chooses a login.
            renderer.Actions = new(Password: false, Username: false, OneTimeCode: false);
        }

        Assert.False(await request.DispatchAsync(selected, CredentialFieldKind.Password, input: null));
        Assert.Equal(formRemoved, request.FormUnavailable);
        Assert.Equal(formRemoved ? renderer.InspectedSite : null, renderer.PreparedSite);
        Assert.False(renderer.Filled);
        Assert.Equal(0, passwords.ResolveCount);
    }

    private static MainWindowViewModel CreateCredentialBrowserHost(WorkspaceCredentials stores)
    {
        var files = new EmptyFileClients();
        var (client, _) = CreateSessionClient();
        return new MainWindowViewModel(
            client, CreateFixedCatalog(CreateCatalogSnapshot()), new SuccessfulConnectionRuntime(),
            new EmptySecretVault(), files, files,
            new TerminalStartupCommandDispatcher(new SuccessfulAuditStore(), TimeProvider.System),
            browserRendererViewFactory: new CredentialBrowserFactory(), workspaceCredentials: stores);
    }

    private static async Task<(BrowserRuntimePanelViewModel Panel, CredentialRenderer Renderer)> OpenCredentialBrowserAsync(
        MainWindowViewModel host)
    {
        Assert.True(await host.OpenLocalBrowserWorkspaceAsync());
        var panel = Assert.IsType<BrowserRuntimePanelViewModel>(host.ActivePanel);
        var renderer = Assert.IsAssignableFrom<CredentialRenderer>(panel.RendererView!.Renderer);
        panel.ApplyBrowserState(BrowserSessionState.Initial(new BrowserAddress(new Uri("https://example.test/login?fixture"))));
        Assert.True(host.IsWorkspaceCanvasVisible);
        Assert.True(host.HasDirectCredentialRoute);
        return (panel, renderer);
    }

    private static async Task<WorkspaceCredential> SaveBrowserLoginAsync(
        WorkspaceCredentials stores, WorkspaceId? owner, CredentialDestination site)
    {
        var store = await stores.AddStoreAsync(owner, global: true, "Synthetic", null, string.Empty, CancellationToken.None);
        Assert.NotNull(store);
        var registration = new CredentialRegistration("Test", site, null, string.Empty, string.Empty, store.Id,
            Username: "saved@example.test");
        using var password = SecretMaterial.CopyFrom("saved-password"u8);
        Assert.True(await stores.AddAsync(owner, global: true, registration, password, CancellationToken.None));
        return Assert.Single((await stores.ListAsync(owner, CancellationToken.None))!);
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
        public BrowserCredentialActions Actions { get; set; } = new(Password: false, Username: false, OneTimeCode: true);
        public Uri? InspectedSite { get; private set; }
        public Uri? PreparedSite { get; private set; }
        public string? PairedUsername { get; private set; }
        public CredentialFieldKind? PreparedKind { get; private set; }
        public bool Filled { get; private set; }
        public bool Released { get; private set; }
        public bool AccountMismatch { get; set; }
        public List<CredentialFieldKind> Fills { get; } = [];

        /// <summary>The page took what it got and shows its next step. Without this a second fill fails the test.</summary>
        public void ShowNextStep(BrowserCredentialActions actions)
        {
            Assert.True(Filled && Released);
            Filled = Released = false;
            Actions = actions;
        }

        public Task<BrowserCredentialActions?> InspectCredentialFormAsync(Uri storedUri, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            InspectedSite = storedUri;
            return Task.FromResult<BrowserCredentialActions?>(Actions);
        }

        public Task<IBrowserCredentialField?> PrepareCredentialAsync(
            Uri storedUri, CredentialFieldKind kind, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PreparedSite = storedUri;
            PreparedKind = kind;
            var available = kind switch
            {
                CredentialFieldKind.Password => Actions.Password,
                CredentialFieldKind.Username => Actions.Username,
                CredentialFieldKind.OneTimeCode => Actions.OneTimeCode,
                _ => false,
            };
            return Task.FromResult<IBrowserCredentialField?>(available ? this : null);
        }

        public Task<bool> FillAsync(SecretMaterial secret, CancellationToken cancellationToken) =>
            FillAsync(secret, null, cancellationToken);

        public Task<bool> FillAsync(SecretMaterial secret, string? username, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (AccountMismatch)
            {
                return Task.FromResult(false);
            }
            Assert.False(Filled);
            Assert.False(Released);
            Span<byte> bytes = stackalloc byte[secret.Length];
            secret.CopyTo(bytes);
            Assert.True(PreparedKind switch
            {
                CredentialFieldKind.Password when username is "manual@example.test" => bytes.SequenceEqual("manual-password"u8),
                CredentialFieldKind.Password when username is "saved@example.test" => bytes.SequenceEqual("saved-password"u8),
                CredentialFieldKind.Username => username is null && bytes.SequenceEqual("saved@example.test"u8),
                CredentialFieldKind.OneTimeCode => username is null && bytes.SequenceEqual("012345"u8),
                _ => false,
            });
            PairedUsername = username;
            Filled = true;
            Fills.Add(PreparedKind!.Value);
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
