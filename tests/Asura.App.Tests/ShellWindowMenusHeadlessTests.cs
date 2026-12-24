using System.Reflection;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.Application;
using Asura.Core;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

/// <summary>
/// The workspace's menus in the main window: the rail tile's context menu and
/// the network route menu in the title bar.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class ShellWindowMenusHeadlessTests
{
    private static readonly NetworkConnectionId FirstId = new("first-network");
    private static readonly NetworkConnectionId SecondId = new("second-network");

    [Fact]
    public Task Rail_tile_menu_offers_open_edit_save_and_terminate_last() => RunAsync(async () =>
    {
        using var model = CreateModel();
        var alpha = model.Workspaces[0];
        alpha.IsOpen = true;
        var view = new WorkspaceView { DataContext = model };
        object? edited = null;
        object? terminated = null;
        object? opened = null;
        view.EditWorkspaceRequested += (sender, _) => edited = (sender as Control)?.DataContext;
        view.TerminateWorkspaceRequested += (sender, _) => terminated = (sender as Control)?.DataContext;
        view.OpenWorkspaceRequested += (sender, _) => opened = (sender as Control)?.DataContext;
        var window = new Window { Width = 1000, Height = 700, Content = view, DataContext = model };
        window.Show();
        try
        {
            window.UpdateLayout();
            var tile = view.GetVisualDescendants().OfType<WorkspaceRailTile>()
                .First(candidate => ReferenceEquals(candidate.DataContext, alpha));
            var menu = Assert.IsType<ContextMenu>(tile.ContextMenu);
            var items = menu.Items.OfType<Control>().ToArray();
            Assert.Equal(
                ["Open", "Workspace Settings…", "Save Workspace Layout", "-", "Terminate Workspace…"],
                items.Select(item => item is Separator ? "-" : (string)((MenuItem)item).Header!),
                StringComparer.Ordinal);

            // Each item but Open is the Workspace menu's command, with its
            // title; the menu bar's acts on the workspace in front.
            Assert.Equal(
                [BuiltInCommands.EditWorkspace, BuiltInCommands.SaveWorkspaceLayout, BuiltInCommands.TerminateWorkspace],
                items.OfType<MenuItem>().Skip(1).Select(item => Assert.IsType<CommandId>(item.Tag)));
            var workspaceMenu = ApplicationMenuLayout.MenuBar.Single(menu => menu.Title == "Workspace");
            Assert.All(items.OfType<MenuItem>().Skip(1), item => Assert.Contains(
                workspaceMenu.Items.OfType<MenuCommandNode>(),
                node => Equals(node.Command, item.Tag) && Equals(node.Title, item.Header)));

            // Shift+F10 and the Menu key open it from the keyboard.
            var open = tile.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_Open");
            open.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.F10, RawInputModifiers.Shift, PhysicalKey.F10, null);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.True(menu.IsOpen);
            Assert.True(WorkspaceRailTile.IsContextMenuGesture(Key.Apps, Avalonia.Input.KeyModifiers.None));
            Assert.False(WorkspaceRailTile.IsContextMenuGesture(Key.F10, Avalonia.Input.KeyModifiers.None));

            // Save Workspace Layout follows whether the layout can be saved, and
            // Terminate whether the workspace can be ended.
            var save = (MenuItem)items[2];
            var terminate = (MenuItem)items[4];
            alpha.CanSaveLayout = false;
            Assert.False(save.IsEnabled);
            alpha.CanSaveLayout = true;
            Assert.True(save.IsEnabled);
            Assert.True(terminate.IsEnabled);
            alpha.IsOpen = false;
            Assert.False(terminate.IsEnabled);
            alpha.IsOpen = true;

            menu.Close();
            // Each item carries the tile's workspace to the shell.
            ((MenuItem)items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            ((MenuItem)items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            terminate.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Same(alpha, opened);
            Assert.Same(alpha, edited);
            Assert.Same(alpha, terminated);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Network_route_menu_offers_the_pending_sign_in_page() => RunAsync(async () =>
    {
        using var model = CreateModel();
        var view = new WorkspaceView { DataContext = model };
        var signIn = new Uri("https://login.tailscale.com/a/test");
        var session = new SignInPendingSession(signIn);
        var opened = new List<Uri>();
        await using var network = new WorkspaceNetworkControlViewModel(
            new WorkspaceNetworkPolicyUpdate(
                new NetworkPolicy([FirstId], FirstId, isEnabled: false, killSwitchEnabled: false),
                [Profile(FirstId, "First")]),
            session,
            new ImmediateDispatcher(),
            openSignInPage: (address, _) =>
            {
                opened.Add(address);
                return ValueTask.FromResult(true);
            });
        Assert.DoesNotContain(
            view.BuildWorkspaceNetworkMenu(network).OfType<MenuItem>(),
            item => Equals(item.Header, WorkspaceView.ReopenSignInHeader));

        var connecting = network.SelectAsync(FirstId, CancellationToken.None);
        for (var attempt = 0; attempt < 200 && !network.CanReopenSignIn; attempt++)
        {
            await Task.Delay(10);
        }

        var requested = 0;
        view.WorkspaceNetworkSignInReopenRequested += (_, _) => requested++;
        var items = view.BuildWorkspaceNetworkMenu(network);
        var reopen = Assert.IsType<MenuItem>(items[1]);
        Assert.Equal(WorkspaceView.ReopenSignInHeader, reopen.Header);
        reopen.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(1, requested);

        // The shell answers the request by reopening the pending page.
        Assert.True(await network.ReopenSignInAsync(CancellationToken.None));
        Assert.Equal(signIn, Assert.Single(opened));
        session.Release();
        await connecting;
    });

    private sealed class SignInPendingSession(Uri signIn) : IWorkspaceNetworkSession
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public WorkspaceNetworkSnapshot Snapshot { get; private set; } = WorkspaceNetworkSnapshot.Direct;

        public event EventHandler<WorkspaceNetworkSnapshot>? Changed;

        public void Release() => _release.TrySetResult();

        public async ValueTask<NetworkConnectionResult<WorkspaceNetworkSnapshot>> ApplyAsync(
            WorkspaceNetworkPolicyUpdate update,
            IProgress<NetworkConnectionProgress>? progress,
            CancellationToken cancellationToken)
        {
            progress?.Report(new NetworkConnectionProgress("Complete sign-in in your browser.", signIn));
            await _release.Task.WaitAsync(cancellationToken);
            Snapshot = new WorkspaceNetworkSnapshot(
                WorkspaceNetworkState.Connected,
                WorkspaceNetworkEgress.Attached,
                update.Policy.SelectedConnectionId);
            Changed?.Invoke(this, Snapshot);
            return NetworkConnectionResult<WorkspaceNetworkSnapshot>.Succeed(Snapshot);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public Task Network_route_menu_checks_the_connection_in_use() => RunAsync(() =>
    {
        using var model = CreateModel();
        var view = new WorkspaceView { DataContext = model };
        var network = new WorkspaceNetworkControlViewModel(
            new WorkspaceNetworkPolicyUpdate(
                new NetworkPolicy([FirstId, SecondId], SecondId, isEnabled: true, killSwitchEnabled: false),
                [Profile(FirstId, "First"), Profile(SecondId, "Second")]),
            session: null,
            new ImmediateDispatcher());
        WorkspaceNetworkConnectionOptionViewModel? chosen = null;
        view.WorkspaceNetworkConnectionSelected += (_, option) => chosen = option;

        var items = view.BuildWorkspaceNetworkMenu(network);

        var routes = items.OfType<MenuItem>()
            .Where(item => item.DataContext is WorkspaceNetworkConnectionOptionViewModel)
            .ToArray();
        Assert.Equal(["First", "Second"], routes.Select(item => (string)item.Header!), StringComparer.Ordinal);
        Assert.All(routes, item => Assert.Equal(MenuItemToggleType.Radio, item.ToggleType));
        Assert.False(routes[0].IsChecked);
        Assert.True(routes[1].IsChecked);

        // No buttons and no checkmark drawn by hand.
        Assert.All(items, item => Assert.True(item is MenuItem or Separator));
        Assert.Equal(WorkspaceView.NetworkSettingsHeader, ((MenuItem)items[^1]).Header);
        Assert.False(((MenuItem)items[0]).IsEnabled);

        routes[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Same(network.Connections[0], chosen);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Network_route_menu_draws_its_items_when_it_opens() => RunAsync(async () =>
    {
        using var model = CreateModel();
        var view = new WorkspaceView { DataContext = model };
        var window = new Window { Width = 1000, Height = 700, Content = view, DataContext = model };
        window.Show();
        try
        {
            var network = new WorkspaceNetworkControlViewModel(
                new WorkspaceNetworkPolicyUpdate(
                    new NetworkPolicy([FirstId, SecondId], SecondId, isEnabled: true, killSwitchEnabled: false),
                    [Profile(FirstId, "First"), Profile(SecondId, "Second")]),
                session: null,
                new ImmediateDispatcher());
            var button = view.FindControl<Button>("WorkspaceNetworkButton")!;
            button.Tag = network;
            button.IsVisible = true;
            window.UpdateLayout();

            // Filled as it opens, and drawn: a menu filled after its presenter
            // was made opened as an empty hairline.
            var flyout = Assert.IsType<DynamicMenuFlyout>(button.Flyout);
            flyout.ShowAt(button);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var presenter = Assert.IsType<MenuFlyoutPresenter>(flyout.Popup.Child);
            Assert.Equal(view.BuildWorkspaceNetworkMenu(network).Count, presenter.ItemCount);
            Assert.Contains(
                presenter.GetRealizedContainers().OfType<MenuItem>(),
                item => Equals(item.Header, "Second") && item.IsChecked);
            flyout.Hide();
        }
        finally { window.Close(); }
    });

    private static NetworkConnectionProfile Profile(NetworkConnectionId id, string name) =>
        new(
            id,
            NetworkConnectionProfile.CurrentSchemaVersion,
            name,
            new NetworkConnectionConfiguration.Proxy(NetworkProxyProtocol.Socks5, "proxy.example.test", 1080));

    [Fact]
    public Task Credential_drawer_adds_searches_and_removes_without_opening_a_password() => RunAsync(() =>
    {
        using var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var registrations = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(registrations,
            DispatchProxy.Create<ICredentialFieldReader, MainWindowTabReorderTests.EmptyDependency>(), passwords: passwords);
        using var model = CreateModel(stores);
        model.ShowWorkspace();
        var view = new WorkspaceView { DataContext = model };
        var window = new Window { Width = 640, Height = 480, Content = view, DataContext = model };
        window.Show();
        try
        {
            window.UpdateLayout();
            var key = view.FindControl<Button>("WorkspaceCredentialsButton")!;
            var drawer = view.FindControl<CredentialDrawer>("CredentialsDrawer")!;
            static void Click(Button button)
            {
                Assert.True(button.IsEffectivelyEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
            }

            Click(key);
            Assert.True(drawer.IsVisible);
            var more = drawer.FindControl<Button>("More")!;
            more.Flyout!.ShowAt(more);
            Assert.DoesNotContain(((MenuFlyout)more.Flyout).Items.OfType<MenuItem>(), item =>
                string.Equals(item.Header as string, Core.Vocabulary.WorkspacesText.CredentialManualAsk, StringComparison.Ordinal));
            more.Flyout.Hide();
            Click(drawer.FindControl<Button>("Add")!);
            Assert.Equal(1, drawer.FindControl<ComboBox>("Scope")!.SelectedIndex);
            var password = drawer.FindControl<TextBox>("NewPassword")!;
            drawer.FindControl<TextBox>("LabelInput")!.Text = "Demo";
            drawer.FindControl<TextBox>("Address")!.Text = "https://example.invalid/token?fixture";
            password.Text = "synthetic";
            Click(drawer.FindControl<Button>("Save")!);
            Assert.True(string.IsNullOrEmpty(password.Text));
            var list = drawer.FindControl<ListBox>("Entries")!;
            var row = Assert.IsType<CredentialRow>(Assert.Single(list.Items));
            Assert.Equal("https://example.invalid", row.Entry.Registration.Destination.Authority);
            Assert.Equal(1, passwords.Creates);
            Assert.Equal(0, passwords.ResolveCount);
            var search = drawer.FindControl<TextBox>("Search")!;
            search.Text = "absent";
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(list.Items);
            search.Text = "demo";
            Dispatcher.UIThread.RunJobs();
            Assert.Single(list.Items);
            search.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.False(drawer.FindControl<Button>("Use")!.IsVisible);
            var remove = drawer.FindControl<Button>("Remove")!;
            Assert.True(remove.IsEffectivelyVisible);
            Click(remove);
            Assert.Equal(0, passwords.Deletes);
            Assert.False(remove.IsEffectivelyVisible);
            Assert.Contains("Demo", drawer.FindControl<TextBlock>("ConfirmText")!.Text, StringComparison.Ordinal);
            Click(drawer.FindControl<Button>("ConfirmCancel")!);
            Assert.True(remove.IsEffectivelyVisible);
            Assert.Equal(0, passwords.Deletes);
            Click(remove);
            Assert.Equal(0, passwords.Deletes);
            Click(drawer.FindControl<Button>("ConfirmAction")!);
            Assert.Equal(1, passwords.Deletes);
            Assert.Equal(0, passwords.ResolveCount);
            Assert.Empty(list.Items);
            Click(drawer.FindControl<Button>("Add")!);
            password.Text = "discard";
            model.ShowOverlay(ShellOverlay.CommandPalette);
            Assert.False(drawer.IsVisible);
            Assert.True(string.IsNullOrEmpty(password.Text));
            return Task.CompletedTask;
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Credential_drawer_enrolls_a_store_and_edits_a_login_without_reading_its_secrets() => RunAsync(() =>
    {
        var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(),
            DispatchProxy.Create<ICredentialFieldReader, MainWindowTabReorderTests.EmptyDependency>(), passwords: passwords);
        using var model = CreateModel(stores);
        model.ShowWorkspace();
        var view = new WorkspaceView { DataContext = model };
        var window = new Window { Width = 1200, Height = 860, Content = view, DataContext = model };
        window.Show();
        try
        {
            window.UpdateLayout();
            var key = view.FindControl<Button>("WorkspaceCredentialsButton")!;
            var drawer = view.FindControl<CredentialDrawer>("CredentialsDrawer")!;
            void Click(string name)
            {
                var button = string.Equals(name, "WorkspaceCredentialsButton", StringComparison.Ordinal) ? key : drawer.FindControl<Button>(name)!;
                Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            TextBox Input(string name) => drawer.FindControl<TextBox>(name)!;
            Click("WorkspaceCredentialsButton");
            var provider = drawer.FindControl<ComboBox>("Provider")!;
            Assert.False(provider.IsAttachedToVisualTree() && provider.IsEffectivelyVisible);
            Assert.False(drawer.FindControl<StackPanel>("StoreEditor")!.IsVisible);
            Click("AddStore");
            // Nothing is chosen for the person, not even Asura's own logins.
            Assert.False(provider.IsEffectivelyVisible);
            Assert.False(Input("StoreName").IsEffectivelyVisible);
            Assert.False(drawer.FindControl<Button>("SaveStore")!.IsEffectivelyVisible);
            var managers = drawer.FindControl<ItemsControl>("Managers")!;
            Assert.Equal(5, managers.ItemCount);
            managers.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext is CredentialManagerChoice { Index: 0 })
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            // The choice was made in the list. The form names it in its title and doesn't ask again.
            Assert.False(provider.IsEffectivelyVisible);
            Assert.Equal(0, provider.SelectedIndex);
            Assert.Equal(Core.PlatformTerms.SecretStore, drawer.FindControl<TextBlock>("Breadcrumb")!.Text);
            Assert.False(string.IsNullOrEmpty(Input("StoreName").Text));
            Input("StoreName").Text = "Personal";
            Click("SaveStore");
            var list = drawer.FindControl<ListBox>("StoreList")!;
            Assert.Equal("Personal", Assert.IsType<CredentialStoreRow>(Assert.Single(list.Items)).Name);
            Click("StoreAdd");
            Assert.False(drawer.FindControl<ComboBox>("Provider")!.IsEffectivelyVisible);
            Assert.Single(drawer.FindControl<ComboBox>("LoginStore")!.Items);
            Input("LabelInput").Text = "Account";
            Input("Username").Text = "alice";
            Input("Address").Text = "https://accounts.example.test/sign-in";
            Input("Notes").Text = "Work login";
            Input("NewPassword").Text = "synthetic";
            Input("SetupKey").Text = "JBSWY3DPEHPK3PXP";
            Click("Save");
            Assert.Equal(2, passwords.Creates);
            Assert.True(string.IsNullOrEmpty(Input("SetupKey").Text));
            Assert.True(string.IsNullOrEmpty(Input("NewPassword").Text));
            var entries = drawer.FindControl<ListBox>("Entries")!;
            var login = Assert.IsType<CredentialRow>(Assert.Single(entries.Items)).Entry;
            Assert.True(login.Registration.HasOneTimeCode);
            Assert.Equal("Work login", login.Registration.Notes);
            Assert.Equal("alice", login.Registration.Username);
            Click("Favorite");
            Click("Edit");
            Assert.True(string.IsNullOrEmpty(Input("NewPassword").Text));
            Input("Username").Text = "bob";
            Click("Save");
            var updated = Assert.IsType<CredentialRow>(Assert.Single(entries.Items)).Entry;
            Assert.True(updated.Registration.Favorite);
            Assert.Equal("bob", updated.Registration.Username);
            Assert.Equal(login.Id, updated.Id);
            Assert.Equal(0, passwords.ResolveCount);
            Assert.Equal(2, passwords.Creates);

            Click("AllEntries");
            Assert.True(drawer.FindControl<StackPanel>("Usage")!.IsEffectivelyVisible);
            Assert.False(drawer.FindControl<Button>("Use")!.IsVisible);
            Assert.Equal("bob", drawer.FindControl<TextBlock>("Account")!.Text);
            Assert.Equal("https://accounts.example.test", drawer.FindControl<TextBlock>("Site")!.Text);
            Assert.Same(entries.SelectedItem, Assert.Single(entries.Items));
            Click("Favorites");
            Assert.Same(entries.SelectedItem, Assert.Single(entries.Items));
            Click("InUse");
            Assert.Same(entries.SelectedItem, Assert.Single(entries.Items));
            Input("Search").Text = "absent";
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(entries.Items);
            Assert.False(drawer.FindControl<StackPanel>("Review")!.IsVisible);
            Input("Search").Text = "bob";
            Dispatcher.UIThread.RunJobs();
            Assert.Same(entries.SelectedItem, Assert.Single(entries.Items));
            Click("LockSource");
            Assert.Empty(entries.Items);
            Assert.True(Assert.IsType<CredentialStoreRow>(Assert.Single(list.Items)).Locked);
            Assert.True(string.IsNullOrEmpty(drawer.FindControl<TextBlock>("Account")!.Text));
            Click("UnlockSource");
            Assert.Same(entries.SelectedItem, Assert.Single(entries.Items));
            Assert.Equal(0, passwords.ResolveCount);
            Click("LockAll");
            Assert.True(stores.IsLocked);
            Assert.False(drawer.IsVisible);
            Assert.Empty(entries.Items);
            Assert.True(string.IsNullOrEmpty(Input("Username").Text));
            Click("WorkspaceCredentialsButton");
            Assert.Empty(entries.Items);
            Click("UnlockStores");
            Assert.Single(entries.Items);
            return Task.CompletedTask;
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Credential_drawer_signs_in_finds_and_links_without_pasting_a_vault_url(bool upgrade) => RunAsync(async () =>
    {
        var reader = new LinkedProvider();
        var passwords = new DatabaseRecoveryStateTests.TestVault();
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), reader, passwords: passwords);
        if (upgrade)
        {
            Assert.NotNull(await stores.AddStoreAsync(null, true, "Personal", CredentialFieldProvider.Bitwarden,
                string.Empty, CancellationToken.None));
        }

        using var model = CreateModel(stores);
        model.ShowWorkspace();
        var view = new WorkspaceView { DataContext = model };
        var window = new Window { Width = 1290, Height = 860, Content = view, DataContext = model };
        window.Show();
        try
        {
            window.UpdateLayout();
            var drawer = view.FindControl<CredentialDrawer>("CredentialsDrawer")!;
            void Click(string name)
            {
                var button = view.FindControl<Button>(name) ?? drawer.FindControl<Button>(name)!;
                Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

            TextBox Input(string name) => drawer.FindControl<TextBox>(name)!;
            Click("WorkspaceCredentialsButton");
            if (upgrade)
            {
                Click("Manage");
                drawer.FindControl<ListBox>("StoreList")!.SelectedIndex = 0;
                Click("StoreAdd");
            }
            else
            {
                Click("AddStore");
                drawer.FindControl<ComboBox>("Provider")!.SelectedIndex = 3;
                drawer.FindControl<ComboBox>("StoreScope")!.SelectedIndex = 1;
                Input("StoreName").Text = "Personal";
            }

            Assert.True(Input("LoginEmail").IsEffectivelyVisible);
            Input("LoginEmail").Text = "person@example.test";
            Input("Master").Text = "synthetic-passphrase";
            Click("SaveStore");
            Assert.True(Input("Verification").IsEffectivelyVisible);
            Assert.DoesNotContain((await stores.ListStoresAsync(null, CancellationToken.None))!, store => store.Source.Length > 0);
            Assert.False(Input("Master").IsEffectivelyVisible);
            Assert.False(Input("LoginEmail").IsEffectivelyEnabled);
            Assert.False(drawer.FindControl<StackPanel>("EnrollmentFields")!.IsEffectivelyVisible);
            Assert.False(drawer.FindControl<TextBlock>("Status")!.IsEffectivelyVisible);
            Assert.True(drawer.FindControl<TextBlock>("VerificationHint")!.IsEffectivelyVisible);
            Input("Verification").Text = "12";
            Click("SaveStore");
            Assert.False(reader.Resumed.Task.IsCompleted);
            Input("Verification").Text = "123456";
            Click("SaveStore");
            await reader.Resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var library = drawer.FindControl<ListBox>("Entries")!;
            for (var i = 0; i < 100 && library.ItemCount != 2; i++)
            {
                await Task.Delay(10);
            }
            window.UpdateLayout();
            Assert.True(string.IsNullOrEmpty(Input("Master").Text));
            Assert.True(string.IsNullOrEmpty(Input("Verification").Text));
            Assert.Equal(2, library.ItemCount);
            Assert.Equal(2, Assert.IsType<CredentialStoreRow>(Assert.Single(drawer.FindControl<ListBox>("StoreList")!.Items)).VisibleCount);
            Assert.True(drawer.FindControl<Button>("LinkVaultLogin")!.IsEffectivelyVisible);
            Assert.True(drawer.FindControl<Border>("OtpStatusRow")!.IsEffectivelyVisible);
            Assert.False(drawer.FindControl<Button>("Remove")!.IsEffectivelyVisible);
            Assert.Empty((await stores.ListAsync(null, CancellationToken.None))!);
            Input("Search").Text = "second.example.test";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Second", Assert.IsType<VaultLoginRow>(Assert.Single(library.Items)).Login.Label);
            Input("Search").Clear();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, library.ItemCount);
            Click("AllEntries");
            Assert.Equal(2, library.ItemCount);
            drawer.FindControl<ListBox>("StoreList")!.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Click("VaultFind");
            Assert.True(Input("DirectoryQuery").IsEffectivelyVisible);
            Assert.False(Input("DirectoryPassword").IsEffectivelyVisible);
            Input("DirectoryQuery").Text = "Demo";
            Click("FindItems");
            var matches = drawer.FindControl<ListBox>("Matches")!;
            Assert.Single(matches.Items);
            matches.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.True(matches.IsEffectivelyVisible, "Walking the results must not open one.");
            window.UpdateLayout();
            Assert.True(matches.ContainerFromIndex(0)!.Focus());
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal("Demo", Input("LabelInput").Text);
            Assert.Equal("alice", Input("Username").Text);
            Assert.Equal("https://demo.example.test", Input("Address").Text);
            Assert.False(Input("ItemInput").IsEffectivelyVisible);
            Assert.False(Input("NewPassword").IsEffectivelyVisible);
            Click("Save");
            var saved = Assert.Single((await stores.ListAsync(null, CancellationToken.None))!);
            var source = Assert.Single((await stores.ListStoresAsync(null, CancellationToken.None))!);
            Assert.Equal(source.Id, saved.Registration.StoreId);
            Assert.Equal(LinkedProvider.Source, saved.Registration.Source);
            Assert.Equal(LinkedProvider.Entry, saved.Registration.Entry);
            Assert.Equal(0, passwords.Creates);
            Assert.Equal(0, passwords.ResolveCount);
            Assert.True(reader.SessionDisposed);
            Assert.Equal(2, library.ItemCount);
            Assert.Single(library.Items.OfType<CredentialRow>());
            Assert.Single(library.Items.OfType<VaultLoginRow>());
            drawer.Dismiss();
            Assert.Empty(library.Items);
            Click("WorkspaceCredentialsButton");
            Click("Manage");
            drawer.FindControl<ListBox>("StoreList")!.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.True(Input("VaultPassword").IsEffectivelyVisible);
            Assert.Empty(library.Items.OfType<VaultLoginRow>());
            Input("VaultPassword").Text = "fixture";
            Click("BrowseVault");
            Assert.True(string.IsNullOrEmpty(Input("VaultPassword").Text));
            Assert.Equal(2, library.ItemCount);
            library.SelectedIndex = 1;
            Click("LockSource");
            Assert.Empty(library.Items);
            drawer.Dismiss();
            Assert.False(drawer.IsVisible);
            Assert.Empty(matches.Items);
            Assert.True(string.IsNullOrEmpty(Input("LoginEmail").Text));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Bitwarden_quick_unlock_clears_PINs_and_supports_password_fallback_in_the_drawer() => RunAsync(async () =>
    {
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new LinkedProvider());
        var store = await stores.AddStoreAsync(null, true, "Work", CredentialFieldProvider.Bitwarden, LinkedProvider.Source, CancellationToken.None);
        Assert.NotNull(store);
        using var model = CreateModel(stores);
        model.ShowWorkspace();
        var view = new WorkspaceView { DataContext = model };
        var window = new Window { Width = 1290, Height = 860, Content = view, DataContext = model };
        window.Show();
        try
        {
            window.UpdateLayout();
            var drawer = view.FindControl<CredentialDrawer>("CredentialsDrawer")!;
            var options = drawer.FindControl<BitwardenUnlockOptions>("VaultQuick")!;
            var pin = options.FindControl<TextBox>("Pin")!;
            var repeat = options.FindControl<TextBox>("Repeat")!;
            var master = drawer.FindControl<TextBox>("VaultPassword")!;
            var list = drawer.FindControl<ListBox>("Entries")!;
            void Click(string name)
            {
                var button = view.FindControl<Button>(name) ?? drawer.FindControl<Button>(name) ?? options.FindControl<Button>(name)!;
                Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            async Task UnlockAsync()
            {
                Click("BrowseVault");
                for (var i = 0; i < 500 && !list.IsEffectivelyEnabled; i++)
                {
                    await Task.Delay(10);
                }
                window.UpdateLayout();
                Assert.True(list.IsEffectivelyEnabled);
            }

            Click("WorkspaceCredentialsButton");
            Click("Manage");
            Assert.True(master.IsEffectivelyVisible);
            var method = options.FindControl<ComboBox>("Method")!;
            Assert.Equal(0, method.SelectedIndex);
            Assert.Collection(method.Items,
                item => Assert.Equal(Core.Vocabulary.CommonText.Off, item?.ToString()),
                item => Assert.Equal(Core.Vocabulary.WorkspacesText.CredentialPin, item?.ToString()),
                item => Assert.Equal(Core.Vocabulary.WorkspacesText.CredentialKeepUnlocked, item?.ToString()));
            method.SelectedIndex = 1;
            master.Text = "synthetic";
            pin.Text = "109287";
            repeat.Text = "123456";
            await UnlockAsync();
            Assert.Empty(list.Items);
            Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
            repeat.Text = pin.Text;
            await UnlockAsync();
            Assert.Equal(2, list.ItemCount);
            Assert.Equal(QuickUnlockMethod.Pin, stores.QuickMethod(null, store));
            Assert.True(string.IsNullOrEmpty(pin.Text) && string.IsNullOrEmpty(repeat.Text) && string.IsNullOrEmpty(master.Text));
            Click("ViewerClose");
            Click("WorkspaceCredentialsButton");
            Click("Manage");
            Assert.True(pin.IsEffectivelyVisible);
            Assert.False(master.IsEffectivelyVisible);
            Assert.False(repeat.IsEffectivelyVisible);
            pin.Text = "123456";
            await UnlockAsync();
            Assert.Empty(list.Items);
            Assert.True(string.IsNullOrEmpty(pin.Text));
            pin.Text = "109287";
            await UnlockAsync();
            Assert.Equal(2, list.ItemCount);
            Click("ViewerClose");
            Click("WorkspaceCredentialsButton");
            Click("Manage");
            Click("VaultFallback");
            Assert.True(master.IsEffectivelyVisible);
            // The PIN ends here, and not only once a master password was accepted.
            Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
            Assert.False(pin.IsEffectivelyVisible);
            Assert.False(drawer.FindControl<Button>("VaultFallback")!.IsEffectivelyVisible);
            // Quick unlock never starts again without a choice.
            Assert.Equal(0, method.SelectedIndex);
            Assert.True(options.FindControl<TextBlock>("Hint")!.IsEffectivelyVisible);
            master.Text = "synthetic";
            await UnlockAsync();
            Assert.Equal(2, list.ItemCount);
            Assert.Equal(QuickUnlockMethod.Off, stores.QuickMethod(null, store));
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(QuickUnlockMethod.KeepUnlocked, false)]
    [InlineData(QuickUnlockMethod.Biometric, false)]
    [InlineData(QuickUnlockMethod.Biometric, true)]
    public Task Use_Master_Password_ends_temporary_access_and_keeps_only_a_lasting_Touch_ID(QuickUnlockMethod method, bool lasting) => RunAsync(async () =>
    {
        var sensor = new Sensor(lasting);
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new LinkedProvider(), sensor);
        var store = await EnrollAsync(stores, method);
        var (options, password, field) = (new BitwardenUnlockOptions(), new TextBox(), new LabeledField());
        options.Configure(stores, null, store, password, field);
        Assert.Equal(method, options.Active);
        Assert.False(password.IsVisible);

        options.Switch();
        Assert.True(password.IsVisible);
        Assert.Equal(lasting ? method : QuickUnlockMethod.Off, stores.QuickMethod(null, store));
        Assert.Equal(lasting, options.CanSwitch);
        // A new 15 minutes takes a new choice.
        Assert.Equal(lasting ? method : QuickUnlockMethod.Off, options.Selection);
        options.Switch();
        Assert.Equal(lasting ? method : QuickUnlockMethod.Off, options.Active);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_missing_sensor_ends_temporary_access_and_keeps_only_a_lasting_Touch_ID(bool lasting) => RunAsync(async () =>
    {
        var sensor = new Sensor(lasting);
        using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), new LinkedProvider(), sensor);
        var store = await EnrollAsync(stores, QuickUnlockMethod.Biometric);
        sensor.IsAvailable = false;
        var (options, password) = (new BitwardenUnlockOptions(), new TextBox());
        options.Configure(stores, null, store, password, new LabeledField());
        Assert.True(password.IsVisible);
        Assert.False(options.CanSwitch);
        Assert.Equal(QuickUnlockMethod.Off, options.Active);
        Assert.Equal(QuickUnlockMethod.Off, options.Selection);
        Assert.Equal(lasting ? QuickUnlockMethod.Biometric : QuickUnlockMethod.Off, stores.QuickMethod(null, store));
    });

    private static async Task<CredentialStore> EnrollAsync(WorkspaceCredentials stores, QuickUnlockMethod method)
    {
        var store = await stores.AddStoreAsync(null, true, "Work", CredentialFieldProvider.Bitwarden, LinkedProvider.Source, CancellationToken.None);
        Assert.NotNull(store);
        using var master = SecretMaterial.CopyFrom("synthetic"u8);
        using var proof = await stores.DiscoverAsync(null, store, new(CredentialFieldProvider.Bitwarden, LinkedProvider.Source, string.Empty) { Browse = true },
            master, null, null, CancellationToken.None);
        Assert.True(await stores.EnableQuickUnlockAsync(null, store, proof, method, null, CancellationToken.None));
        Assert.Equal(method, stores.QuickMethod(null, store));
        return store;
    }

    private sealed class Sensor(bool lasting) : IBiometricAuthenticator, IBiometricSessionProtector
    {
        public bool IsAvailable { get; set; } = true;
        public bool CanProtectSessions => lasting;
        public string MethodName => "Touch ID";
        public byte[] Seal(SecretMaterial session, string binding) => [1];
        public Task<bool> AuthenticateAsync(string reason, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IBiometricApproval?> RequestApprovalAsync(string reason, CancellationToken token) => throw new NotSupportedException();
    }

    private sealed class LinkedProvider : ICredentialDirectory, ICredentialFieldReader
    {
        public const string Source = "https://vault.bitwarden.com/11111111-1111-4111-8111-111111111111";
        public const string Entry = "22222222-2222-4222-8222-222222222222";
        public TaskCompletionSource Resumed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private SecretMaterial? _issued;
        public bool SessionDisposed => _issued?.IsDisposed == true;
        public bool IsInstalled(CredentialFieldProvider provider) => provider == CredentialFieldProvider.Bitwarden;
        public bool IsAvailable(CredentialFieldProvider provider) => IsInstalled(provider);
        public bool CanRead(CredentialFieldRequest request) => request.Source is Source && request.Entry is Entry or "33333333-3333-4333-8333-333333333333";
        public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) => throw new NotSupportedException();

        public async Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code,
            SecretMaterial? session, CancellationToken token)
        {
            if (search.Source is BitwardenAccount.UnitedStates && unlock is not null && search.Email is "person@example.test")
            {
                Assert.NotNull(search.RequestCode);
                using var response = await search.RequestCode(token);
                Assert.Equal(6, response?.Length);
                Resumed.TrySetResult();
                _issued = SecretMaterial.CopyFrom("temporary"u8);
                return new(CredentialDiscoveryStatus.Success, [], Source, _issued);
            }

            if (search.Source is Source && search.Browse && (session is { IsDisposed: false } || unlock is { IsDisposed: false }))
            {
                Assert.Empty(search.Query);
                return new(CredentialDiscoveryStatus.Success,
                    [new(Entry, "Demo", "alice", "https://demo.example.test") { HasCode = true },
                     new("33333333-3333-4333-8333-333333333333", "Second", "bob", "https://second.example.test")],
                     Source, SecretMaterial.CopyFrom("temporary"u8));
            }

            if (search.Source is Source && session is { IsDisposed: false } && search.Query is "Demo")
            {
                return new(CredentialDiscoveryStatus.Success,
                    [new(Entry, "Demo", "alice", "https://demo.example.test")], Source);
            }
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock,
            CancellationToken cancellationToken) => throw new InvalidOperationException("Linking must not request a field.");
    }

    private static MainWindowViewModel CreateModel(WorkspaceCredentials? credentials = null) =>
        new(
            DispatchProxy.Create<ISessionHostClient, MainWindowTabReorderTests.EmptyDependency>(),
            DispatchProxy.Create<IDefinitionCatalog, WorkspaceOrderHeadlessTests.OrderCatalog>(),
            DispatchProxy.Create<IConnectionRuntime, MainWindowTabReorderTests.EmptyDependency>(),
            DispatchProxy.Create<ISecretVault, MainWindowTabReorderTests.EmptyDependency>(),
            DispatchProxy.Create<IFilePanelClient, MainWindowTabReorderTests.EmptyDependency>(),
            DispatchProxy.Create<IFileTransferQueueClient, MainWindowTabReorderTests.EmptyDependency>(),
            new TerminalStartupCommandDispatcher(
                DispatchProxy.Create<IAuditStore, MainWindowTabReorderTests.EmptyDependency>(),
                TimeProvider.System), workspaceCredentials: credentials);

    private static async Task RunAsync(Func<Task> action)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var session = HeadlessSessions.StartNew(typeof(SqlEditorHeadlessApplication));
        try
        {
            Assert.True(await session.Dispatch(async () => { await action(); return true; }, timeout.Token));
        }
        finally { await session.DisposeAsync(); }
    }

    private sealed class ImmediateDispatcher : IUiThreadDispatcher
    {
        public Task InvokeAsync(Action action, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            action();
            return Task.CompletedTask;
        }
    }
}
