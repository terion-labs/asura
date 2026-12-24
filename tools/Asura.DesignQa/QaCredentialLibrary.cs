using System.Reflection;
using Asura.App;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FluentIcons.Avalonia;
using FluentIcons.Common;

namespace Asura.DesignQa;

/// <summary>
/// An isolated fixture for the credential drawer. Models an available vault for
/// the setup controls, but keeps only synthetic metadata and opaque test handles in memory.
/// A capture must never resolve a real secret, launch a tool or contact a provider.
/// </summary>
internal sealed class QaCredentialLibrary : ISecretVault, ICredentialFieldReader, ICredentialDirectory
{
    private readonly Dictionary<SecretRef, (SecretMetadata Metadata, SecretMaterial Material)> _records = [];
    private static readonly string BitwardenSource =
        BitwardenAccount.Create(BitwardenAccount.UnitedStates, "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa")
        ?? throw new InvalidOperationException("Invalid sample Bitwarden account.");

    public const string SingleOrigin = "https://the-internet.herokuapp.com";
    public const string DispatchOrigin = "https://dispatch.demo.test";

    public static async Task PopulateAsync(WorkspaceCredentials credentials, WorkspaceId workspace, bool single, bool vault = false)
    {
        if (vault)
        {
            await StoreAsync(false, "Dispatch team", CredentialFieldProvider.Bitwarden, BitwardenSource);
            return;
        }

        if (single)
        {
            // The first format stored the entry without a username or a named
            // store. Exercise the compatibility path which derives its source.
            using var synthetic = SecretMaterial.CopyFrom("synthetic"u8);
            if (!await credentials.AddAsync(workspace, true,
                    new CredentialRegistration("test", new(SingleOrigin), null, string.Empty, string.Empty),
                    synthetic, CancellationToken.None))
            {
                throw new InvalidOperationException("Could not prepare the legacy login.");
            }

            return;
        }

        var team = await StoreAsync(false, "Team.kdbx", CredentialFieldProvider.KeePassXc, "/Demo/Team.kdbx");
        var bitwarden = await StoreAsync(false, "Bitwarden", CredentialFieldProvider.Bitwarden, BitwardenSource);
        var personal = await StoreAsync(true, "Personal", CredentialFieldProvider.OnePassword, "demo-account");
        var local = await StoreAsync(true, "Asura");
        await AddAsync(team, "Orders reader", new("orders-ro.demo.test:5432", "orders", "orders", "orders_reader"),
            "orders_reader", "Production/Orders reader", favorite: true);
        await AddAsync(team, "Customer portal", new(DispatchOrigin), "team@example.test", "Web/Customer portal");
        await AddAsync(team, "Staging database", new("staging.demo.test:5432", "staging", "staging", "staging_app"),
            "staging_app", "Development/Staging database");
        await AddAsync(team, "Test account", new("https://accounts.demo.test"), "qa@example.test", "Web/Test account");
        await AddAsync(bitwarden, "Dispatch operations", new(DispatchOrigin), "ops@demo.test", "11111111-1111-4111-8111-111111111111");
        await AddAsync(bitwarden, "Support console", new("https://support.demo.test"), "help@example.test", "22222222-2222-4222-8222-222222222222");
        await AddAsync(personal, "Dispatch", new(DispatchOrigin), "sam@demo.test", "demo-vault/dispatch");
        await AddAsync(local, "Release account", new("https://files.demo.test"), "deploy", favorite: true);
        await AddAsync(local, "Package registry", new("https://packages.demo.test"), "ci_bot", withCode: true);

        async Task<CredentialStore> StoreAsync(bool global, string name, CredentialFieldProvider? provider = null, string source = "") =>
            await credentials.AddStoreAsync(workspace, global, name, provider, source, CancellationToken.None)
                ?? throw new InvalidOperationException("Could not prepare the sample store.");

        async Task AddAsync(CredentialStore store, string label, CredentialDestination target, string username,
            string entry = "", bool favorite = false, bool withCode = false)
        {
            var registration = new CredentialRegistration(label, target, store.Provider, store.Source, entry,
                store.Id, username, Favorite: favorite);
            using var password = store.Provider is null ? SecretMaterial.CopyFrom("synthetic"u8) : null;
            using var setup = withCode ? SecretMaterial.CopyFrom("JBSWY3DPEHPK3PXP"u8) : null;
            if (!await credentials.AddAsync(workspace, store.Owner is null, registration, password, setup, CancellationToken.None))
            {
                throw new InvalidOperationException("Could not prepare the sample login.");
            }
        }
    }

