using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.Application;
using Asura.Application.ApplicationUpdates;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentIcons.Avalonia;

namespace Asura.App.Tests;

/// <summary>
/// The Workspaces button in the title bar, driven the way a person drives it:
/// a click or a key opens its menu, the menu draws its workspaces, and
/// choosing one there brings it to the front.
///
/// The menu used to open as a hairline under the button with nothing in it:
/// its items were added as it opened, after its presenter had stopped
/// listening. Asking the flyout for its items still listed them, so the
/// tests here look at what the opened menu draws.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class WorkspacesMenuHeadlessTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CliLauncherFiltersAndLaunchesAnInstalledAgentFromTheKeyboard(bool saveProfile) => RunAsync(async () =>
    {
        using var model = await MainWindowRuntimeGraphIntegrationTests.CreateCliLauncherModelAsync();
        var (view, window, _) = Show(model);
        try
        {
            await Settle(window);
            var open = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                item => AutomationProperties.GetName(item) == ShellText.CliNewAgent);
            var point = Center(open, window);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            await Settle(window);
            var search = Assert.Single(view.GetVisualDescendants().OfType<TextBox>(), item => item.Name == "LaunchSearch");
            var choices = Assert.Single(view.GetVisualDescendants().OfType<ItemsControl>(), item => item.Name == "AgentChoices");
            Assert.True(search.IsFocused);
            Assert.Equal(5, choices.ItemCount);
            if (saveProfile)
            {
                var controls = view.GetVisualDescendants().OfType<Control>().ToArray();
                var advanced = Assert.Single(controls.OfType<Button>(), button => button.Name == "AdvancedButton");
                advanced.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Settle(window);
                Assert.Single(controls.OfType<TextBox>(), item => item.Name == "Executable").Text = "opencode";
                Assert.Single(controls.OfType<TextBox>(), item => item.Name == "ProfileName").Text = "Review";
                await Settle(window);
                var save = Assert.Single(controls.OfType<Button>(), button =>
                    button.Content is TextBlock text && text.Text == ShellText.CliSaveProfile);
                Assert.True(save.IsEnabled);
                save.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                await Settle(window);
                Assert.Equal("Review", Assert.IsType<CliAgentChoice>(choices.Items[0]).Agent.Name);
                Assert.True(search.IsFocused);
                window.KeyPress(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
            }
            else
            {
                search.Text = "open-code";
                await Settle(window);
                var choice = Assert.IsType<CliAgentChoice>(Assert.Single(choices.Items));
                Assert.Equal("opencode", choice.Agent.Executable);
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            }

            await Settle(window);
            Assert.False(search.IsEffectivelyVisible);
            var launched = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
            Assert.Equal("opencode", Assert.Single(launched.StartupCommands));
            await launched.Initialization;
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Next_agent_tracks_input_requests_even_when_a_filter_hides_them() => RunAsync(async () =>
    {
        using var model = await MainWindowRuntimeGraphIntegrationTests.CreateViewModelWithOpenWorkspaceAsync();
        var agent = Assert.Single(model.RuntimeWorkspace!.Tabs[0].Panels.OfType<TerminalRuntimePanelViewModel>());
        await agent.Initialization;
        model.ShowCliAgents = true;
        var (view, window, _) = Show(model);
        try
        {
            // The headless host does not publish the desktop's scaled icon sizes.
            window.Resources["ShellIconSizeSm"] = 13d;
            await Settle(window);
            var header = Assert.Single(view.GetVisualDescendants().OfType<Grid>(), grid => grid.Name == "CliAgentsHeader");
            var actions = header.GetVisualDescendants().OfType<Button>().ToArray();
            var next = Assert.Single(actions, action => AutomationProperties.GetName(action) == ShellText.CliNextInput);
            Assert.False(next.IsEnabled);
            Assert.Equal(3, actions.Length);
            Assert.All(actions, action =>
            {
                Assert.Contains("Compact", action.Classes, StringComparer.Ordinal);
                Assert.Equal(13d, Assert.IsType<SymbolIcon>(action.Content).FontSize);
            });

            var request = new TerminalActivityRecord("", TerminalActivityState.Blocked,
                TerminalActivitySource.Program, 1, DateTimeOffset.UtcNow, App: "codex", Kind: "question");
            agent.TerminalActivity.Apply(new(1, [request]));
            model.CliSearch = "hidden-by-search";
            await Settle(window);
            Assert.Empty(model.CliAgents);
            Assert.True(next.IsEnabled);

            agent.TerminalActivity.Apply(new(2, [request with { Revision = 2, State = TerminalActivityState.Working }]));
            model.RefreshCliAgents();
            await Settle(window);
            Assert.False(next.IsEnabled);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Pinning_an_agent_moves_it_to_the_top_and_back_without_leaving_the_sidebar() => RunAsync(async () =>
    {
        using var model = await MainWindowRuntimeGraphIntegrationTests.CreateViewModelWithOpenWorkspaceAsync();
        var first = Assert.Single(model.RuntimeWorkspace!.Tabs[0].Panels.OfType<TerminalRuntimePanelViewModel>());
        await first.Initialization;
        Assert.True(await model.OpenWorkspaceAsync(model.Workspaces.First(item => !item.IsInFront).Id));
        var second = Assert.IsType<TerminalRuntimePanelViewModel>(model.ActivePanel);
        await second.Initialization;
        first.TerminalActivity.Apply(new(1, [
            new("", TerminalActivityState.Working, TerminalActivitySource.Program, 1, DateTimeOffset.UtcNow, App: "codex"),
        ]));
        second.TerminalActivity.Apply(new(1, [
            new("", TerminalActivityState.Working, TerminalActivitySource.Program, 1, DateTimeOffset.UtcNow, App: "claude"),
        ]));
        model.ShowCliAgents = true;
        model.RefreshCliAgents();
        Assert.Equal(2, model.CliAgents.Count);
        var row = model.CliAgents[1];
        var group = row.Group;
        row.Expanded = true;

        var (view, window, _) = Show(model);
        try
        {
            await Settle(window);
            await Toggle();
            Assert.True(row.Pinned);
            Assert.Same(row, model.CliAgents[0]);
            Assert.Equal(ShellText.CliPinned, row.Group);
            Assert.True(row.Expanded);
            Assert.True(Pin().IsFocused);

            await Toggle();
            Assert.False(row.Pinned);
            Assert.Same(row, model.CliAgents[1]);
            Assert.Equal(group, row.Group);
            Assert.True(row.Expanded);
            Assert.True(Pin().IsFocused);

            Button Pin() => Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                button => button.DataContext == row && AutomationProperties.GetName(button) == ShellText.CliPinned);

            async Task Toggle()
            {
                var point = Center(Pin(), window);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                await Settle(window);
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Completed_agent_shows_one_result_and_edits_its_name_in_place() => RunAsync(async () =>
    {
        using var model = await MainWindowRuntimeGraphIntegrationTests.CreateViewModelWithOpenWorkspaceAsync();
        var agent = Assert.Single(model.RuntimeWorkspace!.Tabs[0].Panels.OfType<TerminalRuntimePanelViewModel>());
        await agent.Initialization;
        agent.TerminalActivity.Apply(new(1, [
            new("", TerminalActivityState.Done, TerminalActivitySource.Program, 1,
                DateTimeOffset.UtcNow, App: "codex"),
        ], IsInitial: true));
        model.ShowCliAgents = true;
        model.RefreshActivity();
        model.RefreshCliAgents();
        var row = Assert.Single(model.CliAgents);
        row.Expanded = true;
        Assert.Empty(row.Details);
        Assert.False(row.HasUnseen);
        Assert.Equal(1, row.Activity.Completed);
        Assert.Equal(0, agent.LiveActivity.Completed);

        var (view, window, _) = Show(model);
        try
        {
            await Settle(window);
            var editor = Assert.Single(view.GetVisualDescendants().OfType<TextBox>(),
                box => box.Name == "RenameEditor" && box.DataContext == row);
            Assert.False(editor.IsVisible);
            var buttons = view.GetVisualDescendants().OfType<Button>().Where(button => button.DataContext == row).ToList();
            var rename = Assert.Single(buttons, button => button.Tag == editor);
            await Click(rename);
            Assert.True(editor.IsFocused);
            Assert.Equal(row.Label, editor.Text);
            editor.Text = "Discard";
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await Settle(window);
            Assert.False(editor.IsVisible);
            Assert.Null(row.Name);
            Assert.True(rename.IsFocused);

            await Click(rename);
            editor.Text = "  Review  ";
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            await Settle(window);
            Assert.False(editor.IsVisible);
            Assert.Equal("Review", row.Label);
            Assert.Contains(row.Provider, row.Location, StringComparison.Ordinal);

            var pin = Assert.Single(buttons, button => Equals(ToolTip.GetTip(button), ShellText.CliPin));
            await Click(pin);
            Assert.True(row.Pinned);
            Assert.Equal(ShellText.CliUnpin, ToolTip.GetTip(pin));
            var mute = Assert.Single(buttons, button => Equals(ToolTip.GetTip(button), ShellText.CliMute));
            await Click(mute);
            Assert.True(row.Muted);
            Assert.Equal(ShellText.CliUnmute, ToolTip.GetTip(mute));

            var more = Assert.Single(buttons, button => button.Flyout is DynamicMenuFlyout);
            await Click(more);
            var flyout = Assert.IsType<DynamicMenuFlyout>(more.Flyout);
            Assert.True(flyout.IsOpen);
            var actions = flyout.ItemsSource!.OfType<MenuItem>().ToArray();
            Assert.Contains(actions, item => Equals(item.Header, CommonText.Close) && item.Bounds.Width > 0);
            Assert.DoesNotContain(actions, item => Equals(item.Header, ShellText.CliSeen)
                || Equals(item.Header, ShellText.TabMenuMoveToWorkspace));
            flyout.Hide();

            async Task Click(Button button)
            {
                var point = Center(button, window);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                await Settle(window);
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Clicking_the_Workspaces_button_opens_a_menu_of_workspaces_and_a_click_opens_one() => RunAsync(async () =>
    {
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out _);
        var (view, window, opened) = Show(model);
        try
        {
            var button = view.FindControl<Button>("WorkspacesMenuButton")!;
            var center = Center(button, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);

            var flyout = Assert.IsType<DynamicMenuFlyout>(button.Flyout);
            Assert.True(flyout.IsOpen);
            var items = DrawnWorkspaceItems(flyout, model);

            var target = model.Workspaces[1];
            var choice = Assert.Single(items, item => ReferenceEquals(item.DataContext, target));
            var root = TopLevel.GetTopLevel(choice)!;
            var at = Center(choice, root);
            root.MouseDown(at, MouseButton.Left);
            root.MouseUp(at, MouseButton.Left);
            await Settle(window);

            Assert.Equal([target], opened);
            Assert.False(flyout.IsOpen);

            // It opens again, drawn afresh from the workspaces as they are now.
            model.Workspaces[0].IsInFront = false;
            target.IsInFront = true;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);
            items = DrawnWorkspaceItems(flyout, model);
            Assert.Same(target, Assert.Single(items, item => item.IsChecked).DataContext);
            flyout.Hide();
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task The_Workspaces_menu_opens_and_chooses_from_the_keyboard() => RunAsync(async () =>
    {
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out _);
        var (view, window, opened) = Show(model);
        try
        {
            var button = view.FindControl<Button>("WorkspacesMenuButton")!;
            Assert.True(button.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            await Settle(window);

            var flyout = Assert.IsType<DynamicMenuFlyout>(button.Flyout);
            Assert.True(flyout.IsOpen);
            var items = DrawnWorkspaceItems(flyout, model);

            // The arrow keys walk the workspaces in the menu's own window, and
            // Return opens the one they rest on.
            var root = TopLevel.GetTopLevel(items[0])!;
            var target = model.Workspaces[1];
            for (var step = 0; step < items.Length && !items[1].IsSelected; step++)
            {
                root.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                await Settle(window);
            }

            Assert.True(items[1].IsSelected);
            Assert.Same(target, Assert.Single(items, item => item.IsSelected).DataContext);
            root.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            await Settle(window);

            Assert.Equal([target], opened);
            Assert.False(flyout.IsOpen);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task The_Settings_gear_sits_at_the_foot_of_the_workspaces_rail_and_opens_Settings() => RunAsync(async () =>
    {
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out _);
        var (view, window, _) = Show(model);
        var settings = 0;
        view.ShowSettingsRequested += (_, _) => settings++;
        try
        {
            Assert.True(model.IsWorkspaceRailVisible);
            var gear = view.FindControl<Button>("RailSettingsButton")!;
            Assert.True(gear.IsEffectivelyVisible);
            Assert.Equal("Settings", AutomationProperties.GetName(gear));
            Assert.Equal(ShortcutTips.Current.Settings, ToolTip.GetTip(gear));
            if (OperatingSystem.IsMacOS())
            {
                Assert.Equal("Settings (⌘,)", ToolTip.GetTip(gear));
            }

            // At the foot of the rail, below every workspace and the add
            // tile, however few workspaces there are.
            var rail = gear.FindAncestorOfType<Border>(includeSelf: false)!;
            while (!rail.Classes.Contains("WorkspaceRail"))
            {
                rail = rail.FindAncestorOfType<Border>()!;
            }

            var gearBottom = gear.TranslatePoint(new Point(0, gear.Bounds.Height), rail)!.Value.Y;
            Assert.InRange(rail.Bounds.Height - gearBottom, 0, 16);
            Assert.True(rail.Bounds.Height > 400, $"rail={rail.Bounds}");
            var lowestTile = view.GetVisualDescendants().OfType<WorkspaceRailTile>()
                .Max(tile => tile.TranslatePoint(new Point(0, tile.Bounds.Height), rail)!.Value.Y);
            Assert.True(gear.TranslatePoint(default, rail)!.Value.Y > lowestTile + 100);

            // Tab reaches it after the workspaces and the add tile, not before.
            var add = view.GetVisualDescendants().OfType<Button>()
                .Single(button => string.Equals(AutomationProperties.GetName(button), "Create a new workspace", StringComparison.Ordinal));
            Assert.True(add.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await Settle(window);
            Assert.Same(view.FindControl<Button>("RailCliAgentsButton"), window.FocusManager?.GetFocusedElement());
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            await Settle(window);
            Assert.Same(gear, window.FocusManager?.GetFocusedElement());

            var center = Center(gear, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);
            Assert.Equal(1, settings);

            // With the rail it is the only gear; the title bar's stands in
            // while the rail is hidden.
            var titleBarGear = view.FindControl<Button>("TitleBarSettingsButton")!;
            Assert.False(titleBarGear.IsVisible);
            // A compact window hides the rail as the View menu's switch does.
            model.UpdateWindowWidth(700);
            await Settle(window);
            Assert.False(model.IsWorkspaceRailVisible);
            Assert.False(gear.IsEffectivelyVisible);
            Assert.True(titleBarGear.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Cli_agents_toggle_sits_above_Settings_and_follows_it_when_the_rail_hides() => RunAsync(async () =>
    {
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out _);
        var (view, window, _) = Show(model);
        view.ToggleCliAgentsRequested += (_, _) => model.ShowCliAgents = !model.ShowCliAgents;
        try
        {
            var rail = view.FindControl<Button>("RailCliAgentsButton")!;
            var title = view.FindControl<Button>("TitleBarCliAgentsButton")!;
            var gear = view.FindControl<Button>("RailSettingsButton")!;
            Assert.True(rail.IsEffectivelyVisible);
            Assert.False(title.IsEffectivelyVisible);
            Assert.Equal(Center(gear, window).X, Center(rail, window).X, 0.5);
            Assert.InRange(Center(gear, window).Y - Center(rail, window).Y - rail.Bounds.Height, 0, 12);
            Assert.Equal(ShortcutTips.Current.ToggleCliAgents, ToolTip.GetTip(rail));
            Assert.DoesNotContain("active", rail.Classes, StringComparer.Ordinal);

            var center = Center(rail, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);
            Assert.True(model.ShowCliAgents);
            Assert.Contains("active", rail.Classes, StringComparer.Ordinal);

            model.UpdateWindowWidth(700);
            await Settle(window);
            Assert.False(rail.IsEffectivelyVisible);
            Assert.True(title.IsEffectivelyVisible);
            Assert.Contains("active", title.Classes, StringComparer.Ordinal);
            center = Center(title, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);
            Assert.False(model.ShowCliAgents);
            Assert.DoesNotContain("active", title.Classes, StringComparer.Ordinal);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task An_update_Asura_found_waits_above_the_Settings_gear_until_clicked() => RunAsync(async () =>
    {
        var updates = new FoundUpdate();
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out _, updates);
        var (view, window, _) = Show(model);
        var clicks = 0;
        view.UpdateNowRequested += (_, _) => clicks++;
        try
        {
            var update = view.FindControl<Button>("RailUpdateButton")!;
            var gear = view.FindControl<Button>("RailSettingsButton")!;
            Assert.False(update.IsVisible);

            updates.Find("0.2.0");
            await Settle(window);

            Assert.True(update.IsEffectivelyVisible);
            Assert.True(update.IsEnabled);
            Assert.Equal("Update to version 0.2.0 and restart", AutomationProperties.GetName(update));
            Assert.Equal(update.Bounds.Width, update.Bounds.Height);
            var updateBottom = update.TranslatePoint(new Point(0, update.Bounds.Height), view)!.Value.Y;
            Assert.True(updateBottom <= gear.TranslatePoint(default, view)!.Value.Y);
            var updateCenter = Center(update, view);
            var gearCenter = Center(gear, view);
            Assert.Equal(gearCenter.X, updateCenter.X, 0.5);

            var center = Center(update, window);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Settle(window);
            Assert.Equal(1, clicks);

            // While the update downloads the arrow gives way to a spinner, and
            // the button stays at full strength rather than dimming as a
            // disabled button does, so the click is seen to have done
            // something.
            var arrow = update.GetVisualDescendants().OfType<SymbolIcon>().Single();
            var spinner = update.GetVisualDescendants().OfType<Arc>().Single();
            Assert.True(arrow.IsEffectivelyVisible);
            Assert.False(spinner.IsEffectivelyVisible);
            updates.Download("0.2.0", 42);
            await Settle(window);
            Assert.False(update.IsEnabled);
            Assert.Equal(1, update.Opacity);
            Assert.False(arrow.IsEffectivelyVisible);
            Assert.True(spinner.IsEffectivelyVisible);
            Assert.InRange(spinner.Bounds.Width, 1, update.Bounds.Width / 2);
            Assert.Equal("Downloading version 0.2.0 · 42%", AutomationProperties.GetName(update));
            var turn = Assert.IsType<RotateTransform>(spinner.RenderTransform);
            var angle = turn.Angle;
            await Task.Delay(120);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(8);
            await Settle(window);
            Assert.NotEqual(angle, turn.Angle);

            // While the rail is hidden it stands beside the title bar's gear.
            var titleBarUpdate = view.FindControl<Button>("TitleBarUpdateButton")!;
            Assert.False(titleBarUpdate.IsEffectivelyVisible);
            model.UpdateWindowWidth(700);
            await Settle(window);
            Assert.False(update.IsEffectivelyVisible);
            Assert.True(titleBarUpdate.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task The_Workspaces_menu_hides_and_shows_the_sidebar() => RunAsync(async () =>
    {
        using var model = WorkspaceOrderHeadlessTests.CreateModel(out var catalog);
        var (view, window, _) = Show(model);
        // The shell's part, as the main window does it.
        view.ToggleSidebarRequested += (_, _) => model.ShowWorkspacesPanel = !model.ShowWorkspacesPanel;
        try
        {
            Assert.True(model.IsWorkspaceRailVisible);
            var button = view.FindControl<Button>("WorkspacesMenuButton")!;
            var flyout = Assert.IsType<DynamicMenuFlyout>(button.Flyout);

            await ChooseSidebarItem(WorkspaceView.HideSidebarHeader);
            await Published(() => !model.ShowWorkspacesPanel);
            Assert.False(model.IsWorkspaceRailVisible);

            await ChooseSidebarItem(WorkspaceView.ShowSidebarHeader);
            await Published(() => model.ShowWorkspacesPanel);
            Assert.True(model.IsWorkspaceRailVisible);

            // Too narrow a window hides the rail whatever the switch says,
            // so the switch has nothing to do there.
            model.UpdateWindowWidth(700);
            await Settle(window);
            flyout.ShowAt(button);
            await Settle(window);
            Assert.False(SidebarItem(flyout).IsEnabled);
            flyout.Hide();

            // The choice is saved, and the shell hears of it as the catalog
            // publishes the saved theme back.
            async Task Published(Func<bool> condition)
            {
                var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
                while (!condition())
                {
                    Assert.True(DateTime.UtcNow < deadline, "The sidebar setting was never saved.");
                    await Task.Delay(10);
                    model.AppearanceSettings.ApplyCatalog(((IDefinitionCatalog)(object)catalog).Snapshot);
                    await Settle(window);
                }
            }

            async Task ChooseSidebarItem(string header)
            {
                var center = Center(button, window);
                window.MouseDown(center, MouseButton.Left);
                window.MouseUp(center, MouseButton.Left);
                await Settle(window);
                Assert.True(flyout.IsOpen);
                var item = SidebarItem(flyout);
                Assert.Equal(header, item.Header);
                Assert.True(item.IsEnabled);
                var root = TopLevel.GetTopLevel(item)!;
                var at = Center(item, root);
                root.MouseDown(at, MouseButton.Left);
                root.MouseUp(at, MouseButton.Left);
                await Settle(window);
                Assert.False(flyout.IsOpen);
            }
        }
        finally { window.Close(); }
    });

    private static MenuItem SidebarItem(MenuFlyout flyout)
    {
        var presenter = Assert.IsType<MenuFlyoutPresenter>(flyout.Popup.Child);
        var item = Assert.IsType<MenuItem>(presenter.GetRealizedContainers().Last());
        Assert.True(item.IsEffectivelyVisible && item.Bounds.Height > 0, $"item={item.Bounds}");
        return item;
    }

    private static MenuItem[] DrawnWorkspaceItems(MenuFlyout flyout, MainWindowViewModel model)
    {
        var presenter = Assert.IsType<MenuFlyoutPresenter>(flyout.Popup.Child);
        // One row per workspace, a separator, Terminate Workspace, a
        // separator, and the sidebar's switch.
        Assert.Equal(model.Workspaces.Count + 4, presenter.ItemCount);
        Assert.True(presenter.Bounds.Width >= 120, $"presenter={presenter.Bounds}");
        var items = presenter.GetRealizedContainers().OfType<MenuItem>()
            .Where(item => item.DataContext is LauncherWorkspaceViewModel)
            .ToArray();
        Assert.Equal(model.Workspaces, items.Select(item => item.DataContext));
        Assert.All(items, item => Assert.True(
            item.IsEffectivelyVisible && item.Bounds.Width > 100 && item.Bounds.Height > 0,
            $"item={item.Bounds}"));
        return items;
    }

    private sealed class FoundUpdate : IApplicationUpdateService
    {
        private static readonly DistributionIdentity Direct = new(
            DistributionSource.GitHubRelease,
            ApplicationUpdateStrategy.Velopack,
            "osx-arm64-stable");

        public event EventHandler<ApplicationUpdateSnapshot>? Changed;

        public ApplicationUpdateSnapshot Snapshot { get; private set; } =
            new(Direct, ApplicationUpdateStage.Idle);

        public void Find(string version)
        {
            Snapshot = new(Direct, ApplicationUpdateStage.Available, version);
            Changed?.Invoke(this, Snapshot);
        }

        public void Download(string version, int progress)
        {
            Snapshot = new(Direct, ApplicationUpdateStage.Downloading, version, DownloadProgress: progress);
            Changed?.Invoke(this, Snapshot);
        }

        public Task CheckAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task DownloadAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RestartToApplyAsync() => Task.CompletedTask;
    }

    private static (WorkspaceView View, Window Window, List<object?> Opened) Show(MainWindowViewModel model)
    {
        var view = new WorkspaceView { DataContext = model };
        var opened = new List<object?>();
        view.OpenWorkspaceRequested += (sender, _) => opened.Add((sender as Control)?.DataContext);
        var window = new Window { Width = 1000, Height = 700, Content = view, DataContext = model };
        window.Show();
        window.UpdateLayout();
        return (view, window, opened);
    }

    private static Point Center(Control control, Visual relativeTo) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), relativeTo)!.Value;

    private static async Task Settle(Window window)
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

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
}
