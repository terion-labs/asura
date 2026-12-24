using Asura.App.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Asura.App.Views;

public sealed partial class WorkspaceView
{
    internal static void RequestCredentials(Control source, Control? invoker = null)
    {
        if (source.DataContext is RuntimePanelViewModel panel)
        {
            source.FindAncestorOfType<WorkspaceView>()?.CredentialsDrawer.Show(invoker is { IsEffectivelyVisible: true } ? invoker : source, panel);
        }
    }

    private void OnCredentialsClick(object? sender, RoutedEventArgs args)
    {
        if (CredentialsDrawer.IsVisible)
        {
            CredentialsDrawer.Dismiss();
        }
        else
        {
            CredentialsDrawer.Show(WorkspaceCredentialsButton);
        }
    }
}
