using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.App.Views.Components;
using Asura.Application;
using Asura.Core;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Theory]
    [InlineData("command")]
    [InlineData("plus")]
    [InlineData("palette")]
    public Task New_tab_opens_one_chooser_without_starting_a_terminal(string route) =>
        RunLauncherAsync(async (window, model, recorder) =>
        {
            var workspace = model.RuntimeWorkspace!;
            var previous = workspace.ActiveTab!;
            var previousPanels = previous.Panels.ToArray();
            var tabs = workspace.Tabs.Count;
            var terminals = recorder.TerminalSessionEnsures.Count;
            switch (route)
            {
                case "command":
                    await window.ExecuteCommandAsync(BuiltInCommands.NewTab);
                    break;
                case "plus":
                    var plus = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                        button => button.IsEffectivelyVisible && button.Name == "AddTabButton");
                    plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    break;
                case "palette":
                    ChoosePaletteResult(window, model, result =>
                        result.Target is LauncherSearchTarget.Command command && command.Id == BuiltInCommands.NewTab);
                    break;
            }

            await WaitForAsync(() => workspace.ActiveTab != previous || model.OperationError is not null);
            Assert.Null(model.OperationError);
            Assert.False(model.IsCommandPaletteVisible);
            Assert.Equal(tabs + 1, workspace.Tabs.Count);
            Assert.IsType<PanelPlaceholderViewModel>(Assert.Single(workspace.ActiveTab!.Panels));
            Assert.Equal(previousPanels, previous.Panels);
            Assert.Equal(terminals, recorder.TerminalSessionEnsures.Count);
        });

    [Theory]
    [InlineData(PanelKind.DatabaseViewer)]
    [InlineData(PanelKind.FileViewer)]
    [InlineData(PanelKind.Statistics)]
    public Task Palette_new_tab_preserves_the_existing_split(PanelKind kind) =>
        RunLauncherAsync(async (window, model, _) =>
        {
            var workspace = model.RuntimeWorkspace!;
            var previous = workspace.ActiveTab!;
            var panels = previous.Panels.ToArray();
            var tabs = workspace.Tabs.Count;
            Assert.True(panels.Length > 1);
            ChoosePaletteResult(window, model, result =>
                result.Target is LauncherSearchTarget.CreatePanel create && create.Kind == kind);

            await WaitForAsync(() => workspace.ActiveTab != previous || model.OperationError is not null);
            Assert.Null(model.OperationError);
            Assert.False(model.IsCommandPaletteVisible);
            Assert.Equal(tabs + 1, workspace.Tabs.Count);
            var added = workspace.ActiveTab!;
            Assert.NotEqual(previous.Id, added.Id);
            var panel = Assert.Single(added.Panels);
            Assert.Equal(kind, panel.Kind);
            Assert.Same(panel, added.ActivePanel);
            Assert.Contains(previous, workspace.Tabs);
            Assert.Equal(panels, previous.Panels);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task Launcher_rows_open_the_requested_workspace(bool placeholder, bool fromHistory) =>
        RunLauncherAsync(async (window, model, _) =>
        {
            var previous = model.RuntimeWorkspace!;
            var now = DateTimeOffset.UnixEpoch.AddMinutes(5);
            var recent = new RecentSessionHistoryItemViewModel(
                new RecentSessionRecord(
                    new SessionId("recent-second-workspace"),
                    new DefinitionKey(WorkspaceDefinition.Kind, SecondWorkspaceId.Value),
                    PanelKind.Terminal,
                    "Recent workspace",
                    now.AddMinutes(-2),
                    now.AddMinutes(-1),
                    RecentSessionOutcome.GracefullyClosed),
                CanOpen: true,
                now);
            model.HistorySessions.Add(recent);
            model.HistorySearchQuery = "Recent workspace";
            if (placeholder)
            {
                Assert.True(await model.AddLauncherTabAsync());
            }
            else
            {
                var tab = previous.ActiveTab!;
                foreach (var panel in tab.Panels.ToArray())
                {
                    Assert.True(tab.FloatPanel(panel.Id));
                }
            }

            window.UpdateLayout();
            await WaitForAsync(() => window.GetVisualDescendants().OfType<LauncherView>()
                .Any(view => view.IsEffectivelyVisible));
            window.UpdateLayout();
            var launcher = Assert.Single(window.GetVisualDescendants().OfType<LauncherView>(),
                view => view.IsEffectivelyVisible);
            if (fromHistory)
            {
                var row = Assert.Single(launcher.GetVisualDescendants().OfType<Button>(),
                    button => ReferenceEquals(button.DataContext, recent));
                Assert.True(row.Focus(NavigationMethod.Tab));
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            }
            else
            {
                var tile = Assert.Single(launcher.GetVisualDescendants().OfType<WorkspaceRailTile>(),
                    item => item.DataContext is LauncherWorkspaceViewModel workspace && workspace.Id == SecondWorkspaceId);
                var open = Assert.Single(tile.GetVisualDescendants().OfType<Button>(), button => button.Name == "PART_Open");
                open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            await WaitForAsync(() => model.RuntimeWorkspace != previous || model.OperationError is not null);
            Assert.Null(model.OperationError);
            Assert.True(model.TryGetWorkspaceDefinitionId(model.RuntimeWorkspace!.Id, out var opened));
            Assert.Equal(SecondWorkspaceId, opened);
        });

    [Fact]
    public Task Palette_finds_a_live_panel_across_workspaces_without_creating_a_tab() =>
        RunLauncherAsync(async (window, model, _) =>
        {
            var workspace = model.RuntimeWorkspace!;
            var tab = workspace.Tabs.Single(item => item.DisplayTitle == "Beta");
            var panel = Assert.Single(tab.Panels);
            Assert.Equal(PanelKind.Statistics, panel.Kind);
            var tabs = workspace.Tabs.ToArray();
            var target = new LauncherSearchTarget.OpenPanel(workspace.Id, tab.Id, panel.Id);
            var originalDock = DockForTab();

            Assert.True(await model.OpenWorkspaceAsync(SecondWorkspaceId));
            var other = model.RuntimeWorkspace!;
            Assert.NotSame(workspace, other);
            var otherTabs = other.Tabs.ToArray();
            Assert.False(await model.ActivateLauncherPanelAsync(
                target with { TabId = other.ActiveTab!.Id }, CancellationToken.None));
            Assert.Same(other, model.RuntimeWorkspace);

            ChoosePaletteResult(window, model, result => result.Target == target, "stat   BETA");
            await WaitForAsync(() => !model.IsCommandPaletteVisible);
            Assert.Same(workspace, model.RuntimeWorkspace);
            Assert.Same(tab, workspace.ActiveTab);
            Assert.Same(panel, model.ActivePanel);
            await WaitForAsync(() => window.FocusManager?.GetFocusedElement() is Control focused
                && ReferenceEquals(focused.DataContext, panel));
            Assert.Equal(tabs, workspace.Tabs);
            Assert.Equal(otherTabs, other.Tabs);
            Assert.Same(originalDock, DockForTab());

            RuntimeDockControl DockForTab() => Assert.Single(
                window.GetVisualDescendants().OfType<RuntimeDockControl>(),
                dock => ReferenceEquals(dock.RuntimeTab, tab));
        }, multipleWorkspaces: true);

    private static void ChoosePaletteResult(
        MainWindow window,
        MainWindowViewModel model,
        Predicate<LauncherSearchResultViewModel> match,
        string query = "")
    {
        window.ShowCommandPalette();
        model.LauncherSearchQuery = query;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var selected = Assert.Single(model.LauncherSearchResults, match);
        Assert.True(selected.IsAvailable, selected.UnavailableReason);
        model.SelectedLauncherSearchResult = selected;
        var search = Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
            item => item.Name == "CommandSearchBox");
        Assert.True(search.Focus(NavigationMethod.Tab));
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
    }
}
