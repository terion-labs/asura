using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    /// <summary>
    /// A view model with the runtime-graph workspace open, for main window
    /// tests that run in their own class. Its Settings read desktop
    /// automation from <paramref name="agentDesktopSessionHost"/>, or show it
    /// Unavailable without one.
    /// </summary>
    internal static async Task<MainWindowViewModel> CreateViewModelWithOpenWorkspaceAsync(
        IAgentDesktopSessionHost? agentDesktopSessionHost = null)
    {
        var (client, _) = CreateSessionClient();
        var viewModel = CreateViewModel(
            client,
            CreateCatalogSnapshot(),
            agentDesktopSessionHost: agentDesktopSessionHost);
        try
        {
            Assert.True(await viewModel.OpenWorkspaceAsync(WorkspaceId));
            return viewModel;
        }
        catch
        {
            viewModel.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Palette rows read the same facts as the menu bar, so Edit rows follow
    /// the focused element, and show the menu's shortcut when the keymap has none.
    /// </summary>
    [Fact]
    public async Task Command_palette_rows_read_the_window_facts_and_show_menu_shortcuts()
    {
        var (client, _) = CreateSessionClient();
        using var viewModel = CreateViewModel(client, CreateCatalogSnapshot());
        Assert.True(await viewModel.OpenWorkspaceAsync(WorkspaceId));
        var canCopy = false;
        viewModel.CommandInvocationSource = () => new CommandInvocation(
            viewModel.ActiveCommandContexts,
            state: [new(CommandStates.CanCopy, canCopy)]);

        viewModel.ShowOverlay(ShellOverlay.CommandPalette);
        viewModel.LauncherSearchQuery = "edit.copy";
        Assert.False(CopyRow().IsAvailable);

        canCopy = true;
        viewModel.LauncherSearchQuery = "edit.cop";
        Assert.True(CopyRow().IsAvailable);
        if (OperatingSystem.IsMacOS())
        {
            // The palette shows shortcuts in the one display format the menus use.
            Assert.Equal("⌘C", CopyRow().TrailingText);
        }

        LauncherSearchResultViewModel CopyRow() =>
            Assert.Single(
                viewModel.LauncherSearchResults,
                item => item.Target is LauncherSearchTarget.Command command
                    && command.Id == BuiltInCommands.EditCopy);
    }

    /// <summary>
    /// In another language a command is found by its title in that language
    /// and by its English one, and the row shows the title in that language.
    /// The registry is built once per process, in the language the test
    /// assembly starts in, so these use invocation titles, which are read
    /// when the row is built, as every title is in the app.
    /// </summary>
    [Theory]
    [InlineData("linkes panel", "panel.focus", "Linkes Panel fokussieren")]
    [InlineData("focus panel left", "panel.focus", "Linkes Panel fokussieren")]
    [InlineData("rechtes panel", "panel.focus", "Rechtes Panel fokussieren")]
    [InlineData("focus panel right", "panel.focus", "Rechtes Panel fokussieren")]
    public async Task Command_palette_finds_a_command_by_its_localized_or_English_title(
        string query,
        string commandId,
        string shownTitle)
    {
        // Built before the language changes, so the other tests keep the
        // titles they expect whichever test runs first.
        _ = BuiltInCommands.Registry;
        using var culture = new CultureScope("de");
        var (client, _) = CreateSessionClient();
        using var viewModel = CreateViewModel(client, CreateCatalogSnapshot());
        Assert.True(await viewModel.OpenWorkspaceAsync(WorkspaceId));

        viewModel.ShowOverlay(ShellOverlay.CommandPalette);
        viewModel.LauncherSearchQuery = query;

        Assert.Contains(
            viewModel.LauncherSearchResults,
            item => item.Target is LauncherSearchTarget.Command command
                && string.Equals(command.Id.Value, commandId, StringComparison.Ordinal)
                && string.Equals(item.Title, shownTitle, StringComparison.Ordinal));
    }
}
