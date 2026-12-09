using Asura.App.ViewModels;
using Asura.Core;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views.SettingsPages;

public sealed partial class NetworkingSettingsPageView : UserControl
{
    public NetworkingSettingsPageView()
    {
        InitializeComponent();
        SettingsView.FollowListSelection(ProfileList, DeleteProfileButton);
    }

    private NetworkSettingsViewModel? ViewModel => DataContext as NetworkSettingsViewModel;

    private async void OnAddProfileClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ViewModel is { } viewModel && TopLevel.GetTopLevel(this) is Window owner)
        {
            await NetworkConnectionEditorDialog.AddAsync(viewModel, owner: null, owner);
        }
    }

    private async void OnEditProfileClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (ViewModel is { } viewModel
            && sender is Control { DataContext: NetworkConnectionProfileItemViewModel item }
            && TopLevel.GetTopLevel(this) is Window owner)
        {
            await NetworkConnectionEditorDialog.EditAsync(viewModel, item, owner);
        }
    }

    private async void OnDeleteProfileClick(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (ViewModel is { } viewModel
            && sender is Control { DataContext: NetworkConnectionProfileItemViewModel item }
            && TopLevel.GetTopLevel(this) is Window owner)
        {
            await NetworkConnectionEditorDialog.DeleteAsync(viewModel, item, owner);
        }
    }

    /// <summary>
    /// Fills a route's Move to Workspace with the workspaces as they are
    /// now. With no workspace to move to, the item is left out instead of
    /// opening empty.
    /// </summary>
    private void OnProfileMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _ = e;
        if (sender is not ContextMenu menu
            || ViewModel is not { } viewModel
            || menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.Tag is "MoveToWorkspace")
                is not { } move)
        {
            return;
        }

        var route = (menu.DataContext ?? menu.PlacementTarget?.DataContext)
            as NetworkConnectionProfileItemViewModel;
        move.Items.Clear();
        move.IsVisible = route is not null && viewModel.MoveTargets.Count > 0;
        if (route is null)
        {
            return;
        }

        foreach (var workspace in viewModel.MoveTargets)
        {
            var target = new MenuItem { Header = GitMenuText.Literal(workspace.Name) };
            var owner = workspace.Id;
            target.Click += (_, _) => Move(route, owner);
            move.Items.Add(target);
        }
    }

    private async void Move(NetworkConnectionProfileItemViewModel route, WorkspaceId owner)
    {
        if (ViewModel is { } viewModel)
        {
            await viewModel.MoveProfileAsync(route, owner, CancellationToken.None);
        }
    }
}
