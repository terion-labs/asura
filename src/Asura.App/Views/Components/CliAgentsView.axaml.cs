using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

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

    private void OnPin(object? sender, RoutedEventArgs args)
    {
        if (sender is not Button { DataContext: CliAgentRow row } pin || Model is not { } model)
        {
            return;
        }

        var focused = pin.IsFocused;
        model.RefreshCliAgents();
        if (focused && !pin.IsFocused)
        {
            // Moving an item can rebuild its template. Keep the same action
            // focused so the next key press still addresses this session.
            Dispatcher.UIThread.Post(() => Rows.ContainerFromItem(row)?
                .GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => string.Equals(button.Name, pin.Name, StringComparison.Ordinal))?.Focus(),
                DispatcherPriority.Loaded);
        }
    }

    private void OnRename(object? sender, RoutedEventArgs args)
    {
        if (sender is Button { Tag: TextBox editor, DataContext: CliAgentRow row })
        {
            editor.Text = row.Label;
            editor.IsVisible = true;
            editor.Focus();
            editor.SelectAll();
        }
    }

    private void OnRenameKeyDown(object? sender, KeyEventArgs args)
    {
        if (sender is TextBox editor && args.Key is Key.Escape or Key.Enter)
        {
            args.Handled = true;
            FinishRename(editor, args.Key == Key.Enter);
            (editor.Tag as Button)?.Focus();
        }
    }

    private void OnRenameLostFocus(object? sender, RoutedEventArgs args)
    {
        if (sender is TextBox editor)
        {
            FinishRename(editor, save: true);
        }
    }

    private void FinishRename(TextBox editor, bool save)
    {
        if (!editor.IsVisible)
        {
            return;
        }

        editor.IsVisible = false;
        if (save && editor.DataContext is CliAgentRow row && Model?.IsCurrentAgent(row) == true
            && !string.Equals(editor.Text?.Trim(), row.Label, StringComparison.Ordinal))
        {
            row.Name = editor.Text?.Trim();
            Model.RefreshCliAgents();
        }
    }

    private void OnSessionMenuOpening(object? sender, EventArgs args)
    {
        if (sender is not DynamicMenuFlyout { Target.DataContext: CliAgentRow row } menu
            || Model is not { } model || !model.IsCurrentAgent(row))
        {
            return;
        }

        var items = new List<Control>();
        if (row.HasUnseen)
        {
            var seen = new MenuItem { Header = ShellText.CliSeen };
            seen.Click += (_, _) =>
            {
                if (model.IsCurrentAgent(row))
                {
                    row.MarkSeen();
                    model.RefreshActivity();
                    model.RefreshCliAgents();
                }
            };
            items.Add(seen);
        }

        var source = model.OpenWorkspaces.FirstOrDefault(workspace =>
            workspace.Tabs.Any(tab => tab.Panels.Contains(row.Panel)));
        if (source is not null && (source.Tabs.Count > 1
            || source.Tabs.Any(tab => tab.Panels.Count > 1 && tab.Panels.Contains(row.Panel))))
        {
            var move = new MenuItem { Header = ShellText.TabMenuMoveToWorkspace };
            foreach (var destination in model.OpenWorkspaces.Where(workspace =>
                workspace != source && MainWindowViewModel.SharesExecutionScope(source, workspace)))
            {
                var option = new MenuItem { Header = destination.Name };
                option.Click += async (_, _) => await ActAsync(row, ActionKind.Move, destination);
                move.Items.Add(option);
            }

            if (move.Items.Count > 0)
            {
                items.Add(move);
            }
        }

        if (row.Panel.HasObservedActiveSession && row.Panel.SessionRequest is { Launch.MultiplexerSession: null })
        {
            var interrupt = new MenuItem { Header = WorkspacesText.CommandSendInterrupt };
            interrupt.Click += async (_, _) => await ActAsync(row, ActionKind.Interrupt);
            items.Add(interrupt);
        }

        if (items.Count > 0)
        {
            items.Add(new Separator());
        }

        var close = new MenuItem { Header = CommonText.Close };
        close.Click += async (_, _) => await ActAsync(row, ActionKind.Close);
        items.Add(close);
        menu.ReplaceItems(items);
    }

    private async void OnFocus(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: CliAgentRow row })
        {
            await ActAsync(row, ActionKind.Focus);
        }
    }

    private enum ActionKind
    {
        Focus,
        Move,
        Interrupt,
        Close,
    }

    private async Task ActAsync(CliAgentRow row, ActionKind action, RuntimeWorkspaceViewModel? destination = null)
    {
        if (Model is not { } model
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