    public SecretVaultAvailability Availability { get; } = new(SecretVaultAvailabilityState.Available,
        SecretVaultPersistenceKind.OsProtectedPersistent, SecretVaultCapabilities.Create | SecretVaultCapabilities.ListMetadata
            | SecretVaultCapabilities.Resolve, "qa", "qa_credentials", "Synthetic credential library");

    public bool CanRead(CredentialFieldRequest request) => true;

    public bool IsAvailable(CredentialFieldProvider provider) => true;

    public bool IsInstalled(CredentialFieldProvider provider) => true;

    public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) =>
        throw new NotSupportedException();

    public Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock,
        SecretMaterial? code, SecretMaterial? session, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (search is { Provider: CredentialFieldProvider.Bitwarden, Email: "sam@demo.test", RequestCode: { } requestCode })
        {
            return PromptAsync(requestCode, token);
        }
        if (search is { ByUrl: true, Query: DispatchOrigin } && (unlock is not null || session is not null)
            && string.Equals(search.Source, BitwardenSource, StringComparison.Ordinal))
        {
            return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success,
                [new("33333333-3333-4333-8333-333333333333", "Dispatch", "reports@demo.test", DispatchOrigin)],
                BitwardenSource, SecretMaterial.CopyFrom("synthetic-session"u8)));
        }
        if (search is { Browse: true, Source: var account } && string.Equals(account, BitwardenSource, StringComparison.Ordinal)
            && unlock is not null)
        {
            return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success,
            [
                new("33333333-3333-4333-8333-333333333333", "Dispatch", "reports@demo.test", DispatchOrigin) { HasCode = true },
                new("44444444-4444-4444-8444-444444444444", "Dispatch billing", "billing@demo.test", DispatchOrigin),
                new("55555555-5555-4555-8555-555555555555", "Order dashboard", "orders@demo.test", "https://orders.demo.test"),
                new("66666666-6666-4666-8666-666666666666", "Release account", "qa@demo.test", "https://packages.demo.test"),
            ], BitwardenSource, SecretMaterial.CopyFrom("synthetic-session"u8)));
        }
        if (search is not { Provider: CredentialFieldProvider.Bitwarden, Query: "Dispatch", ByUrl: false }
            || !string.Equals(search.Source, BitwardenSource, StringComparison.Ordinal)
            || unlock is null || code is not null || session is not null)
        {
            throw new InvalidOperationException("Unexpected password manager request during capture.");
        }

        return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success,
        [
            new("33333333-3333-4333-8333-333333333333", "Dispatch reports", "reports@demo.test", DispatchOrigin),
            new("44444444-4444-4444-8444-444444444444", "Dispatch billing", "billing@demo.test", DispatchOrigin),
        ], BitwardenSource, SecretMaterial.CopyFrom("synthetic-session"u8)));
    }

    private static async Task<CredentialDiscovery> PromptAsync(Func<CancellationToken, Task<SecretMaterial?>> requestCode, CancellationToken token)
    {
        using var input = await requestCode(token);
        return new(CredentialDiscoveryStatus.Unavailable, []);
    }

    public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock,
        CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<SecretMetadata>> CreateAsync(CreateSecretRequest request, SecretMaterial material,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var metadata = new SecretMetadata(request.Reference, request.Label, request.Kind, request.Scope,
            SecretVaultPersistenceKind.MemoryOnly, QaData.Now, QaData.Now);
        if (request.Kind is SecretKind.Other or SecretKind.Token)
        {
            _records.Add(request.Reference, (metadata, material.Clone()));
        }

        return ValueTask.FromResult(SecretVaultResult<SecretMetadata>.Succeed(metadata));
    }

    public ValueTask<SecretVaultResult<IReadOnlyList<SecretMetadata>>> ListMetadataAsync(
        ListSecretMetadataRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(SecretVaultResult<IReadOnlyList<SecretMetadata>>.Succeed(
            [.. _records.Values.Where(row => row.Metadata.Scope == request.Scope).Select(row => row.Metadata)]));

    public ValueTask<SecretVaultResult<SecretMaterial>> ResolveAsync(
        ResolveSecretRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_records.TryGetValue(request.Reference, out var row))
        {
            return ValueTask.FromResult(SecretVaultResult<SecretMaterial>.Fail(SecretVaultError.Create(SecretVaultErrorCode.NotFound)));
        }
        if (row.Metadata.Scope != request.Scope || !SecretScopeAccessPolicy.Default.IsAllowed(
            SecretVaultOperation.Resolve, request.Scope, request.Purpose))
        {
            throw new InvalidOperationException("Unexpected credential scope in capture.");
        }

        return ValueTask.FromResult(SecretVaultResult<SecretMaterial>.Succeed(row.Material.Clone()));
    }

    public ValueTask<SecretVaultResult<SecretMetadata>> GetMetadataAsync(
        GetSecretMetadataRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<SecretMetadata>> ReplaceAsync(
        ReplaceSecretRequest request, SecretMaterial material, CancellationToken cancellationToken)
    {
        var previous = _records[request.Reference];
        if (previous.Metadata.Kind != SecretKind.Token || previous.Metadata.Scope != request.Scope)
        {
            throw new InvalidOperationException("Expected a synthetic unlock handle.");
        }
        previous.Material.Dispose();
        _records[request.Reference] = (previous.Metadata, material.Clone());
        return ValueTask.FromResult(SecretVaultResult<SecretMetadata>.Succeed(previous.Metadata));
    }

    public ValueTask<SecretVaultResult<SecretMetadata>> RelabelAsync(
        RelabelSecretRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<SecretVaultResult<Unit>> DeleteAsync(
        DeleteSecretRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public void Reset()
    {
        foreach (var row in _records.Values)
        {
            row.Material.Dispose();
        }

        _records.Clear();
    }

    public void Dispose() => Reset();
}

/// <summary>
/// A presentation-only renderer. The page and its advertised form are fixtures,
/// never a network navigation. No path to preparing or filling a field exists.
/// </summary>
public class QaCredentialBrowser : DispatchProxy, IBrowserCredentialTarget
{
    private BrowserSessionState? _state;
    private bool _verification;

    public static async Task<BrowserRuntimePanelViewModel> CreatePanelAsync(
        MainWindowViewModel host, RuntimeWorkspaceViewModel workspace, RuntimeTabViewModel tab, bool single, bool verification)
    {
        var address = new BrowserAddress(new Uri(single
            ? QaCredentialLibrary.SingleOrigin + "/login"
            : QaCredentialLibrary.DispatchOrigin));
        var renderer = Create<IBrowserRenderer, QaCredentialBrowser>();
        var fixture = (QaCredentialBrowser)renderer;
        fixture._state = new BrowserSessionState(address, single ? "The Internet" : "Dispatch",
            BrowserLoadState.Ready, canGoBack: false, canGoForward: false, documentRevision: 1);
        fixture._verification = verification;
        var session = Create<ISessionHostClient, QaCredentialBrowser>();
        var view = new BrowserRendererView(Page(single, verification), renderer);
        var id = new PanelInstanceId("qa-credential-browser");
        var panel = new BrowserRuntimePanelViewModel(id, "Browser",
            new SessionOwner(HostMode.Desktop, host.WindowId, workspace.Id, tab.Id, id),
            address, session, host.ClientId, BuiltInConnections.Local, new Factory(view));
        // The presentation host adopts an existing local attachment when it
        // mounts, just as it does when returning to an already open tab.
        view.Attachment = new BrowserRendererAttachment(session, host.ClientId,
            panel.SessionRequest.SessionId, new AttachmentId("qa-credential-browser-attachment"));
        await panel.StartInitialization();
        return panel;
    }

    public Task<BrowserCredentialActions?> InspectCredentialFormAsync(Uri storedUri, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<BrowserCredentialActions?>(_state is not null &&
            string.Equals(storedUri.GetLeftPart(UriPartial.Authority),
                _state.Address.Value.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal)
                ? new BrowserCredentialActions(!_verification, !_verification, _verification)
                : null);
    }

    public Task<IBrowserCredentialField?> PrepareCredentialAsync(
        Uri storedUri, CredentialFieldKind kind, CancellationToken cancellationToken) =>
        throw new NotSupportedException("A presentation capture cannot fill a credential.");

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
    {
        "get_State" => _state,
        "add_StateChanged" or "remove_StateChanged" => null,
        nameof(ISessionHostClient.DetachAsync) => new ValueTask<HostResult<Unit>>(HostResult<Unit>.Succeed(Unit.Value, 1)),
        _ => throw new NotSupportedException(targetMethod?.Name),
    };

    private sealed class Factory(BrowserRendererView view) : IBrowserRendererViewFactory
    {
        public BrowserRendererView Create() => view;
        public BrowserRendererView CreateIsolatedHtmlPreview() => throw new NotSupportedException();

        public ValueTask<BrowserRendererView> CreateAsync(ConnectionProfile connection, CancellationToken cancellationToken)
            => ValueTask.FromResult(view);
    }

    private static Control Page(bool single, bool verification)
    {
        static TextBlock Text(string value, double size, bool heading = false) => new()
        {
            Text = value,
            FontSize = size,
            FontWeight = heading ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = heading ? Brushes.White : SolidColorBrush.Parse("#c3cad5"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        static Grid Field(string name, string value)
        {
            var label = Text(name, 13);
            label.HorizontalAlignment = HorizontalAlignment.Left;
            var data = Text(value, 13, heading: true);
            Grid.SetColumn(data, 1);
            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { label, data },
            };
        }

        var contents = new StackPanel
        {
            Width = 300,
            Spacing = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border
                {
                    Width = 52, Height = 52, CornerRadius = new CornerRadius(14),
                    Background = SolidColorBrush.Parse("#2e3c50"), HorizontalAlignment = HorizontalAlignment.Center,
                    Child = new SymbolIcon
                    {
                        Symbol = verification ? Symbol.Clock : Symbol.Globe, FontSize = 26,
                        Foreground = SolidColorBrush.Parse("#a2cbff"),
                    },
                },
                Text(single ? "Login Page" : verification ? "Verification code" : "Sign in to Dispatch", 21, heading: true),
            },
        };
        if (verification)
        {
            contents.Children.Add(Text("Dispatch  ·  sam@demo.test", 13));
        }

        var fields = new StackPanel { Spacing = 13 };
        if (verification)
        {
            fields.Children.Add(Field("Code", "—  —  —  —  —  —"));
        }
        else
        {
            fields.Children.Add(single ? Field("Username", "Empty") : Field("Account", "sam@demo.test"));
            fields.Children.Add(new Border { Height = 1, Background = SolidColorBrush.Parse("#2c333d") });
            fields.Children.Add(Field("Password", "Empty"));
        }

        contents.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = SolidColorBrush.Parse("#171b21"),
            Padding = new Thickness(16),
            Child = fields,
        });
        return new Border
        {
            Background = SolidColorBrush.Parse("#20262f"),
            Child = contents,
        };
    }
}
