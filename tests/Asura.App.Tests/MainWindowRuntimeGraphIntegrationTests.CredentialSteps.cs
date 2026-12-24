using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.App.Views.RuntimePanels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Fact]
    public Task Escape_undoes_one_step_at_a_time_and_asks_before_it_discards() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        Assert.True(drawer.View.IsKeyboardFocusWithin, "The first opening must take focus, or its keys do nothing.");
        drawer.Click("PickerAdd");
        Assert.True(drawer.Input("LabelInput").IsFocused);
        drawer.Input("LabelInput").Text = "Typed title";
        drawer.Input("NewPassword").Text = "synthetic";
        drawer.Press(Key.Escape);
        Assert.True(drawer.Shows("Confirmation"));
        Assert.Equal(WorkspacesText.CredentialDiscardQuestion, drawer.Text("ConfirmText"));

        drawer.Press(Key.Escape);
        Assert.False(drawer.Shows("Confirmation"));
        Assert.True(drawer.Shows("Editor"));
        Assert.Equal("Typed title", drawer.Input("LabelInput").Text);
        Assert.Equal("synthetic", drawer.Input("NewPassword").Text);

        drawer.Press(Key.Escape);
        drawer.Click("ConfirmCancel");
        Assert.True(drawer.Shows("Editor"));
        drawer.Press(Key.Escape);
        drawer.Click("ConfirmAction");
        Assert.False(drawer.Shows("Editor"));
        drawer.AssertNoSecrets();

        // A form nobody typed in closes without a question.
        drawer.Click("PickerAdd");
        drawer.Press(Key.Escape);
        Assert.False(drawer.Shows("Editor"));
        Assert.True(drawer.View.IsVisible);

        drawer.Click("Manage");
        drawer.Input("Search").Text = "absent";
        drawer.Press(Key.Escape);
        Assert.True(string.IsNullOrEmpty(drawer.Input("Search").Text));
        Assert.False(drawer.Shows("Manage"));
        drawer.Press(Key.Escape);
        Assert.True(drawer.Shows("Manage"));
        drawer.Press(Key.Escape);
        Assert.False(drawer.View.IsVisible);
        Assert.True(drawer.Key.IsFocused);
    });

    [Fact]
    public Task Escape_cancels_a_delete_and_leaves_an_open_list_to_close_itself() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        drawer.Click("Manage");
        drawer.Click("Remove");
        Assert.Equal(WorkspacesText.CredentialDeleteQuestion("Test", PlatformTerms.SecretStore), drawer.Text("ConfirmText"));
        Assert.True(drawer.Find<Button>("ConfirmCancel").IsFocused);
        drawer.Press(Key.Escape);
        Assert.False(drawer.Shows("Confirmation"));
        Assert.True(drawer.Shows("Remove"));
        Assert.Equal(0, drawer.Passwords.Deletes);

        drawer.Click("SidebarAddStore");
        Assert.True(drawer.Shows("Chooser"));
        drawer.Find<ComboBox>("Provider").SelectedIndex = 3;
        drawer.Window.UpdateLayout();
        var scope = drawer.Find<ComboBox>("StoreScope");
        scope.Focus();
        scope.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();
        drawer.Press(Key.Escape);
        Assert.False(scope.IsDropDownOpen);
        Assert.True(drawer.Shows("StoreEditor"));
        drawer.Press(Key.Escape);
        Assert.True(drawer.Shows("Chooser"));
        Assert.False(drawer.Shows("EnrollmentFields"));
        drawer.Press(Key.Escape);
        Assert.False(drawer.Shows("StoreEditor"));
        Assert.True(drawer.View.IsVisible);
    });

    [Fact]
    public Task A_held_Return_opens_a_login_but_never_approves_it() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        var entries = drawer.Find<ListBox>("Entries");
        Assert.True(entries.ContainerFromIndex(0)!.Focus());
        drawer.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        drawer.Window.UpdateLayout();
        Assert.True(drawer.Shows("Use"));
        Assert.True(drawer.Find<Button>("Use").Focus());
        drawer.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        drawer.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(drawer.Renderer.Filled);
        Assert.Equal(0, drawer.Passwords.ResolveCount);

        drawer.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.False(drawer.View.IsVisible);
    });

    [Fact]
    public Task Return_in_a_field_submits_and_names_what_is_missing() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        drawer.Click("PickerAdd");
        drawer.Input("LabelInput").Text = string.Empty;
        drawer.Input("NewPassword").Text = "synthetic";
        drawer.Input("NewPassword").Focus();
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.Equal(WorkspacesText.CredentialNeedTitle, drawer.Find<Asura.App.Controls.LabeledField>("LabelInputRow").Error);
        Assert.True(drawer.Input("LabelInput").IsFocused);
        Assert.Equal("synthetic", drawer.Input("NewPassword").Text);

        drawer.Input("LabelInput").Text = "Second";
        Assert.Null(drawer.Find<Asura.App.Controls.LabeledField>("LabelInputRow").Error);
        drawer.Find<Expander>("CodeOptions").IsExpanded = true;
        drawer.Input("SetupKey").Text = "not a key!";
        drawer.Click("Save");
        await drawer.IdleAsync();
        Assert.Equal(WorkspacesText.CredentialNeedKey, drawer.Find<Asura.App.Controls.LabeledField>("SetupKeyRow").Error);
        Assert.Equal("synthetic", drawer.Input("NewPassword").Text);
        Assert.Equal(1, drawer.Passwords.Creates);

        drawer.Input("SetupKey").Text = "JBSWY3DPEHPK3PXP";
        drawer.Input("NewPassword").Focus();
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.False(drawer.Shows("Editor"));
        Assert.Equal(3, drawer.Passwords.Creates);
        drawer.AssertNoSecrets();
    });

    [Fact]
    public Task The_drawer_warns_before_it_closes_and_wipes_every_secret() => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        await drawer.OpenAsync();
        drawer.Click("PickerAdd");
        drawer.Input("NewPassword").Text = "synthetic";
        drawer.Input("SetupKey").Text = "JBSWY3DPEHPK3PXP";
        clock.Advance(TimeSpan.FromSeconds(149));
        drawer.View.CheckIdle();
        Assert.False(drawer.Shows("IdleRow"));
        clock.Advance(TimeSpan.FromSeconds(1));
        drawer.View.CheckIdle();
        Assert.True(drawer.Shows("IdleRow"));
        drawer.Click("IdleStay");
        Assert.False(drawer.Shows("IdleRow"));
        clock.Advance(TimeSpan.FromSeconds(179));
        drawer.View.CheckIdle();
        Assert.True(drawer.View.IsVisible);
        clock.Advance(TimeSpan.FromSeconds(1));
        drawer.View.CheckIdle();
        Assert.False(drawer.View.IsVisible);
        drawer.AssertNoSecrets();
    });

    [Fact]
    public Task A_login_with_a_code_stays_open_for_its_own_approval_after_the_password() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        drawer.OpenFirst();
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.Equal(CredentialFieldKind.Password, drawer.Renderer.PreparedKind);
        Assert.Equal(1, drawer.Passwords.ResolveCount);
        Assert.True(drawer.View.IsVisible);
        Assert.Equal(WorkspacesText.CredentialFillCode, drawer.Find<Button>("Use").Content);
        Assert.Equal(WorkspacesText.CredentialCodeNext, drawer.Text("ReviewStatus"));
    }, code: true);

    [Fact]
    public Task A_second_Return_or_press_after_the_password_never_approves_the_code() => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        drawer.Renderer.Actions = new(Password: true, Username: true, OneTimeCode: true);
        await drawer.OpenAsync();
        drawer.OpenFirst();
        Assert.True(drawer.Find<Button>("Use").Focus());
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.Equal([CredentialFieldKind.Password], drawer.Renderer.Fills);
        Assert.Equal(WorkspacesText.CredentialFillCode, drawer.Find<Button>("Use").Content);
        Assert.False(drawer.Find<Button>("Use").IsFocused);

        // The renderer fails the test when it is filled again before it shows its next step.
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.True(drawer.View.IsVisible);
        Assert.Equal([CredentialFieldKind.Password], drawer.Renderer.Fills);
        Assert.Equal(1, drawer.Passwords.ResolveCount);
    }, code: true);

    [Fact]
    public Task A_double_click_on_Fill_approves_only_the_password() => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        drawer.Renderer.Actions = new(Password: true, Username: true, OneTimeCode: true);
        await drawer.OpenAsync();
        drawer.OpenFirst();
        // One place, as a double-click is. The button's right edge stays put when its label changes.
        var use = drawer.Find<Button>("Use");
        var point = use.TranslatePoint(new(use.Bounds.Width - 20, use.Bounds.Height / 2), drawer.Window)!.Value;
        async Task PressUseAsync()
        {
            Assert.True(new Rect(use.Bounds.Size).Contains(drawer.Window.TranslatePoint(point, use)!.Value));
            drawer.Window.MouseDown(point, MouseButton.Left);
            drawer.Window.MouseUp(point, MouseButton.Left);
            await drawer.IdleAsync();
        }

        await PressUseAsync();
        Assert.Equal([CredentialFieldKind.Password], drawer.Renderer.Fills);
        // Past the pause, so only the count of clicks can stop it.
        clock.Advance(TimeSpan.FromSeconds(1));
        await PressUseAsync();
        Assert.True(drawer.View.IsVisible);
        Assert.Equal([CredentialFieldKind.Password], drawer.Renderer.Fills);
        Assert.Equal(1, drawer.Passwords.ResolveCount);

        // A press of its own is an approval.
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.True(drawer.Passwords.ResolveCount > 1);
    }, code: true);

    [Fact]
    public Task A_fill_approved_with_the_mouse_leads_to_the_page_and_one_with_Return_stays_on_the_key() => RunDrawerAsync(async drawer =>
    {
        var page = drawer.Page();
        await drawer.OpenAsync();
        drawer.OpenFirst();
        drawer.PressMouse("Use");
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.False(drawer.View.IsVisible);
        Assert.True(page.IsFocused);

        drawer.Renderer.ShowNextStep(new(Password: true, Username: true, OneTimeCode: false));
        await drawer.OpenAsync();
        drawer.OpenFirst();
        Assert.True(drawer.Find<Button>("Use").Focus());
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.False(drawer.View.IsVisible);
        Assert.True(drawer.Key.IsFocused);
    }, panels: true);

    [Fact]
    public Task Return_held_while_a_password_manager_answers_never_reaches_the_filled_page() => RunDrawerAsync(async drawer =>
    {
        var page = drawer.Page();
        var answer = new TaskCompletionSource();
        drawer.Passwords.BeforeResolve = answer.Task.WaitAsync;
        await drawer.OpenAsync();
        drawer.OpenFirst();
        drawer.PressMouse("Use");
        // Nothing has focus while the approval waits, so the key goes to the window itself.
        drawer.Window.FocusManager!.Focus(null);
        drawer.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.True(drawer.View.IsVisible);
        answer.SetResult();
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.False(drawer.View.IsVisible);
        Assert.False(page.IsFocused);
        drawer.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
    }, panels: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Someone_who_went_on_to_the_address_bar_stays_there_after_the_fill(bool pointer) => RunDrawerAsync(async drawer =>
    {
        var page = drawer.Page();
        var address = drawer.Workspace.GetVisualDescendants().OfType<TextBox>()
            .Single(box => string.Equals(box.Name, "AddressBox", StringComparison.Ordinal));
        // The page here has no session, so its panel would keep the field off.
        address.IsEnabled = true;
        var answer = new TaskCompletionSource();
        drawer.Passwords.BeforeResolve = answer.Task.WaitAsync;
        await drawer.OpenAsync();
        drawer.OpenFirst();
        if (pointer)
        {
            drawer.PressMouse("Use");
        }
        else
        {
            Assert.True(drawer.Find<Button>("Use").Focus());
            drawer.Press(Key.Enter);
        }

        Assert.True(address.Focus());
        answer.SetResult();
        await drawer.IdleAsync();
        Assert.True(drawer.Renderer.Filled);
        Assert.False(drawer.View.IsVisible);
        Assert.False(page.IsFocused);
        Assert.True(address.IsFocused);
    }, panels: true);

    [Fact]
    public Task A_username_step_leads_to_a_password_step_with_its_own_approval() => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        var panel = Assert.IsType<BrowserRuntimePanelViewModel>(drawer.Host.ActivePanel);
        drawer.Renderer.Actions = new(Password: false, Username: true, OneTimeCode: false);
        await drawer.OpenAsync();
        drawer.OpenFirst();
        Assert.Equal(WorkspacesText.CredentialFillUsername, drawer.Find<Button>("Use").Content);
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.Equal([CredentialFieldKind.Username], drawer.Renderer.Fills);
        Assert.Equal(0, drawer.Passwords.ResolveCount);
        Assert.True(drawer.Shows("Review"));
        Assert.Equal(WorkspacesText.CredentialUsernameNext, drawer.Text("ReviewStatus"));
        Assert.Equal(WorkspacesText.CredentialFill, drawer.Find<Button>("Use").Content);

        drawer.Renderer.ShowNextStep(new(Password: true, Username: false, OneTimeCode: false));
        clock.Advance(TimeSpan.FromSeconds(1));
        await drawer.IdleAsync();
        Assert.Equal(0, drawer.Passwords.ResolveCount);
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.Equal([CredentialFieldKind.Username, CredentialFieldKind.Password], drawer.Renderer.Fills);
        Assert.Equal(1, drawer.Passwords.ResolveCount);
        Assert.False(drawer.View.IsVisible);
        Assert.Equal(WorkspacesText.CredentialLoginFilled, panel.CredentialNotice);

        // It speaks about one fill only.
        await drawer.OpenAsync();
        Assert.Empty(panel.CredentialNotice);
    });

    [Fact]
    public Task Another_username_on_the_page_is_named_as_the_cause() => RunDrawerAsync(async drawer =>
    {
        drawer.Renderer.AccountMismatch = true;
        await drawer.OpenAsync();
        drawer.OpenFirst();
        drawer.Click("Use");
        await drawer.IdleAsync();
        Assert.False(drawer.Renderer.Filled);
        Assert.True(drawer.Shows("Review"));
        Assert.Equal(WorkspacesText.CredentialWrongAccount, drawer.Text("ReviewStatus"));
    });

    [Fact]
    public Task A_missing_form_can_be_looked_for_again() => RunDrawerAsync(async drawer =>
    {
        var ready = drawer.Renderer.Actions;
        drawer.Renderer.Actions = new(false, false, false);
        await drawer.OpenAsync();
        drawer.OpenFirst();
        Assert.False(drawer.Shows("Use"));
        drawer.Renderer.Actions = ready;
        drawer.Click("TryForm");
        await drawer.IdleAsync();
        Assert.True(drawer.Shows("Use"));
        Assert.False(drawer.Shows("TryForm"));
    });

    [Fact]
    public Task A_blocked_drawer_says_why_and_opens_when_the_cause_ends() => RunDrawerAsync(async drawer =>
    {
        drawer.Host.ActivePanel!.SetAgentActivity("Working");
        drawer.View.Show(drawer.Key);
        drawer.Window.UpdateLayout();
        Assert.True(drawer.View.IsVisible);
        Assert.False(drawer.Find<Grid>("Body").IsVisible);
        Assert.False(drawer.Shows("PickerAdd"));
        Assert.Equal(WorkspacesText.CredentialBlockedAgent, drawer.Find<Asura.App.Controls.EmptyStatePanel>("Blocked").Body);
        Assert.Empty(drawer.Find<ListBox>("Entries").Items);

        drawer.View.CheckIdle();
        Assert.True(drawer.View.IsVisible);
        drawer.Host.ActivePanel!.SetAgentActivity(string.Empty);
        Dispatcher.UIThread.RunJobs();
        await drawer.IdleAsync();
        Assert.True(drawer.View.IsVisible);
        Assert.False(drawer.Find<Asura.App.Controls.EmptyStatePanel>("Blocked").IsVisible);
        Assert.Single(drawer.Find<ListBox>("Entries").Items);

        // An agent that starts still ends the drawer and its access at once.
        drawer.Host.ActivePanel!.SetAgentActivity("Working");
        Assert.False(drawer.View.IsVisible);
        Assert.Empty(drawer.Find<ListBox>("Entries").Items);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_blocked_drawer_stays_closed_after_the_idle_limit(bool timerRuns) => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        _ = await drawer.Stores.AddStoreAsync(null, true, "App", CredentialFieldProvider.OnePassword, "synthetic-account", CancellationToken.None);
        drawer.Host.ActivePanel!.SetAgentActivity("Working");
        drawer.View.Show(drawer.Key);
        clock.Advance(TimeSpan.FromMinutes(4));
        if (timerRuns)
        {
            drawer.View.CheckIdle();
            Assert.False(drawer.View.IsVisible);
        }

        // Even when the timer has not run yet, the end of the agent opens nothing.
        drawer.Host.ActivePanel!.SetAgentActivity(string.Empty);
        Dispatcher.UIThread.RunJobs();
        await drawer.IdleAsync();
        Assert.False(drawer.View.IsVisible);
        Assert.Empty(drawer.Find<ListBox>("Entries").Items);
    }, provider: new(_ => throw new InvalidOperationException("Nothing here may ask a provider.")));

    [Fact]
    public Task A_blocked_drawer_closes_when_another_panel_takes_over() => RunDrawerAsync(async drawer =>
    {
        var asked = drawer.Host.ActivePanel!;
        asked.SetAgentActivity("Working");
        drawer.View.Show(drawer.Key, asked);
        Assert.True(drawer.View.IsVisible);
        Assert.True(await drawer.Host.AddBrowserPanelAsync());
        Assert.NotSame(asked, drawer.Host.ActivePanel);
        asked.SetAgentActivity(string.Empty);
        Dispatcher.UIThread.RunJobs();
        await drawer.IdleAsync();
        Assert.False(drawer.View.IsVisible);
        Assert.Empty(drawer.Find<ListBox>("Entries").Items);
    });

    [Fact]
    public Task A_typed_PIN_and_password_go_when_a_login_covers_the_unlock_step() => RunDrawerAsync(async drawer =>
    {
        var store = await drawer.Stores.AddStoreAsync(null, true, "Team", CredentialFieldProvider.Bitwarden, PickerProvider.Account, CancellationToken.None);
        Assert.True(await drawer.Stores.AddAsync(null, true, new("Linked", new("https://linked.example.test"), CredentialFieldProvider.Bitwarden,
            PickerProvider.Account, "11111111-1111-4111-8111-111111111112", store!.Id, "linked@example.test"), null, CancellationToken.None));
        await drawer.OpenAsync();
        drawer.Click("Manage");
        var stores = drawer.Find<ListBox>("StoreList");
        stores.SelectedItem = stores.Items.OfType<CredentialStoreRow>().Single(row => string.Equals(row.Name, "Team", StringComparison.Ordinal));
        await drawer.IdleAsync();
        Assert.True(drawer.Shows("VaultPrompt"));
        var quick = drawer.Find<BitwardenUnlockOptions>("VaultQuick");
        quick.FindControl<ComboBox>("Method")!.SelectedIndex = 2;
        quick.FindControl<TextBox>("Pin")!.Text = quick.FindControl<TextBox>("Repeat")!.Text = "135790";
        drawer.Input("VaultPassword").Text = "synthetic";
        drawer.OpenFirst();
        Assert.False(drawer.Shows("VaultPrompt"));
        drawer.AssertNoSecrets();
        Assert.All(quick.GetLogicalDescendants().OfType<TextBox>(), box => Assert.True(string.IsNullOrEmpty(box.Text), box.Name));
    });

    [Fact]
    public Task An_empty_password_in_the_picker_names_what_is_missing() => RunDrawerAsync(async drawer =>
    {
        _ = await drawer.Stores.AddStoreAsync(null, true, "Team", CredentialFieldProvider.Bitwarden, PickerProvider.Account, CancellationToken.None);
        _ = await drawer.Stores.AddStoreAsync(null, true, "File", CredentialFieldProvider.KeePassXc, "/synthetic/Team.kdbx", CancellationToken.None);
        await drawer.OpenAsync();
        foreach (var card in drawer.Find<StackPanel>("SourceCards").Children.OfType<CredentialPickerSource>())
        {
            card.FindControl<Button>("Toggle")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await drawer.IdleAsync();
            card.FindControl<Button>("Submit")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await drawer.IdleAsync();
            var field = card.FindControl<Asura.App.Controls.LabeledField>("PasswordField")!;
            Assert.Equal(card.Store.Provider == CredentialFieldProvider.KeePassXc ? WorkspacesText.CredentialNeedPassphrase : WorkspacesText.CredentialNeedMaster, field.Error);
            Assert.True(card.Secret.IsFocused);
        }
    }, provider: new(_ => throw new InvalidOperationException("Nothing here may ask a provider.")));

    [Fact]
    public Task An_empty_library_with_a_connected_manager_points_to_it() => RunDrawerAsync(async drawer =>
    {
        await drawer.OpenAsync();
        drawer.Click("Manage");
        drawer.Click("Remove");
        drawer.Click("ConfirmAction");
        await drawer.IdleAsync();
        Assert.Equal(WorkspacesText.CredentialDeleted, drawer.Text("Status"));
        _ = await drawer.Stores.AddStoreAsync(null, true, "Personal", CredentialFieldProvider.OnePassword, "synthetic-account", CancellationToken.None);
        drawer.View.Dismiss();
        await drawer.OpenAsync();
        drawer.Click("Manage");
        Assert.Equal(WorkspacesText.CredentialEmptyAddedBody, drawer.Find<Asura.App.Controls.EmptyStatePanel>("EmptyText").Body);
        drawer.Click("Connections");
        await drawer.IdleAsync();
        Assert.True(drawer.Find<Button>("CancelLink").IsFocused);
    });

    [Fact]
    public Task Slow_provider_work_can_be_canceled_and_outlasts_the_idle_limit_only_by_its_deadline() => RunDrawerAsync(async drawer =>
    {
        var clock = new DrawerClock();
        drawer.View.Time = clock;
        Assert.NotNull(await drawer.Stores.AddStoreAsync(null, true, "Team", CredentialFieldProvider.Bitwarden,
            PickerProvider.Account, CancellationToken.None));
        await drawer.OpenAsync();
        CredentialPickerSource Card() => Assert.IsType<CredentialPickerSource>(Assert.Single(drawer.Find<StackPanel>("SourceCards").Children));
        async Task UnlockAsync()
        {
            Card().FindControl<Button>("Toggle")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Card().Secret.Text = "synthetic";
            Card().FindControl<Button>("Submit")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForAsync(() => drawer.Shows("WaitingRow"));
            drawer.Window.UpdateLayout();
        }

        await UnlockAsync();
        Assert.Equal(WorkspacesText.CredentialWaiting("Team"), drawer.Text("WaitingText"));
        drawer.Click("WaitingCancel");
        await drawer.IdleAsync();
        Assert.True(drawer.View.IsVisible);
        Assert.False(drawer.Shows("WaitingRow"));
        drawer.AssertNoSecrets();

        drawer.Click("Back", required: false);
        if (Card().Expanded)
        {
            drawer.Press(Key.Escape);
            Assert.False(Card().Expanded);
        }
        await UnlockAsync();
        clock.Advance(TimeSpan.FromSeconds(200));
        drawer.View.CheckIdle();
        Assert.True(drawer.View.IsVisible);
        clock.Advance(TimeSpan.FromSeconds(100));
        drawer.View.CheckIdle();
        Assert.False(drawer.View.IsVisible);
        drawer.AssertNoSecrets();
    });

    [Fact]
    public Task A_suggested_login_shows_what_it_fills_and_is_kept_in_one_step_without_filling() => RunDrawerAsync(async drawer =>
    {
        using var pairing = SecretMaterial.CopyFrom("synthetic-pairing"u8);
        Assert.NotNull(await drawer.Stores.AddStoreAsync(null, true, "App", CredentialFieldProvider.KeePassBrowser, new string('a', 64), pairing,
            CancellationToken.None));
        await drawer.OpenAsync();
        await drawer.ToggleAsync();
        var row = drawer.Find<ListBox>("Entries").Items.OfType<CredentialRow>().Single(item => drawer.Stores.IsSiteMatch(item.Entry));
        // The heading above the rows already names the site.
        Assert.Equal("found@example.test · App", row.Caption);
        drawer.Open(row);
        Assert.Equal(WorkspacesText.CredentialFillQuestion("example.test"), drawer.Text("Heading"));
        Assert.Equal("https://example.test", drawer.Text("ReviewSite"));
        Assert.True(drawer.Shows("ReviewCaution"));
        Assert.Equal("found@example.test", drawer.Text("FillAccount"));
        Assert.All(drawer.Text("FillSecret")!, mark => Assert.Equal('•', mark));
        Assert.Equal(WorkspacesText.CredentialFill, drawer.Find<Button>("Use").Content);
        Assert.Equal(WorkspacesText.CredentialAddNow, drawer.Find<Button>("KeepLink").Content);
        drawer.Click("KeepLink");
        await drawer.IdleAsync();
        var saved = Assert.Single((await drawer.Stores.ListAsync(null, CancellationToken.None))!, entry => entry.Registration.Provider is not null);
        Assert.Equal("found", saved.Registration.Entry);
        Assert.False(drawer.Shows("Editor"));
        Assert.True(drawer.Shows("Use"));
        Assert.False(drawer.Renderer.Filled);
    }, provider: new(search => new(CredentialDiscoveryStatus.Success, [new("found", "Found", "found@example.test", search.Query)])));

    [Fact]
    public Task A_found_login_for_the_open_site_goes_to_its_approval() => RunDrawerAsync(async drawer =>
    {
        _ = await drawer.Stores.AddStoreAsync(null, true, "Personal", CredentialFieldProvider.OnePassword, "synthetic-account", CancellationToken.None);
        await drawer.OpenAsync();
        drawer.Click("FindRemote");
        drawer.Input("DirectoryQuery").Text = "found";
        drawer.Click("FindItems");
        await drawer.IdleAsync();
        var matches = drawer.Find<ListBox>("Matches");
        Assert.True(matches.ContainerFromIndex(0)!.Focus());
        drawer.Press(Key.Enter);
        await drawer.IdleAsync();
        Assert.Equal(WorkspacesText.CredentialFillQuestion("example.test"), drawer.Text("Heading"));
        Assert.True(drawer.Shows("Use"));
        Assert.False(drawer.Renderer.Filled);
        drawer.Press(Key.Escape);
        Assert.True(drawer.Shows("Matches"));
    }, provider: new(_ => new(CredentialDiscoveryStatus.Success, [new("found", "Found", "found@example.test", "https://example.test")])));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task An_opened_database_file_lists_its_logins_or_says_there_are_none(bool filled) => RunDrawerAsync(async drawer =>
    {
        _ = await drawer.Stores.AddStoreAsync(null, true, "Team", CredentialFieldProvider.KeePassXc, "/synthetic/Team.kdbx", CancellationToken.None);
        await drawer.OpenAsync();
        await drawer.ToggleAsync();
        var card = drawer.Card();
        card.Secret.Text = "synthetic";
        card.FindControl<Button>("Submit")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await drawer.IdleAsync();
        Assert.Equal(filled, drawer.Shows("Matches"));
        if (!filled)
        {
            Assert.Equal(WorkspacesText.CredentialNoFileLogins, drawer.Card().FindControl<TextBlock>("Feedback")!.Text);
        }
        drawer.AssertNoSecrets();
    }, provider: new(_ => new(CredentialDiscoveryStatus.Success, filled ? [new("Web/Found", "Found", "", "")] : [])));

    [Fact]
    public Task A_missing_tool_offers_its_setup_page_where_it_was_missed() => RunDrawerAsync(async drawer =>
    {
        _ = await drawer.Stores.AddStoreAsync(null, true, "Personal", CredentialFieldProvider.OnePassword, "synthetic-account", CancellationToken.None);
        await drawer.OpenAsync();
        Assert.False(drawer.Shows("ToolRow"));
        await drawer.ToggleAsync();
        Assert.True(drawer.Shows("InstallTool"));
        Assert.Equal(WorkspacesText.CredentialOnePassword, drawer.Text("ToolName"));
        drawer.Press(Key.Escape);
        await drawer.OpenAsync();
        Assert.False(drawer.Shows("ToolRow"));
    }, provider: new(_ => new(CredentialDiscoveryStatus.MissingTool, [])));

    [Fact]
    public Task The_manager_menu_asks_in_place_and_explains_what_it_cannot_remove() => RunDrawerAsync(async drawer =>
    {
        _ = await drawer.Stores.AddStoreAsync(null, true, "Empty", CredentialFieldProvider.OnePassword, "synthetic-account", CancellationToken.None);
        await drawer.OpenAsync();
        drawer.Click("Manage");
        var stores = drawer.Find<ListBox>("StoreList");
        MenuItem Remove(string name)
        {
            stores.SelectedItem = stores.Items.OfType<CredentialStoreRow>().Single(row => string.Equals(row.Name, name, StringComparison.Ordinal));
            Dispatcher.UIThread.RunJobs();
            drawer.Window.UpdateLayout();
            var more = drawer.Find<Button>("ViewerMore");
            Assert.True(more.IsEffectivelyVisible);
            more.Flyout!.ShowAt(more);
            var item = ((MenuFlyout)more.Flyout).Items.OfType<MenuItem>().Last();
            more.Flyout.Hide();
            return item;
        }

        var kept = Remove("Synthetic");
        Assert.False(kept.IsEnabled);
        Assert.Equal(WorkspacesText.CredentialRemoveBlocked("Synthetic"), ToolTip.GetTip(kept));
        var empty = Remove("Empty");
        Assert.True(empty.IsEnabled);
        empty.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        drawer.Window.UpdateLayout();
        Assert.True(drawer.Find<Button>("ConfirmCancel").IsFocused);
        Assert.Equal(2, stores.ItemCount);
        drawer.Click("ConfirmAction");
        await drawer.IdleAsync();
        Assert.Equal(1, stores.ItemCount);
    }, code: true);

    private static Task RunDrawerAsync(Func<DrawerFixture, Task> scenario, bool code = false, ScriptedProvider? provider = null, bool panels = false) =>
        RunOnPresentationThreadAsync(async () =>
        {
            using var passwords = new DatabaseRecoveryStateTests.TestVault();
            using var stores = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), provider ?? (ICredentialFieldReader)new StalledProvider(), passwords: passwords);
            using var host = CreateCredentialBrowserHost(stores);
            var (_, renderer) = await OpenCredentialBrowserAsync(host);
            renderer.Actions = new(Password: true, Username: true, OneTimeCode: false);
            if (code)
            {
                var store = await stores.AddStoreAsync(null, global: true, "Synthetic", null, string.Empty, CancellationToken.None);
                using var password = SecretMaterial.CopyFrom("saved-password"u8);
                using var setup = SecretMaterial.CopyFrom("JBSWY3DPEHPK3PXP"u8);
                Assert.True(await stores.AddAsync(null, true, new("Test", new("https://example.test"), null, string.Empty,
                    string.Empty, store!.Id, "saved@example.test"), password, setup, CancellationToken.None));
            }
            else
            {
                await SaveBrowserLoginAsync(stores, null, new("https://example.test"));
            }

            var view = new WorkspaceView { DataContext = host };
            var window = new Window { Width = 1440, Height = 900, Content = view, DataContext = host };
            if (panels)
            {
                window.DataTemplates.Add(new FuncDataTemplate<BrowserRuntimePanelViewModel>((_, _) => new BrowserRuntimePanelView()));
            }

            window.Show();
            try
            {
                window.UpdateLayout();
                await scenario(new(window, view, host, renderer, stores, passwords));
            }
            finally
            {
                window.Close();
            }
        });

    private sealed record DrawerFixture(Window Window, WorkspaceView Workspace, MainWindowViewModel Host, CredentialRenderer Renderer,
        WorkspaceCredentials Stores, DatabaseRecoveryStateTests.TestVault Passwords)
    {
        public CredentialDrawer View { get; } = Workspace.FindControl<CredentialDrawer>("CredentialsDrawer")!;
        public Button Key { get; } = Workspace.FindControl<Button>("WorkspaceCredentialsButton")!;

        public T Find<T>(string name) where T : Control => View.FindControl<T>(name)!;
        public TextBox Input(string name) => Find<TextBox>(name);
        public string? Text(string name) => Find<TextBlock>(name).Text;
        public bool Shows(string name) => Find<Control>(name).IsEffectivelyVisible;

        public async Task OpenAsync()
        {
            Key.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await IdleAsync();
        }

        public async Task IdleAsync()
        {
            await WaitForAsync(() => !View.IsVisible || Find<Button>("Back").IsEnabled);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public CredentialPickerSource Card() => Find<StackPanel>("SourceCards").Children.OfType<CredentialPickerSource>().Single();

        public async Task ToggleAsync()
        {
            Card().FindControl<Button>("Toggle")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await IdleAsync();
        }

        public void Open(CredentialRow row)
        {
            Assert.True(Find<ListBox>("Entries").ContainerFromItem(row)!.Focus());
            Press(Avalonia.Input.Key.Enter);
            Assert.True(Shows("Review"));
        }

        public void OpenFirst()
        {
            Assert.True(Find<ListBox>("Entries").ContainerFromIndex(0)!.Focus());
            Press(Avalonia.Input.Key.Enter);
            Assert.True(Shows("Review"));
        }

        public void Click(string name, bool required = true)
        {
            var button = Find<Button>(name);
            if (!required && !button.IsEffectivelyVisible)
            {
                return;
            }

            Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        /// <summary>The filled page, able to take focus as a real browser view does.</summary>
        public Control Page()
        {
            var page = Assert.IsType<BrowserRuntimePanelViewModel>(Host.ActivePanel).RendererView!.View;
            page.Focusable = true;
            return page;
        }

        public void PressMouse(string name)
        {
            var button = Find<Button>(name);
            Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
            var point = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), Window)!.Value;
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Press(Key key)
        {
            Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void AssertNoSecrets() => Assert.All(View.GetLogicalDescendants().OfType<TextBox>().Where(box => box.PasswordChar != default),
            box => Assert.True(string.IsNullOrEmpty(box.Text), box.Name));
    }

    private sealed class DrawerClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }

    private sealed class ScriptedProvider(Func<CredentialSearch, CredentialDiscovery> answer) : ICredentialDirectory, ICredentialFieldReader
    {
        public bool CanRead(CredentialFieldRequest request) => true;
        public bool IsInstalled(CredentialFieldProvider provider) => true;
        public bool IsAvailable(CredentialFieldProvider provider) => true;
        public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) => throw new NotSupportedException();

        public Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code,
            SecretMaterial? session, CancellationToken token) => Task.FromResult(answer(search) with { Source = search.Source });

        public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock,
            CancellationToken cancellationToken) => throw new InvalidOperationException("Nothing here approves a fill.");
    }

    private sealed class StalledProvider : ICredentialDirectory, ICredentialFieldReader
    {
        public bool CanRead(CredentialFieldRequest request) => true;
        public bool IsInstalled(CredentialFieldProvider provider) => true;
        public bool IsAvailable(CredentialFieldProvider provider) => true;
        public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) => throw new NotSupportedException();

        public async Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code,
            SecretMaterial? session, CancellationToken token)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException();
        }

        public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock,
            CancellationToken cancellationToken) => throw new InvalidOperationException("A local login has no provider.");
    }
}
