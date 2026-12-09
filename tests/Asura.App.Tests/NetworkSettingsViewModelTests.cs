using System.Reflection;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed class NetworkSettingsViewModelTests
{
    private static readonly NetworkConnectionId ProxyId = new("office-proxy");

    [Fact]
    public void Profile_editor_round_trips_every_connection_kind_without_secret_material()
    {
        NetworkConnectionConfiguration[] configurations =
        [
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Socks5,
                "proxy.example.test",
                1080,
                "alice",
                new SecretRef("proxy-password")),
            new NetworkConnectionConfiguration.WireGuard(new SecretRef("wireguard-config")),
            new NetworkConnectionConfiguration.OpenVpn(new SecretRef("openvpn-profile")),
            new NetworkConnectionConfiguration.OpenVpn(
                new SecretRef("openvpn-profile"), "alice", new SecretRef("openvpn-password")),
            new NetworkConnectionConfiguration.AnyConnect(
                new Uri("https://vpn.example.test"),
                "alice",
                new SecretRef("vpn-password"),
                "employees",
                new SecretRef("vpn-certificate")),
            new NetworkConnectionConfiguration.Tailscale(
                "exit-node",
                new Uri("https://control.example.test"),
                new SecretRef("tailscale-auth-key")),
        ];

        foreach (var configuration in configurations)
        {
            var profile = Profile(configuration);
            var editor = new NetworkConnectionProfileEditorViewModel(profile, 17);

            var saved = editor.CreateSaveRequest();

            Assert.Equal(17, saved.ExpectedRevision);
            Assert.Equal(profile, saved.Profile);
        }
    }

    [Fact]
    public void Profile_editor_rejects_a_proxy_password_without_a_username()
    {
        var editor = new NetworkConnectionProfileEditorViewModel
        {
            Name = "Office proxy",
            Host = "proxy.example.test",
            Port = "1080",
            PasswordSecretReference = "proxy-password",
        };

        Assert.False(editor.IsValid);
        Assert.Contains("username", editor.ValidationMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<InvalidOperationException>(() => editor.CreateSaveRequest());
    }

    [Fact]
    public void Password_profiles_offer_a_session_only_prompt_instead_of_requiring_storage()
    {
        var editor = new NetworkConnectionProfileEditorViewModel
        {
            Name = "Office VPN",
            Gateway = "https://vpn.example.test",
            Username = "alice",
        };
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.AnyConnect);

        var prompt = Assert.IsType<NetworkCredentialOption>(
            editor.SelectedPasswordCredential);
        var profile = editor.CreateSaveRequest().Profile;

        Assert.Equal(NetworkCredentialOptionState.Prompt, prompt.State);
        Assert.Equal("Prompt on each connection", prompt.DisplayName);
        Assert.Null(Assert.IsType<NetworkConnectionConfiguration.AnyConnect>(
            profile.Configuration).PasswordSecret);
    }

    [Fact]
    public void OpenVpn_password_can_be_prompted_or_selected_from_the_vault()
    {
        var editor = new NetworkConnectionProfileEditorViewModel(Profile(
            new NetworkConnectionConfiguration.OpenVpn(new SecretRef("openvpn-profile"), "alice")), 1);
        Assert.Equal(NetworkCredentialOptionState.Prompt, editor.SelectedPasswordCredential?.State);
        Assert.Contains(editor.Credential.Targets, target => target.Target == NetworkCredentialTarget.OpenVpnPassword);
        Assert.Null(Assert.IsType<NetworkConnectionConfiguration.OpenVpn>(editor.CreateSaveRequest().Profile.Configuration).PasswordSecret);
        editor.PasswordSecretReference = "openvpn-password";
        var saved = Assert.IsType<NetworkConnectionConfiguration.OpenVpn>(editor.CreateSaveRequest().Profile.Configuration);
        Assert.Equal("alice", saved.Username);
        Assert.Equal(new SecretRef("openvpn-password"), saved.PasswordSecret);
    }

    [Fact]
    public void Policy_editor_keeps_selection_inside_the_available_connection_list()
    {
        var first = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "first.example.test",
            1080));
        var second = new NetworkConnectionProfile(
            new NetworkConnectionId("second"),
            NetworkConnectionProfile.CurrentSchemaVersion,
            "Second",
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080));
        using var editor = new NetworkPolicyEditorViewModel(
            [first, second],
            new NetworkPolicy([first.Id, second.Id], first.Id, true, true));

        editor.Connections.Single(option => option.Id == first.Id).IsAvailable = false;

        Assert.Equal(second.Id, editor.SelectedConnection?.Id);
        Assert.True(editor.IsEnabled);
        var saved = editor.CreatePolicy();
        Assert.Equal([second.Id], saved.Connections);
        Assert.Equal(second.Id, saved.SelectedConnectionId);
        Assert.True(saved.KillSwitchEnabled);
    }

    [Fact]
    public void Enabling_a_policy_without_a_remembered_route_selects_the_first_available_connection()
    {
        var profile = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        using var editor = new NetworkPolicyEditorViewModel(
            [profile],
            new NetworkPolicy([profile.Id], null, false, false));

        editor.IsEnabled = true;

        Assert.Equal(profile.Id, editor.SelectedConnection?.Id);
        Assert.True(editor.CreatePolicy().IsEnabled);
    }

    /// <summary>
    /// The Route picker is the whole choice: Direct first, then each offered
    /// route. Choosing a route turns the policy on, and choosing Direct
    /// turns it off without forgetting the route it used.
    /// </summary>
    [Fact]
    public void Route_picker_lists_direct_first_and_remembers_the_route_it_left()
    {
        var office = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        using var editor = new NetworkPolicyEditorViewModel(
            [office],
            new NetworkPolicy([office.Id], null, false, false));

        Assert.Equal(["Direct", office.Name], editor.RouteChoices.Select(choice => choice.Name), StringComparer.Ordinal);
        Assert.True(editor.SelectedRoute!.IsDirect);

        editor.SelectedRoute = editor.RouteChoices[1];
        Assert.True(editor.IsEnabled);
        Assert.Equal(office.Id, editor.SelectedConnection?.Id);
        Assert.Equal(office.Name, editor.SelectedRoute!.Name);

        editor.SelectedRoute = editor.RouteChoices[0];
        var policy = editor.CreatePolicy();
        Assert.False(policy.IsEnabled);
        Assert.Equal(office.Id, policy.SelectedConnectionId);
        Assert.True(editor.SelectedRoute!.IsDirect);

        // A list being rebuilt clears the picker for a moment.
        editor.SelectedRoute = null;
        Assert.True(editor.SelectedRoute!.IsDirect);
        Assert.False(editor.IsEnabled);
    }

    /// <summary>A route no longer offered leaves the picker, and the policy goes direct.</summary>
    [Fact]
    public void Route_picker_drops_a_route_that_is_no_longer_offered()
    {
        var office = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        using var editor = new NetworkPolicyEditorViewModel(
            [office],
            new NetworkPolicy([office.Id], office.Id, true, false));
        Assert.Equal(office.Name, editor.SelectedRoute!.Name);

        editor.Connections.Single().IsAvailable = false;

        Assert.Equal(["Direct"], editor.RouteChoices.Select(choice => choice.Name), StringComparer.Ordinal);
        Assert.True(editor.SelectedRoute!.IsDirect);
        Assert.False(editor.IsEnabled);
    }

    [Fact]
    public async Task Application_editor_saves_profile_and_policy_with_catalog_revisions()
    {
        var storedProfile = Store(Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080)), 11);
        var storedSettings = Store(new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([ProxyId], ProxyId, false, true)), 12);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [storedProfile],
            ApplicationNetworkSettings = [storedSettings],
        });
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        var item = Assert.Single(viewModel.Profiles);
        await viewModel.BeginEditProfileAsync(item, CancellationToken.None);
        viewModel.ProfileEditor!.Name = "Office proxy updated";

        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None));
        Assert.Equal(11, fixture.Proxy.LastProfileRevision);
        Assert.Equal("Office proxy updated", fixture.Proxy.LastProfile?.Name);

        // The route is saved as it changes, against the stored revision.
        viewModel.Policy.IsEnabled = true;
        await WaitUntilAsync(() => fixture.Proxy.LastSettings?.Policy.IsEnabled == true);
        Assert.Equal(12, fixture.Proxy.LastSettingsRevision);
        Assert.True(fixture.Proxy.LastSettings?.Policy.IsEnabled);
        Assert.True(fixture.Proxy.LastSettings?.Policy.KillSwitchEnabled);

        using var reloaded = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        Assert.True(reloaded.Policy.IsEnabled);
        Assert.True(reloaded.Policy.KillSwitchEnabled);
        Assert.Equal(ProxyId, reloaded.Policy.SelectedConnection?.Id);
    }

    /// <summary>
    /// The application route applies as it changes, like every other
    /// setting: the switch and the kill switch are saved without Save Route,
    /// and nothing is left as a draft.
    /// </summary>
    [Fact]
    public async Task Application_route_is_saved_as_it_changes()
    {
        var storedProfile = Store(Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080)), 11);
        var storedSettings = Store(new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([ProxyId], ProxyId, false, false)), 12);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [storedProfile],
            ApplicationNetworkSettings = [storedSettings],
        });
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        Assert.False(viewModel.HasPolicyValidationMessage);

        viewModel.Policy.IsEnabled = true;
        await WaitUntilAsync(() => fixture.Proxy.LastSettings?.Policy.IsEnabled == true);

        viewModel.Policy.KillSwitchEnabled = true;
        await WaitUntilAsync(() => fixture.Proxy.LastSettings?.Policy.KillSwitchEnabled == true);
        await WaitUntilAsync(() => !viewModel.Policy.IsDirty);

        using var reloaded = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        Assert.True(reloaded.Policy.IsEnabled);
        Assert.True(reloaded.Policy.KillSwitchEnabled);
    }

    /// <summary>
    /// Choosing a route while the default is Direct is one change. Saved as
    /// two, the first save could replace the editor before the route was
    /// switched on, and the default stayed Direct.
    /// </summary>
    [Fact]
    public async Task Choosing_another_route_from_direct_saves_it_switched_on()
    {
        var homeId = new NetworkConnectionId("home-proxy");
        var office = Store(Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080)), 11);
        var home = Store(Profile(
            new NetworkConnectionConfiguration.Proxy(NetworkProxyProtocol.Socks5, "home.example.test", 1080),
            homeId,
            "Home proxy"), 11);
        var storedSettings = Store(new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([ProxyId, homeId], ProxyId, false, false)), 12);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [office, home],
            ApplicationNetworkSettings = [storedSettings],
        });
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault);
        Assert.True(viewModel.Policy.SelectedRoute!.IsDirect);

        viewModel.Policy.SelectedRoute = viewModel.Policy.RouteChoices.Single(choice =>
            string.Equals(choice.Name, "Home proxy", StringComparison.Ordinal));
        await WaitUntilAsync(() => !viewModel.Policy.IsDirty);

        Assert.True(fixture.Proxy.LastSettings!.Policy.IsEnabled);
        Assert.Equal(homeId, fixture.Proxy.LastSettings.Policy.SelectedConnectionId);
        Assert.Equal("Home proxy", viewModel.Policy.SelectedRoute!.Name);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The route was not saved in time.");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Application_policy_derives_available_connections_from_the_global_catalog()
    {
        var secondId = new NetworkConnectionId("second-proxy");
        var first = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var second = Profile(
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080),
            secondId,
            "Second proxy");
        var storedSettings = Store(new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([first.Id], first.Id, false, true)), 4);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(first, 2), Store(second, 3)],
            ApplicationNetworkSettings = [storedSettings],
        });
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);

        Assert.Equal(2, viewModel.Policy.AvailableConnections.Count);
        Assert.All(viewModel.Policy.Connections, option => Assert.True(option.IsAvailable));

        Assert.True(await viewModel.SavePolicyAsync(CancellationToken.None));
        Assert.Equal(
            [first.Id, second.Id],
            fixture.Proxy.LastSettings?.Policy.Connections);
    }

    [Fact]
    public async Task Storing_a_network_credential_keeps_only_its_reference_in_the_profile()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        viewModel.BeginCreateProfile();
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.WireGuard);
        editor.Credential.Label = "Office WireGuard";
        editor.Credential.Value = "private configuration";

        Assert.True(await viewModel.StoreCredentialAsync(CancellationToken.None));
        Assert.Empty(vault.Proxy.CreateRequests);
        var pending = Assert.IsType<NetworkCredentialOption>(
            editor.SelectedConfigurationCredential);
        Assert.Equal(NetworkCredentialOptionState.Pending, pending.State);
        Assert.Equal("Office WireGuard · Ready to store", pending.DisplayName);
        Assert.Contains(
            "Stored when the route is saved",
            pending.Detail,
            StringComparison.Ordinal);
        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None));

        var request = Assert.Single(vault.Proxy.CreateRequests);
        Assert.Equal(SecretScopeKind.NetworkConnection, request.Scope.Kind);
        Assert.Equal(editor.Id.Value, request.Scope.OwnerId);
        Assert.Equal(editor.Id.Value, request.Purpose.TargetId);
        var saved = Assert.IsType<NetworkConnectionConfiguration.WireGuard>(
            fixture.Proxy.LastProfile?.Configuration);
        Assert.Equal(request.Reference, saved.ConfigurationSecret);
        Assert.Empty(editor.Credential.Value);
        Assert.DoesNotContain(
            "private configuration",
            saved.ConfigurationSecret.Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editing_and_deleting_a_profile_replaces_then_removes_its_credentials()
    {
        var originalReference = new SecretRef("old-proxy-password");
        var storedProfile = Store(Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080,
            "alice",
            originalReference)), 7);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [storedProfile],
        });
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        await viewModel.BeginEditProfileAsync(
            Assert.Single(viewModel.Profiles),
            CancellationToken.None);
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        editor.Credential.Label = "Replacement proxy password";
        editor.Credential.Value = "replacement password";

        Assert.True(await viewModel.StoreCredentialAsync(CancellationToken.None));
        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None));

        var replacementReference = Assert.Single(vault.Proxy.CreateRequests).Reference;
        var updated = Assert.IsType<NetworkConnectionConfiguration.Proxy>(
            fixture.Proxy.LastProfile?.Configuration);
        Assert.Equal(replacementReference, updated.PasswordSecret);
        Assert.Contains(vault.Proxy.DeleteRequests, request =>
            request.Reference == originalReference);

        Assert.True(await viewModel.DeleteProfileAsync(
            Assert.Single(viewModel.Profiles),
            CancellationToken.None));
        Assert.Empty(fixture.Proxy.CurrentSnapshot.NetworkConnections);
        Assert.Contains(vault.Proxy.DeleteRequests, request =>
            request.Reference == replacementReference);
    }

    [Fact]
    public async Task A_failed_profile_save_removes_the_unreferenced_vault_credential()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        fixture.Proxy.FailNextProfileSave = true;
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);
        viewModel.BeginCreateProfile();
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.WireGuard);
        editor.Credential.Label = "Office WireGuard";
        editor.Credential.Value = "private configuration";
        Assert.True(await viewModel.StoreCredentialAsync(CancellationToken.None));

        Assert.False(await viewModel.SaveProfileAsync(CancellationToken.None));

        var created = Assert.Single(vault.Proxy.CreateRequests);
        Assert.Equal(created.Reference, Assert.Single(vault.Proxy.DeleteRequests).Reference);
        Assert.NotNull(viewModel.ProfileEditor);

        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None));
        Assert.Equal(2, vault.Proxy.CreateRequests.Count);
        Assert.Equal(created.Reference, vault.Proxy.CreateRequests[1].Reference);
    }

    [Fact]
    public void A_bound_credential_without_metadata_is_presented_as_unavailable()
    {
        var editor = new NetworkConnectionProfileEditorViewModel(
            Profile(new NetworkConnectionConfiguration.WireGuard(
                new SecretRef("detached-import-reference"))),
            expectedRevision: 3);

        var selected = Assert.IsType<NetworkCredentialOption>(
            editor.SelectedConfigurationCredential);
        Assert.Equal(
            NetworkCredentialOptionState.MetadataUnavailable,
            selected.State);
        Assert.Equal("Credential metadata unavailable", selected.DisplayName);
        Assert.DoesNotContain(
            "detached-import-reference",
            selected.DisplayName,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editing_a_profile_lists_same_scope_credentials_and_selects_the_bound_label()
    {
        var bound = new SecretRef("wireguard-office");
        var spare = new SecretRef("wireguard-backup");
        var storedProfile = Store(Profile(
            new NetworkConnectionConfiguration.WireGuard(bound)), 7);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [storedProfile],
        });
        var vault = Vault();
        vault.Proxy.Metadata.AddRange(
        [
            Metadata(bound, "Office WireGuard", SecretKind.Other, ProxyId),
            Metadata(spare, "Backup WireGuard", SecretKind.Other, ProxyId),
            Metadata(
                new SecretRef("other-profile-config"),
                "Other connection",
                SecretKind.Other,
                new NetworkConnectionId("other-profile")),
            Metadata(
                new SecretRef("same-profile-password"),
                "Proxy password",
                SecretKind.Password,
                ProxyId),
        ]);
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);

        await viewModel.BeginEditProfileAsync(
            Assert.Single(viewModel.Profiles),
            CancellationToken.None);

        var request = Assert.Single(vault.Proxy.ListRequests);
        Assert.Equal(SecretScopeKind.NetworkConnection, request.Scope?.Kind);
        Assert.Equal(ProxyId.Value, request.Scope?.OwnerId);
        Assert.Equal(SecretUseKind.UserManagement, request.Purpose.Kind);
        Assert.Equal(ProxyId.Value, request.Purpose.TargetId);
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        Assert.Equal(2, editor.ConfigurationCredentialOptions.Count);
        Assert.Contains(editor.ConfigurationCredentialOptions, option =>
            option.Reference == spare && option.DisplayName == "Backup WireGuard · Configuration");
        Assert.DoesNotContain(editor.ConfigurationCredentialOptions, option =>
            option.Label is "Other connection" or "Proxy password");
        var selected = Assert.IsType<NetworkCredentialOption>(
            editor.SelectedConfigurationCredential);
        Assert.Equal(bound, selected.Reference);
        Assert.Equal("Office WireGuard · Configuration", selected.DisplayName);
        Assert.Contains(PlatformTerms.SecretStore, selected.Detail, StringComparison.Ordinal);
        Assert.Contains("Updated", selected.Detail, StringComparison.Ordinal);

        editor.SelectedConfigurationCredential = editor.ConfigurationCredentialOptions
            .Single(option => option.Reference == spare);
        var saved = Assert.IsType<NetworkConnectionConfiguration.WireGuard>(
            editor.CreateSaveRequest().Profile.Configuration);
        Assert.Equal(spare, saved.ConfigurationSecret);
    }

    [Fact]
    public async Task Missing_bound_metadata_is_explicit_after_the_vault_list_completes()
    {
        var storedProfile = Store(Profile(
            new NetworkConnectionConfiguration.WireGuard(
                new SecretRef("missing-wireguard"))), 7);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [storedProfile],
        });
        var vault = Vault();
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault);

        await viewModel.BeginEditProfileAsync(
            Assert.Single(viewModel.Profiles),
            CancellationToken.None);

        var selected = Assert.IsType<NetworkCredentialOption>(
            viewModel.ProfileEditor?.SelectedConfigurationCredential);
        Assert.Equal(NetworkCredentialOptionState.Unavailable, selected.State);
        Assert.Equal("Credential unavailable", selected.DisplayName);
        // The pop-up item stays one short line; what to do about it is said
        // under the field.
        Assert.Equal("Missing", selected.Detail);
        Assert.Contains("no longer in", selected.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Testing_keyless_Tailscale_uses_matching_live_authentication_without_opening_a_new_session(
        bool connected, bool changeExitNode)
    {
        var profile = Profile(new NetworkConnectionConfiguration.Tailscale("exit-node"));
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(profile, 1)],
        });
        var vault = Vault();
        var runtime = new RecordingNetworkRuntime(new WorkspaceNetworkSnapshot(
            WorkspaceNetworkState.Connected,
            WorkspaceNetworkEgress.ViaProxy(new Uri("socks5://127.0.0.1:49152")),
            profile.Id))
        { ActiveProfile = connected ? profile : null };
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, vault.Vault, runtime);
        await viewModel.BeginEditProfileAsync(Assert.Single(viewModel.Profiles), CancellationToken.None);
        if (changeExitNode)
        {
            viewModel.ProfileEditor!.ExitNode = "another-exit-node";
        }

        var expectedSuccess = connected && !changeExitNode;
        Assert.Equal(expectedSuccess, await viewModel.TestProfileAsync(CancellationToken.None));
        Assert.Empty(runtime.Requests);
        Assert.Null(runtime.LastSession);
        Assert.Empty(vault.Proxy.CreateRequests);
        Assert.Equal(expectedSuccess ? "Route already connected" : "Connect in a workspace first",
            viewModel.ProfileTestStatus);
    }

    [Fact]
    public async Task Testing_Tailscale_with_a_stored_key_can_still_open_a_temporary_session()
    {
        var profile = Profile(new NetworkConnectionConfiguration.Tailscale(
            "exit-node", authKeySecret: new SecretRef("auth-key")));
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(profile, 1)],
        });
        var runtime = new RecordingNetworkRuntime(new WorkspaceNetworkSnapshot(
            WorkspaceNetworkState.Connected,
            WorkspaceNetworkEgress.ViaProxy(new Uri("socks5://127.0.0.1:49152")), profile.Id));
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault, runtime);
        await viewModel.BeginEditProfileAsync(Assert.Single(viewModel.Profiles), CancellationToken.None);

        Assert.True(await viewModel.TestProfileAsync(CancellationToken.None));
        Assert.Single(runtime.Requests);
        Assert.True(runtime.LastSession?.IsDisposed);
    }

    [Fact]
    public async Task Testing_a_draft_uses_a_temporary_host_route_and_cleans_pending_credentials()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        var vault = Vault();
        var runtime = new RecordingNetworkRuntime(new WorkspaceNetworkSnapshot(
            WorkspaceNetworkState.Connected,
            WorkspaceNetworkEgress.ViaProxy(new Uri("socks5://127.0.0.1:49152")),
            ProxyId));
        using var viewModel = new NetworkSettingsViewModel(
            fixture.Catalog,
            vault.Vault,
            runtime);
        viewModel.BeginCreateProfile();
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.WireGuard);
        editor.Credential.Label = "Office WireGuard";
        editor.Credential.Value = "private configuration";
        Assert.True(await viewModel.StoreCredentialAsync(CancellationToken.None));

        Assert.True(await viewModel.TestProfileAsync(CancellationToken.None));

        var request = Assert.Single(runtime.Requests);
        Assert.IsType<WorkspaceNetworkPlacement.HostPlacement>(request.Placement);
        Assert.True(request.InitialPolicy.Policy.IsEnabled);
        Assert.False(request.InitialPolicy.Policy.KillSwitchEnabled);
        Assert.Equal(editor.Id, request.InitialPolicy.Policy.SelectedConnectionId);
        var tested = Assert.Single(request.InitialPolicy.Connections);
        var configuration = Assert.IsType<NetworkConnectionConfiguration.WireGuard>(
            tested.Configuration);
        Assert.Equal(
            Assert.Single(vault.Proxy.CreateRequests).Reference,
            configuration.ConfigurationSecret);
        Assert.Equal(
            configuration.ConfigurationSecret,
            Assert.Single(vault.Proxy.DeleteRequests).Reference);
        Assert.True(runtime.LastSession?.IsDisposed);
        Assert.Null(fixture.Proxy.LastProfile);
        Assert.Equal("Host provider ready", viewModel.ProfileTestStatus);
        Assert.Equal(
            "The host VPN session is ready. Isolated workspace attachment is verified when the route is selected in a workspace.",
            viewModel.ProfileTestDetail);
        Assert.False(viewModel.ProfileTestHasError);

        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None));
        Assert.Equal(2, vault.Proxy.CreateRequests.Count);
    }

    [Fact]
    public async Task Testing_an_invalid_draft_does_not_open_the_runtime()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        var vault = Vault();
        var runtime = new RecordingNetworkRuntime(WorkspaceNetworkSnapshot.Direct);
        using var viewModel = new NetworkSettingsViewModel(
            fixture.Catalog,
            vault.Vault,
            runtime);
        viewModel.BeginCreateProfile();

        Assert.False(await viewModel.TestProfileAsync(CancellationToken.None));

        Assert.Empty(runtime.Requests);
        Assert.Equal("Settings need attention", viewModel.ProfileTestStatus);
        Assert.True(viewModel.ProfileTestHasError);
    }

    [Fact]
    public async Task A_gateway_Uri_cant_parse_is_named_in_words_not_the_parser_text()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        var vault = Vault();
        var runtime = new RecordingNetworkRuntime(WorkspaceNetworkSnapshot.Direct);
        using var viewModel = new NetworkSettingsViewModel(
            fixture.Catalog,
            vault.Vault,
            runtime);
        viewModel.BeginCreateProfile();
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(viewModel.ProfileEditor);
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.AnyConnect);
        editor.Name = "Office VPN";
        editor.Gateway = "https://";

        Assert.Equal(nameof(editor.Gateway), editor.InvalidFieldName);
        Assert.Equal(
            "Enter the gateway as a complete HTTPS address, such as https://vpn.example.com.",
            editor.ValidationMessage);
        Assert.False(await viewModel.TestProfileAsync(CancellationToken.None));
        Assert.Equal(editor.ValidationMessage, viewModel.ProfileTestDetail);
        Assert.False(await viewModel.SaveProfileAsync(CancellationToken.None));
        Assert.Equal(editor.ValidationMessage, viewModel.OperationStatus);
        Assert.DoesNotContain("Invalid URI", viewModel.OperationStatus, StringComparison.Ordinal);
        Assert.Empty(runtime.Requests);
    }

    [Theory]
    [InlineData("http://vpn.example.test")]
    [InlineData("vpn.example.test")]
    public void A_core_argument_refusal_never_shows_its_parameter_suffix(string gateway)
    {
        var editor = new NetworkConnectionProfileEditorViewModel
        {
            Name = "Office VPN",
            Gateway = gateway,
        };
        editor.SelectedKind = editor.KindOptions.Single(option =>
            option.Kind == NetworkConnectionKind.AnyConnect);

        Assert.Equal(nameof(editor.Gateway), editor.InvalidFieldName);
        Assert.DoesNotContain("Parameter", editor.ValidationMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("absolute HTTPS URL", editor.ValidationMessage, StringComparison.Ordinal);
        var refusal = Assert.Throws<InvalidOperationException>(() => editor.CreateSaveRequest());
        Assert.Equal(editor.ValidationMessage, refusal.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("proxy.example.test/path")]
    public void A_proxy_host_core_refuses_is_named_under_the_host_field(string host)
    {
        var editor = new NetworkConnectionProfileEditorViewModel
        {
            Name = "Office proxy",
            Host = host,
            Port = "1080",
        };

        Assert.Equal(nameof(editor.Host), editor.InvalidFieldName);
        Assert.StartsWith("Enter the proxy’s host name or IP address", editor.ValidationMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("Parameter", editor.ValidationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_connection_name_says_to_enter_one()
    {
        var editor = new NetworkConnectionProfileEditorViewModel
        {
            Name = " ",
            Host = "proxy.example.test",
            Port = "1080",
        };

        Assert.Equal(nameof(editor.Name), editor.InvalidFieldName);
        Assert.Equal("Enter a name for this route.", editor.ValidationMessage);
    }

    [Fact]
    public async Task Testing_reports_the_runtime_failure_and_disposes_the_route()
    {
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty);
        var vault = Vault();
        var runtime = new RecordingNetworkRuntime(new WorkspaceNetworkSnapshot(
            WorkspaceNetworkState.Failed,
            WorkspaceNetworkEgress.Direct,
            ProxyId,
            new NetworkConnectionError(
                NetworkConnectionErrorCode.ConnectionFailed,
                "test_route_failed",
                "The gateway rejected the connection.",
                retryable: true)));
        using var viewModel = new NetworkSettingsViewModel(
            fixture.Catalog,
            vault.Vault,
            runtime);
        viewModel.BeginCreateProfile();
        var editor = Assert.IsType<NetworkConnectionProfileEditorViewModel>(
            viewModel.ProfileEditor);
        editor.Name = "Office HTTP proxy";
        editor.Host = "proxy.example.test";
        editor.Port = "8080";

        Assert.False(await viewModel.TestProfileAsync(CancellationToken.None));

        Assert.Equal("Test failed", viewModel.ProfileTestStatus);
        Assert.Equal("The gateway rejected the connection.", viewModel.ProfileTestDetail);
        Assert.True(viewModel.ProfileTestHasError);
        Assert.True(runtime.LastSession?.IsDisposed);
    }

    [Fact]
    public void Workspace_editor_stores_a_complete_override_or_inherits_the_application_policy()
    {
        var profile = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var second = Profile(
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080),
            new NetworkConnectionId("second-proxy"),
            "Second proxy");
        var appSettings = new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([profile.Id], profile.Id, true, true));
        using var editor = new WorkspaceEditorViewModel(
            Workspace(networkOverride: null),
            4,
            [],
            [],
            [],
            fileProviders: [],
            networkConnections: [profile, second],
            applicationNetworkSettings: appSettings);

        Assert.False(editor.OverridesNetworkSettings);
        Assert.Null(editor.CreateSaveRequest().Definition.NetworkOverride);

        editor.OverridesNetworkSettings = true;
        var saved = Assert.IsType<NetworkPolicy>(
            editor.CreateSaveRequest().Definition.NetworkOverride);
        Assert.Equal([profile.Id, second.Id], saved.Connections);
        Assert.Equal(profile.Id, saved.SelectedConnectionId);
        Assert.True(saved.IsEnabled);
        Assert.True(saved.KillSwitchEnabled);
    }

    [Fact]
    public void Workspace_editor_preserves_an_explicit_connection_subset()
    {
        var first = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var second = Profile(
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080),
            new NetworkConnectionId("second-proxy"),
            "Second proxy");
        var workspacePolicy = new NetworkPolicy([second.Id], second.Id, true, true);
        using var editor = new WorkspaceEditorViewModel(
            Workspace(workspacePolicy),
            4,
            [],
            [],
            [],
            fileProviders: [],
            networkConnections: [first, second],
            applicationNetworkSettings: ApplicationNetworkSettings.Default);

        var saved = Assert.IsType<NetworkPolicy>(
            editor.CreateSaveRequest().Definition.NetworkOverride);
        Assert.Equal([second.Id], saved.Connections);
        Assert.Equal(second.Id, saved.SelectedConnectionId);
    }

    [Fact]
    public void Open_workspace_override_editor_refreshes_when_a_global_profile_is_added()
    {
        var first = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var second = Profile(
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080),
            new NetworkConnectionId("second-proxy"),
            "Second proxy");
        var workspace = Workspace(new NetworkPolicy(
            [first.Id],
            first.Id,
            isEnabled: true,
            killSwitchEnabled: true));
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(first, 1)],
            Workspaces = [Store(workspace, 2)],
        });
        using var settings = new WorkspaceSettingsViewModel(fixture.Catalog);
        Assert.True(settings.TryBeginEdit(workspace.Id, out _, out _));

        var updated = fixture.Proxy.CurrentSnapshot with
        {
            NetworkConnections = [Store(first, 1), Store(second, 1)],
        };
        fixture.Proxy.CurrentSnapshot = updated;
        settings.ApplyCatalog(updated);

        Assert.Equal(2, settings.Editor!.NetworkPolicy.Connections.Count);
        Assert.True(settings.Editor.NetworkPolicy.Connections
            .Single(option => option.Id == first.Id).IsAvailable);
        Assert.False(settings.Editor.NetworkPolicy.Connections
            .Single(option => option.Id == second.Id).IsAvailable);
        Assert.Equal(first.Id, settings.Editor.NetworkPolicy.SelectedConnection?.Id);
    }

    [Fact]
    public async Task Workspace_settings_save_and_reload_a_complete_override_then_restore_inheritance()
    {
        var profile = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var appSettings = new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            "Application networking",
            new NetworkPolicy([profile.Id], profile.Id, true, true));
        var workspace = Workspace(networkOverride: null);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(profile, 2)],
            ApplicationNetworkSettings = [Store(appSettings, 3)],
            Workspaces = [Store(workspace, 4)],
        });
        using var settings = new WorkspaceSettingsViewModel(fixture.Catalog);
        Assert.True(settings.TryBeginEdit(workspace.Id, out _, out _));
        settings.Editor!.OverridesNetworkSettings = true;

        Assert.True((await settings.SaveAsync(CancellationToken.None)).IsSuccess);
        Assert.True(settings.TryBeginEdit(workspace.Id, out _, out _));
        Assert.True(settings.Editor!.OverridesNetworkSettings);
        Assert.Equal(profile.Id, settings.Editor.NetworkPolicy.SelectedConnection?.Id);
        Assert.True(settings.Editor.NetworkPolicy.IsEnabled);
        Assert.True(settings.Editor.NetworkPolicy.KillSwitchEnabled);

        settings.Editor.OverridesNetworkSettings = false;
        Assert.True((await settings.SaveAsync(CancellationToken.None)).IsSuccess);
        Assert.True(settings.TryBeginEdit(workspace.Id, out _, out _));
        Assert.False(settings.Editor!.OverridesNetworkSettings);
        Assert.Null(settings.Editor.CreateSaveRequest().Definition.NetworkOverride);
    }

    /// <summary>
    /// The page that owns the shared routes and the default has to answer
    /// "who is affected if I change this?": each route says who sends traffic
    /// through it, and the default names the workspaces it does not reach.
    /// </summary>
    [Fact]
    public void Routes_say_who_uses_them_and_the_default_names_the_workspaces_it_does_not_reach()
    {
        var first = Profile(new NetworkConnectionConfiguration.Proxy(
            NetworkProxyProtocol.Socks5,
            "proxy.example.test",
            1080));
        var second = Profile(
            new NetworkConnectionConfiguration.Proxy(
                NetworkProxyProtocol.Http,
                "second.example.test",
                8080),
            new NetworkConnectionId("second-proxy"),
            "Second proxy");
        static WorkspaceDefinition Named(string id, string name, NetworkPolicy? networkOverride) => new(
            new WorkspaceId(id),
            WorkspaceDefinition.CurrentSchemaVersion,
            name,
            null,
            null,
            [],
            networkOverride: networkOverride);
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(first, 2), Store(second, 3)],
            ApplicationNetworkSettings =
            [
                Store(new ApplicationNetworkSettings(
                    ApplicationNetworkSettings.DefaultId,
                    ApplicationNetworkSettings.CurrentSchemaVersion,
                    "Application networking",
                    new NetworkPolicy([first.Id, second.Id], first.Id, true, false)), 4),
            ],
            Workspaces =
            [
                Store(Named("plain", "Plain", null), 1),
                // Chosen but switched to Direct: it carries no traffic.
                Store(Named("lab", "Lab", new NetworkPolicy([second.Id], second.Id, false, false)), 1),
                Store(Named("field", "Field", new NetworkPolicy([second.Id], second.Id, true, true)), 1),
            ],
        });
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault);

        var routes = viewModel.Profiles.ToDictionary(profile => profile.Id);
        Assert.Equal("Default route", routes[first.Id].Usage);
        Assert.EndsWith(" · Default route", routes[first.Id].Detail, StringComparison.Ordinal);
        Assert.Equal("Used by Field", routes[second.Id].Usage);
        Assert.True(viewModel.HasWorkspacesWithOwnSettings);
        Assert.Equal(
            ["Field", "Lab"],
            viewModel.WorkspacesWithOwnSettings.Select(link => link.Name),
            StringComparer.Ordinal);
        Assert.All(
            viewModel.WorkspacesWithOwnSettings,
            link => Assert.Equal(WorkspaceSettingsSection.Network, link.Section));
        Assert.Equal(
            "Open Field's Network settings",
            viewModel.WorkspacesWithOwnSettings[0].AccessibleName);
    }

    /// <summary>
    /// Settings › Networking is the page for what every workspace shares: a
    /// route that belongs to one workspace is left out of the list and out
    /// of the default, and the page says which workspaces have such routes.
    /// </summary>
    [Fact]
    public void Settings_lists_the_shared_routes_and_names_the_workspaces_with_their_own()
    {
        var shared = Profile(SocksProxy());
        var own = Profile(SocksProxy(), new NetworkConnectionId("field-vpn"), "Field VPN") with
        {
            OwnerWorkspaceId = new WorkspaceId("field"),
        };
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(shared, 2), Store(own, 3)],
            Workspaces =
            [
                Store(Named("plain", "Plain"), 1),
                Store(Named("field", "Field"), 1),
            ],
        });
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault);

        Assert.Equal(shared.Id, Assert.Single(viewModel.Profiles).Id);
        Assert.Equal(shared.Id, Assert.Single(viewModel.Policy.Connections).Id);
        var link = Assert.Single(viewModel.WorkspacesWithOwnRoutes);
        Assert.Equal("Field", link.Name);
        Assert.Equal(WorkspaceSettingsSection.Network, link.Section);
        Assert.True(viewModel.HasWorkspacesWithOwnRoutes);
        Assert.Equal(
            ["Field", "Plain"],
            viewModel.MoveTargets.Select(target => target.Name).Order(StringComparer.Ordinal),
            StringComparer.Ordinal);
        // The workspace's settings still reach its route by id.
        Assert.Equal("Field VPN", viewModel.Find(own.Id)?.Name);
        Assert.Null(viewModel.Find(new NetworkConnectionId("gone")));
    }

    [Fact]
    public async Task A_route_added_from_a_workspace_belongs_to_that_workspace()
    {
        var field = new WorkspaceId("field");
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            Workspaces = [Store(Named("field", "Field"), 1)],
        });
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault);

        viewModel.BeginCreateProfile(field);
        viewModel.ProfileEditor!.Name = "Field VPN";
        viewModel.ProfileEditor.Host = "vpn.example.test";
        viewModel.ProfileEditor.Port = "1080";
        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None), viewModel.OperationStatus);

        Assert.Equal(field, fixture.Proxy.LastProfile?.OwnerWorkspaceId);
        Assert.Empty(viewModel.Profiles);
        Assert.Equal("Field", Assert.Single(viewModel.WorkspacesWithOwnRoutes).Name);

        // The next route added from Settings is shared again.
        viewModel.BeginCreateProfile();
        viewModel.ProfileEditor!.Name = "Office proxy";
        viewModel.ProfileEditor.Host = "proxy.example.test";
        viewModel.ProfileEditor.Port = "1080";
        Assert.True(await viewModel.SaveProfileAsync(CancellationToken.None), viewModel.OperationStatus);
        Assert.Null(fixture.Proxy.LastProfile?.OwnerWorkspaceId);
        Assert.Equal("Office proxy", Assert.Single(viewModel.Profiles).Name);
    }

    [Fact]
    public async Task Moving_a_route_says_where_it_went_or_why_it_stayed()
    {
        var field = new WorkspaceId("field");
        var shared = Profile(SocksProxy());
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(shared, 2)],
            Workspaces = [Store(Named("field", "Field"), 1)],
        });
        using var viewModel = new NetworkSettingsViewModel(fixture.Catalog, Vault().Vault);
        var item = Assert.Single(viewModel.Profiles);

        Assert.True(await viewModel.MoveProfileAsync(item, field, CancellationToken.None));
        Assert.Equal("“Office proxy” now belongs to the “Field” workspace.", viewModel.OperationStatus);
        Assert.False(viewModel.HasError);
        Assert.Empty(viewModel.Profiles);

        Assert.True(await viewModel.MoveProfileAsync(item, owner: null, CancellationToken.None));
        Assert.Equal("“Office proxy” is now shared by all workspaces.", viewModel.OperationStatus);
        Assert.Single(viewModel.Profiles);

        fixture.Proxy.NextMoveError = new DefinitionStoreError(
            DefinitionStoreErrorCode.DependencyConflict,
            "“Office proxy” is the default route. Choose another default in Settings › Networking first.");
        Assert.False(await viewModel.MoveProfileAsync(item, field, CancellationToken.None));
        Assert.True(viewModel.HasError);
        Assert.StartsWith("“Office proxy” is the default route.", viewModel.OperationStatus, StringComparison.Ordinal);
        Assert.Single(viewModel.Profiles);
    }

    /// <summary>
    /// A workspace's Network tab offers the shared routes and its own. Its
    /// own are marked, and one added while the tab lists routes is offered
    /// at once: someone who adds a route to a workspace means to use it.
    /// </summary>
    [Fact]
    public void A_workspace_offers_its_own_routes_beside_the_shared_ones()
    {
        var shared = Profile(SocksProxy());
        var workspace = Workspace(new NetworkPolicy([shared.Id], shared.Id, true, false));
        var own = Profile(SocksProxy(), new NetworkConnectionId("own-vpn"), "Own VPN") with
        {
            OwnerWorkspaceId = workspace.Id,
        };
        var elsewhere = Profile(SocksProxy(), new NetworkConnectionId("other-vpn"), "Other VPN") with
        {
            OwnerWorkspaceId = new WorkspaceId("other"),
        };
        var fixture = Catalog(DefinitionCatalogSnapshot.Empty with
        {
            NetworkConnections = [Store(shared, 1), Store(elsewhere, 1)],
            Workspaces = [Store(workspace, 2), Store(Named("other", "Other"), 1)],
        });
        using var settings = new WorkspaceSettingsViewModel(fixture.Catalog);
        Assert.True(settings.TryBeginEdit(workspace.Id, out _, out _));
        var editor = settings.Editor!;
        Assert.True(editor.CanHaveOwnRoutes);
        Assert.Equal(shared.Id, Assert.Single(editor.NetworkPolicy.Connections).Id);
        Assert.False(editor.IsDirty);

        var updated = fixture.Proxy.CurrentSnapshot with
        {
            NetworkConnections = [Store(shared, 1), Store(elsewhere, 1), Store(own, 1)],
        };
        fixture.Proxy.CurrentSnapshot = updated;
        settings.ApplyCatalog(updated);

        var added = editor.NetworkPolicy.Connections.Single(option => option.Id == own.Id);
        Assert.True(added.IsOwn);
        Assert.True(added.IsAvailable);
        Assert.False(editor.NetworkPolicy.Connections.Single(option => option.Id == shared.Id).IsOwn);
        Assert.DoesNotContain(editor.NetworkPolicy.Connections, option => option.Id == elsewhere.Id);
        Assert.True(editor.IsDirty);
        Assert.Equal(
            [shared.Id, own.Id],
            editor.CreateSaveRequest().Definition.NetworkOverride!.Connections);
        // The route in use stays the one that was chosen.
        Assert.Equal(shared.Id, editor.NetworkPolicy.SelectedConnection?.Id);
    }

    [Fact]
    public void A_workspace_that_follows_the_default_is_told_about_its_own_routes()
    {
        var workspace = Workspace(networkOverride: null);
        var own = Profile(SocksProxy(), new NetworkConnectionId("own-vpn"), "Own VPN") with
        {
            OwnerWorkspaceId = workspace.Id,
        };
        using var editor = new WorkspaceEditorViewModel(
            workspace,
            4,
            [],
            [],
            [],
            fileProviders: [],
            networkConnections: [Profile(SocksProxy()), own],
            applicationNetworkSettings: ApplicationNetworkSettings.Default);

        Assert.Equal(
            "This workspace follows the default for all workspaces. It has a route of its own; choose Custom to use it.",
            editor.NetworkModeSummary);

        editor.OverridesNetworkSettings = true;
        Assert.Equal(
            "This workspace keeps its own route, kill switch, and list of offered routes.",
            editor.NetworkModeSummary);
        Assert.True(editor.NetworkPolicy.Connections.Single(option => option.Id == own.Id).IsOwn);
    }

    private static NetworkConnectionConfiguration.Proxy SocksProxy() =>
        new(NetworkProxyProtocol.Socks5, "proxy.example.test", 1080);

    private static WorkspaceDefinition Named(
        string id,
        string name,
        NetworkPolicy? networkOverride = null) => new(
        new WorkspaceId(id),
        WorkspaceDefinition.CurrentSchemaVersion,
        name,
        null,
        null,
        [],
        networkOverride: networkOverride);

    private static NetworkConnectionProfile Profile(
        NetworkConnectionConfiguration configuration,
        NetworkConnectionId? id = null,
        string name = "Office proxy") => new(
        id ?? ProxyId,
        NetworkConnectionProfile.CurrentSchemaVersion,
        name,
        configuration);

    private static WorkspaceDefinition Workspace(NetworkPolicy? networkOverride) => new(
        new WorkspaceId("network-workspace"),
        WorkspaceDefinition.CurrentSchemaVersion,
        "Network workspace",
        null,
        null,
        [],
        networkOverride: networkOverride);

    private static StoredDefinition<T> Store<T>(T value, long revision)
        where T : IDurableDefinition =>
        new(value, revision, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private static SecretMetadata Metadata(
        SecretRef reference,
        string label,
        SecretKind kind,
        NetworkConnectionId ownerId) => new(
        reference,
        label,
        kind,
        new SecretScope(SecretScopeKind.NetworkConnection, ownerId.Value),
        SecretVaultPersistenceKind.OsProtectedPersistent,
        DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2026, 9, 4, 10, 30, 0, TimeSpan.Zero));

    private static CatalogFixture Catalog(DefinitionCatalogSnapshot snapshot)
    {
        var catalog = DispatchProxy.Create<IDefinitionCatalog, RecordingCatalogProxy>();
        var proxy = (RecordingCatalogProxy)(object)catalog;
        proxy.CurrentSnapshot = snapshot;
        return new(catalog, proxy);
    }

    private static VaultFixture Vault()
    {
        var vault = DispatchProxy.Create<ISecretVault, RecordingVaultProxy>();
        return new(vault, (RecordingVaultProxy)(object)vault);
    }

    private sealed record CatalogFixture(
        IDefinitionCatalog Catalog,
        RecordingCatalogProxy Proxy);

    private sealed record VaultFixture(
        ISecretVault Vault,
        RecordingVaultProxy Proxy);

    private sealed class RecordingNetworkRuntime(
        WorkspaceNetworkSnapshot snapshot) : IWorkspaceNetworkRuntime
    {
        public NetworkConnectionProfile? ActiveProfile { get; init; }

        public WorkspaceNetworkSnapshot? FindConnected(NetworkConnectionProfile profile) =>
            ActiveProfile?.Id == profile.Id && ActiveProfile.Configuration == profile.Configuration
                ? snapshot
                : null;

        public List<WorkspaceNetworkOpenRequest> Requests { get; } = [];

        public RecordingNetworkSession? LastSession { get; private set; }

        public ValueTask<IWorkspaceNetworkSession> OpenAsync(
            WorkspaceNetworkOpenRequest request,
            IProgress<NetworkConnectionProgress>? progress,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            progress?.Report(new NetworkConnectionProgress("Checking the route…"));
            LastSession = new RecordingNetworkSession(snapshot);
            return ValueTask.FromResult<IWorkspaceNetworkSession>(LastSession);
        }
    }

    private sealed class RecordingNetworkSession(
        WorkspaceNetworkSnapshot snapshot) : IWorkspaceNetworkSession
    {
        public WorkspaceNetworkSnapshot Snapshot { get; } = snapshot;

        public bool IsDisposed { get; private set; }

        public event EventHandler<WorkspaceNetworkSnapshot>? Changed
        {
            add { }
            remove { }
        }

        public ValueTask<NetworkConnectionResult<WorkspaceNetworkSnapshot>> ApplyAsync(
            WorkspaceNetworkPolicyUpdate update,
            IProgress<NetworkConnectionProgress>? progress,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    public class RecordingVaultProxy : DispatchProxy
    {
        public List<CreateSecretRequest> CreateRequests { get; } = [];

        public List<DeleteSecretRequest> DeleteRequests { get; } = [];

        public List<ListSecretMetadataRequest> ListRequests { get; } = [];

        public List<SecretMetadata> Metadata { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            args ??= [];
            if (targetMethod?.Name == nameof(ISecretVault.CreateAsync)
                && args is
                [
                    CreateSecretRequest request,
                    SecretMaterial,
                    CancellationToken,
                ])
            {
                CreateRequests.Add(request);
                var metadata = new SecretMetadata(
                    request.Reference,
                    request.Label,
                    request.Kind,
                    request.Scope,
                    SecretVaultPersistenceKind.OsProtectedPersistent,
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch);
                return ValueTask.FromResult(
                    SecretVaultResult<SecretMetadata>.Succeed(metadata));
            }

            if (targetMethod?.Name == nameof(ISecretVault.DeleteAsync)
                && args is
                [
                    DeleteSecretRequest deleteRequest,
                    CancellationToken,
                ])
            {
                DeleteRequests.Add(deleteRequest);
                return ValueTask.FromResult(SecretVaultResult<Unit>.Succeed(Unit.Value));
            }

            if (targetMethod?.Name == nameof(ISecretVault.ListMetadataAsync)
                && args is
                [
                    ListSecretMetadataRequest listRequest,
                    CancellationToken,
                ])
            {
                ListRequests.Add(listRequest);
                return ValueTask.FromResult(
                    SecretVaultResult<IReadOnlyList<SecretMetadata>>.Succeed(
                        [.. Metadata]));
            }

            return targetMethod?.Name switch
            {
                "get_Availability" => new SecretVaultAvailability(
                    SecretVaultAvailabilityState.Available,
                    SecretVaultPersistenceKind.OsProtectedPersistent,
                    SecretVaultCapabilities.All,
                    "test",
                    "test_available",
                    "Test credential vault is available."),
                nameof(IDisposable.Dispose) => null,
                _ => throw new NotSupportedException(targetMethod?.Name),
            };
        }
    }

    public class RecordingCatalogProxy : DispatchProxy
    {
        public DefinitionCatalogSnapshot CurrentSnapshot { get; set; } =
            DefinitionCatalogSnapshot.Empty;

        public NetworkConnectionProfile? LastProfile { get; private set; }

        public long? LastProfileRevision { get; private set; }

        public ApplicationNetworkSettings? LastSettings { get; private set; }

        public long? LastSettingsRevision { get; private set; }

        public WorkspaceDefinition? LastWorkspace { get; private set; }

        public long? LastWorkspaceRevision { get; private set; }

        public DefinitionKey? LastDeletedKey { get; private set; }

        public bool FailNextProfileSave { get; set; }

        /// <summary>What the next move is refused with; null lets it through.</summary>
        public DefinitionStoreError? NextMoveError { get; set; }

        protected override object? Invoke(
            MethodInfo? targetMethod,
            object?[]? args) => targetMethod?.Name switch
            {
                "get_Snapshot" => CurrentSnapshot,
                nameof(IDefinitionCatalog.SaveNetworkConnectionAsync) => SaveProfile(args!),
                nameof(IDefinitionCatalog.SaveApplicationNetworkSettingsAsync) =>
                    SaveSettings(args!),
                nameof(IDefinitionCatalog.SaveWorkspaceAsync) => SaveWorkspace(args!),
                nameof(IDefinitionCatalog.DeleteAsync) => Delete(args!),
                nameof(IDefinitionCatalog.SetConnectionOwnerAsync) => Move(args!),
                _ => throw new NotSupportedException(targetMethod?.Name),
            };

        private ValueTask<DefinitionStoreError?> Move(object?[] args)
        {
            if (NextMoveError is { } error)
            {
                NextMoveError = null;
                return ValueTask.FromResult<DefinitionStoreError?>(error);
            }

            var key = Assert.IsType<DefinitionKey>(args[0]);
            var owner = args[1] as WorkspaceId?;
            CurrentSnapshot = CurrentSnapshot with
            {
                NetworkConnections =
                [
                    .. CurrentSnapshot.NetworkConnections.Select(item => item.Value.Key == key
                        ? item with { Value = item.Value with { OwnerWorkspaceId = owner } }
                        : item),
                ],
            };
            return ValueTask.FromResult<DefinitionStoreError?>(null);
        }

        private ValueTask<DefinitionStoreResult<StoredDefinition<NetworkConnectionProfile>>>
            SaveProfile(object?[] args)
        {
            if (FailNextProfileSave)
            {
                FailNextProfileSave = false;
                return ValueTask.FromResult(
                    DefinitionStoreResult<StoredDefinition<NetworkConnectionProfile>>.Failure(
                        new DefinitionStoreError(
                            DefinitionStoreErrorCode.RevisionConflict,
                            "The network connection changed before it could be saved.")));
            }

            LastProfile = Assert.IsType<NetworkConnectionProfile>(args[0]);
            LastProfileRevision = args[1] as long?;
            var stored = Store(LastProfile, (LastProfileRevision ?? 0) + 1);
            CurrentSnapshot = CurrentSnapshot with
            {
                NetworkConnections =
                [
                    .. CurrentSnapshot.NetworkConnections.Where(item =>
                        item.Value.Id != LastProfile.Id),
                    stored,
                ],
            };
            return ValueTask.FromResult(
                DefinitionStoreResult<StoredDefinition<NetworkConnectionProfile>>.Success(stored));
        }

        private ValueTask<DefinitionStoreResult<StoredDefinition<ApplicationNetworkSettings>>>
            SaveSettings(object?[] args)
        {
            LastSettings = Assert.IsType<ApplicationNetworkSettings>(args[0]);
            LastSettingsRevision = Assert.IsType<long>(args[1]);
            var stored = Store(LastSettings, LastSettingsRevision.Value + 1);
            CurrentSnapshot = CurrentSnapshot with
            {
                ApplicationNetworkSettings = [stored],
            };
            return ValueTask.FromResult(
                DefinitionStoreResult<StoredDefinition<ApplicationNetworkSettings>>.Success(stored));
        }

        private ValueTask<DefinitionStoreResult<StoredDefinition<WorkspaceDefinition>>>
            SaveWorkspace(object?[] args)
        {
            LastWorkspace = Assert.IsType<WorkspaceDefinition>(args[0]);
            LastWorkspaceRevision = args[1] as long?;
            var stored = Store(LastWorkspace, (LastWorkspaceRevision ?? 0) + 1);
            CurrentSnapshot = CurrentSnapshot with
            {
                Workspaces =
                [
                    .. CurrentSnapshot.Workspaces.Where(item =>
                        item.Value.Id != LastWorkspace.Id),
                    stored,
                ],
            };
            return ValueTask.FromResult(
                DefinitionStoreResult<StoredDefinition<WorkspaceDefinition>>.Success(stored));
        }

        private ValueTask<DefinitionStoreResult<Unit>> Delete(object?[] args)
        {
            LastDeletedKey = Assert.IsType<DefinitionKey>(args[0]);
            CurrentSnapshot = CurrentSnapshot with
            {
                NetworkConnections =
                [
                    .. CurrentSnapshot.NetworkConnections.Where(item =>
                        item.Value.Key != LastDeletedKey),
                ],
            };
            return ValueTask.FromResult(DefinitionStoreResult<Unit>.Success(Unit.Value));
        }
    }
}
