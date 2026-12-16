using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Asura.App.Views.Components;

public sealed partial class CliAgentsView : UserControl
{
    public CliAgentsView()
    {
        InitializeComponent();
        Rows.GotFocus += (_, _) => Model?.IsInteractingWithCliRow = true;
        Rows.LostFocus += (_, _) => Model?.IsInteractingWithCliRow = false;
        DetachedFromVisualTree += (_, _) => Model?.IsInteractingWithCliRow = false;
    }

    private MainWindowViewModel? Model => DataContext as MainWindowViewModel;

    private void OnFilterOpening(object? sender, EventArgs args)
    {
        if (sender is not DynamicMenuFlyout menu || Model is not { } model)
        {
            return;
        }

        var items = new List<Control>();
        foreach (var (name, index) in model.CliFilters.Select((label, position) => (label, position)))
        {
            var item = new MenuItem
            {
                Header = name,
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = model.CliFilter == index,
            };
            item.Click += (_, _) => model.CliFilter = index;
            items.Add(item);
        }

        var priority = new MenuItem
        {
            Header = AgentText.ServiceTierPriority,
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = model.CliByPriority,
        };
        priority.Click += (_, _) => model.CliByPriority = priority.IsChecked;
        items.Add(new Separator());
        items.Add(priority);
        menu.ReplaceItems(items);
    }

    private void OnDismiss(object? sender, RoutedEventArgs args) => Model?.ShowCliAgents = false;

    private void OnInclude(object? sender, RoutedEventArgs args) => Model?.IncludeCurrentTerminal();

    private void OnNew(object? sender, RoutedEventArgs args)
    {
        if (Model is not { } model)
        {
            return;
        }

        LaunchForm.IsVisible = !LaunchForm.IsVisible;
        if (LaunchForm.IsVisible)
        {
            var panel = model.ActivePanel as TerminalRuntimePanelViewModel;
            Connection.SelectedItem = model.Connections.FirstOrDefault(item => item.Id == panel?.ConnectionId)
                ?? model.Connections.FirstOrDefault(item => item.CanOpen);
            Executable.Text = "codex";
            Arguments.Clear();
            DirectoryInput.Clear();
            Executable.Focus();
        }
    }

    private void OnCodex(object? sender, RoutedEventArgs args) => Executable.Text = "codex";

    private void OnClaude(object? sender, RoutedEventArgs args) => Executable.Text = "claude";

    private void OnCancel(object? sender, RoutedEventArgs args) => LaunchForm.IsVisible = false;

    private async void OnTab(object? sender, RoutedEventArgs args) => await LaunchAsync(split: false);

    private async void OnSplit(object? sender, RoutedEventArgs args) => await LaunchAsync(split: true);

    private async Task LaunchAsync(bool split)
    {
        if (Model is not { } model || !LaunchForm.IsEnabled)
        {
            return;
        }

        LaunchForm.IsEnabled = false;
        try
        {
            if (await model.LaunchCliAgentAsync(Connection.SelectedItem as LauncherConnectionViewModel,
                Executable.Text?.Trim() ?? string.Empty, Arguments.Text ?? string.Empty,
                DirectoryInput.Text ?? string.Empty, split))
            {
                Arguments.Clear();
                LaunchForm.IsVisible = false;
                FocusTerminal();
            }
        }
        catch (OperationCanceledException)
        {
            // Window closed while the connection was being prepared.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            model.SetError(ShellText.CliInvalid);
        }
        finally
        {
            LaunchForm.IsEnabled = true;
        }
    }

    private void FocusTerminal()
    {
        if (TopLevel.GetTopLevel(this) is IShellCommandPresentation presentation)
        {
            Dispatcher.UIThread.Post(presentation.FocusActivePanel, DispatcherPriority.Background);
        }
    }

    private async void OnNext(object? sender, RoutedEventArgs args)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow window)
        {
            await window.ExecuteCommandAsync(BuiltInCommands.NextCliAgent);
        }
    }

    private void OnSeen(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: CliAgentRow row } && Model?.IsCurrentAgent(row) == true)
        {
            row.MarkSeen();
            Model.RefreshActivity();
            Model.RefreshCliAgents();
        }
    }

    private async void OnFocus(object? sender, RoutedEventArgs args) => await ActAsync(sender, ActionKind.Focus);

    private async void OnInterrupt(object? sender, RoutedEventArgs args) => await ActAsync(sender, ActionKind.Interrupt);

    private async void OnClose(object? sender, RoutedEventArgs args) => await ActAsync(sender, ActionKind.Close);

    private async void OnMove(object? sender, SelectionChangedEventArgs args)
    {
        if (sender is ComboBox { SelectedItem: RuntimeWorkspaceViewModel destination } selector)
        {
            selector.SelectedIndex = -1;
            await ActAsync(sender, ActionKind.Move, destination);
        }
    }

    private enum ActionKind
    {
        Focus,
        Move,
        Interrupt,
        Close,
    }

    private async Task ActAsync(object? sender, ActionKind action, RuntimeWorkspaceViewModel? destination = null)
    {
        if (sender is not Control { DataContext: CliAgentRow row } || Model is not { } model
            || TopLevel.GetTopLevel(this) is not MainWindow window)
        {
            return;
        }

        try
        {
            var request = row.Panel.SessionRequest;
            if (!await model.FocusCliAgentAsync(row))
            {
                return;
            }

            FocusTerminal();
            if (action == ActionKind.Focus || request is null || !ReferenceEquals(request, row.Panel.SessionRequest))
            {
                return;
            }

            if (action == ActionKind.Move && destination is not null)
            {
                var index = model.OpenWorkspaces.IndexOf(destination);
                if (model.RuntimeWorkspace?.ActiveTab?.Panels.Count == 1)
                {
                    await model.MoveActiveTabToWorkspaceAsync(index);
                }
                else
                {
                    await model.MoveActivePanelToWorkspaceAsync(index);
                }
            }
            else if (action == ActionKind.Close)
            {
                await window.ExecuteCommandAsync(BuiltInCommands.ClosePanel);
            }
            else if (action == ActionKind.Interrupt && row.Panel.HasObservedActiveSession
                && request.Launch.MultiplexerSession is null)
            {
                var prompt = row.Session.Snapshot.PromptRevision;
                var confirmation = new ConfirmationDialog(new ConfirmationDialogOptions
                {
                    Heading = WorkspacesText.CommandSendInterrupt,
                    Detail = row.Path,
                    ConfirmLabel = WorkspacesText.CommandSendInterrupt,
                    Intent = ConfirmationIntent.Destructive,
                });
                if (await confirmation.ShowAsync(window)
                    && ReferenceEquals(model.ActivePanel, row.Panel)
                    && ReferenceEquals(request, row.Panel.SessionRequest)
                    && row.Panel.HasObservedActiveSession && model.IsCurrentAgent(row)
                    && prompt == row.Session.Snapshot.PromptRevision)
                {
                    await window.InterruptCliTerminalAsync(request);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The session or the window closed during navigation.
        }
        catch (InvalidOperationException)
        {
            model.SetError(ShellText.CommandUnavailable);
        }
    }
}
