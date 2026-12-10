using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;

namespace Asura.App.Views;

/// <summary>
/// The workspace's network route menu in the title bar: what the route is
/// doing, the routes this workspace offers with the one in use checked,
/// then turning the route on or off and the way to Settings.
///
/// It used to be a popover of button rows with a checkmark drawn beside the
/// chosen one. Arrow keys did not walk it, type-select did not find a
/// route, and VoiceOver heard buttons rather than a choice.
/// </summary>
public sealed partial class WorkspaceView
{
    internal static string NetworkSettingsHeader => ConnectionsText.NetworkSettingsMenuItem;
    internal static string ReopenSignInHeader => ConnectionsText.ReopenSignInMenuItem;

    private void OnWorkspaceNetworkMenuOpening(object? sender, EventArgs e)
    {
        _ = e;
        if (sender is not DynamicMenuFlyout menu)
        {
            return;
        }

        // The button's tag carries the workspace's route control, as the
        // Workspaces menu's carries the workspace list.
        menu.ReplaceItems(WorkspaceNetworkButton.Tag is WorkspaceNetworkControlViewModel network
            ? BuildWorkspaceNetworkMenu(network)
            : []);
    }

    internal IReadOnlyList<Control> BuildWorkspaceNetworkMenu(WorkspaceNetworkControlViewModel network)
    {
        ArgumentNullException.ThrowIfNull(network);
        var items = new List<Control>();

        // What the route is doing, as a line that cannot be chosen. A menu
        // has no room for a paragraph, and the state is what the title bar
        // mark already shows; the detail stays in the button's tooltip.
        var status = new MenuItem
        {
            Header = network.StateLabel + " · " + network.StatusText,
            IsEnabled = false,
        };
        AutomationProperties.SetName(status, ConnectionsText.WorkspaceNetworkStatusName(network.StatusText));
        items.Add(status);
        if (network.CanReopenSignIn)
        {
            // After switching accounts on the page, the same sign-in can be
            // finished without starting the connection over.
            var reopen = new MenuItem { Header = ReopenSignInHeader };
            AutomationProperties.SetName(reopen, ConnectionsText.ReopenSignInName);
            reopen.Click += OnReopenNetworkSignInClick;
            items.Add(reopen);
        }
        if (network.IsKillSwitchEnabled)
        {
            var killSwitch = new MenuItem
            {
                Header = ConnectionsText.KillSwitchOnMenuItem,
                IsEnabled = false,
            };
            // The line is disabled because it states a fact rather than
            // offering a choice; its explanation must still show on hover.
            ToolTip.SetTip(killSwitch, ConnectionsText.KillSwitchOnTooltip);
            ToolTip.SetShowOnDisabled(killSwitch, true);
            AutomationProperties.SetHelpText(killSwitch, ConnectionsText.KillSwitchOnTooltip);
            items.Add(killSwitch);
        }

        items.Add(new Separator());
        foreach (var connection in network.Connections)
        {
            var item = new MenuItem
            {
                Header = connection.Name,
                DataContext = connection,
                ToggleType = MenuItemToggleType.Radio,
                GroupName = "WorkspaceNetworkRoute",
                // The route in use as the menu opens; choosing another closes
                // the menu, and the next opening reads the choice again.
                IsChecked = connection.IsSelected,
            };
            ToolTip.SetTip(item, connection.Kind);
            AutomationProperties.SetName(item, ConnectionsText.UseRouteName(connection.Name));
            item.Click += OnWorkspaceNetworkConnectionClick;
            items.Add(item);
        }

        if (network.Connections.Count == 0)
        {
            items.Add(new MenuItem
            {
                Header = ConnectionsText.NoRoutesOfferedMenuItem,
                IsEnabled = false,
            });
        }

        items.Add(new Separator());
        var toggle = new MenuItem
        {
            Header = network.IsNetworkingEnabled ? CommonText.TurnOff : CommonText.Connect,
            IsEnabled = network.CanToggle,
        };
        AutomationProperties.SetName(
            toggle,
            network.IsNetworkingEnabled
                ? ConnectionsText.TurnOffWorkspaceRouteName
                : ConnectionsText.ConnectWorkspaceRouteName);
        toggle.Click += OnWorkspaceNetworkToggleClick;
        items.Add(toggle);

        var manage = new MenuItem { Header = NetworkSettingsHeader };
        AutomationProperties.SetName(manage, ConnectionsText.OpenNetworkingSettingsName);
        manage.Click += OnNetworkingSettingsClick;
        items.Add(manage);
        return items;
    }

    private void OnReopenNetworkSignInClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        WorkspaceNetworkSignInReopenRequested?.Invoke(sender, e);
}
