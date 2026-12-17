using System.ComponentModel;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views.Components;

public sealed partial class CliAgentsView
{
    private MainWindowViewModel? _launcher;
    private CancellationTokenSource? _selection;
    private IReadOnlySet<string>? _available;
    private IReadOnlyList<CliAgentChoice> _choices = [];
    private CliAgentProfile? _editing;

    private void OnNew(object? sender, RoutedEventArgs args)
    {
        if (LaunchForm.IsVisible)
        {
            CloseLauncher();
            return;
        }

        if (Model is not { } model)
        {
            return;
        }

        LaunchForm.IsVisible = true;
        _launcher = model;
        model.PropertyChanged += OnLauncherContextChanged;
        var targets = model.Connections.Where(item => item is { CanOpen: true, Family: SavedConnectionFamily.Terminal }).ToList();
        var active = model.ActivePanel as TerminalRuntimePanelViewModel;
        Connection.ItemsSource = targets;
        Connection.SelectedItem = targets.FirstOrDefault(item => item.Id == active?.ConnectionId) ?? targets.FirstOrDefault();
        Connection.IsEnabled = targets.Count > 1;
        if (targets.Count == 0)
        {
            SetLaunchNotice(ShellText.MainConnectionUnavailableOnPlatform);
        }

        LaunchSearch.Focus();
    }

    private void OnLauncherContextChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (string.Equals(args.PropertyName, nameof(MainWindowViewModel.RuntimeWorkspace), StringComparison.Ordinal) || _launcher?.ShowCliAgents == false)
        {
            CloseLauncher();
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs args) => CloseLauncher();

    private void CloseLauncher()
    {
        if (_launcher is null)
        {
            return;
        }

        _launcher.PropertyChanged -= OnLauncherContextChanged;
        _launcher = null;
        CancelSelection();
        LaunchForm.IsVisible = false;
        Connection.ItemsSource = null;
        LaunchSearch.Clear();
        _choices = [];
        AgentChoices.ItemsSource = null;
        ClearEditor();
        SetLaunchNotice(string.Empty);
    }

    private void CancelSelection()
    {
        var selection = _selection;
        _selection = null;
        selection?.Cancel();
        selection?.Dispose();
        _available = null;
    }

    private void OnSelectConnection(object? sender, SelectionChangedEventArgs args)
    {
        if (_launcher is not null)
        {
            ClearEditor();
            _ = RefreshChoicesAsync();
        }
    }

    private async void OnRefreshAgents(object? sender, RoutedEventArgs args) => await RefreshChoicesAsync();

    private async Task RefreshChoicesAsync()
    {
        CancelSelection();
        if (_launcher is not { } model || Connection.SelectedItem is not LauncherConnectionViewModel target)
        {
            return;
        }

        var selection = _selection = new CancellationTokenSource();
        var token = selection.Token;
        _available = model.CachedCliAgents(target);
        SetLaunchNotice(ShellText.CliChecking);
        FilterChoices();
        try
        {
            var loaded = await model.CliRegistry.LoadAsync(token);
            token.ThrowIfCancellationRequested();
            var available = await model.DiscoverCliAgentsAsync(target, token);
            if (selection != _selection)
            {
                return;
            }

            _available = available;
            SetLaunchNotice(!loaded ? ShellText.CliProfileError :
                available is null ? ShellText.CliCheckFailed : string.Empty);
            FilterChoices();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Another selection owns the list.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            if (selection == _selection)
            {
                _available = null;
                SetLaunchNotice(ShellText.CliCheckFailed);
                FilterChoices();
            }
        }
    }

    private void SetLaunchNotice(string text)
    {
        LaunchNotice.Text = text;
        LaunchNotice.IsVisible = text.Length > 0;
    }

    private void OnLaunchSearch(object? sender, TextChangedEventArgs args) => FilterChoices();

    private void FilterChoices()
    {
        if (_launcher is not { } model || Connection.SelectedItem is not LauncherConnectionViewModel target)
        {
            return;
        }

        _choices = CliAgentChoice.Filter(model.CliRegistry.ForConnection(target.Id), _available, LaunchSearch.Text ?? string.Empty);
        AgentChoices.ItemsSource = _choices;
        NoAgents.IsVisible = _choices.Count == 0 && _available is not null;
    }

    private async void OnLauncherKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Escape && !Connection.IsDropDownOpen)
        {
            args.Handled = true;
            if (ProfileEditor.IsVisible)
            {
                ClearEditor();
                LaunchSearch.Focus();
            }
            else
            {
                CloseLauncher();
            }

            return;
        }

        if (ProfileEditor.IsVisible || Connection.IsDropDownOpen || args.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var index = args.Key switch
        {
            Key.Enter when LaunchSearch.IsFocused => 0,
            >= Key.D1 and <= Key.D9 when !LaunchSearch.IsFocused || string.IsNullOrEmpty(LaunchSearch.Text) => args.Key - Key.D1,
            _ => -1,
        };
        if (index >= 0 && index < _choices.Count && _choices[index].Installed)
        {
            args.Handled = true;
            await LaunchChoiceAsync(_choices[index], split: false);
        }
    }

    private void ClearEditor()
    {
        ProfileEditor.IsVisible = false;
        _editing = null;
        ProfileName.Clear();
        Executable.Clear();
        Arguments.Clear();
        DirectoryInput.Clear();
    }

    private void OnAdvanced(object? sender, RoutedEventArgs args)
    {
        if (_selection is null)
        {
            return;
        }

        var definition = (sender as Control)?.DataContext as CliAgentChoice;
        _editing = definition?.Agent.Profile;
        ProfileName.Text = _editing?.Name;
        Executable.Text = definition?.Agent.Executable ?? LaunchSearch.Text?.Trim();
        Arguments.Text = _editing?.Arguments;
        DirectoryInput.Text = _editing?.Directory;
        RemoveProfile.IsVisible = _editing is not null;
        ProfileEditor.IsVisible = true;
        Executable.Focus();
        Executable.SelectAll();
    }

    private void OnBack(object? sender, RoutedEventArgs args)
    {
        ClearEditor();
        LaunchSearch.Focus();
    }

    private async void OnSaveProfile(object? sender, RoutedEventArgs args) => await ChangeProfileAsync(delete: false);

    private async void OnRemoveProfile(object? sender, RoutedEventArgs args)
    {
        if (_editing is not { } profile || TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        var confirm = new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = CommonText.Delete,
            Detail = profile.Name,
            ConfirmLabel = CommonText.Delete,
            Intent = ConfirmationIntent.Destructive,
        });
        if (await confirm.ShowAsync(window) && _editing == profile)
        {
            await ChangeProfileAsync(delete: true);
        }
    }

    private async Task ChangeProfileAsync(bool delete)
    {
        if (_launcher is not { } model || _selection is not { } selection
            || Connection.SelectedItem is not LauncherConnectionViewModel target || !LaunchForm.IsEnabled)
        {
            return;
        }

        var profile = delete ? _editing! : new CliAgentProfile(_editing?.Id ?? Guid.NewGuid(), target.Id,
            ProfileName.Text?.Trim() ?? string.Empty, Executable.Text?.Trim() ?? string.Empty,
            Arguments.Text ?? string.Empty, DirectoryInput.Text ?? string.Empty);
        LaunchForm.IsEnabled = false;
        try
        {
            if (!await model.CliRegistry.UpdateAsync(profile, delete, selection.Token))
            {
                model.SetError(ShellText.CliProfileError);
                return;
            }

            if (selection == _selection)
            {
                model.RefreshCliAgents();
                ClearEditor();
                LaunchSearch.Clear();
                _ = RefreshChoicesAsync();
            }
        }
        catch (OperationCanceledException) when (selection.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            model.SetError(ShellText.CliProfileError);
        }
        finally
        {
            LaunchForm.IsEnabled = true;
            if (LaunchForm.IsVisible && !ProfileEditor.IsVisible)
            {
                LaunchSearch.Focus();
            }
        }
    }

    private async void OnQuickLaunch(object? sender, RoutedEventArgs args)
    {
        if (sender is Control { DataContext: CliAgentChoice choice } control)
        {
            await LaunchChoiceAsync(choice, control.Classes.Contains("SplitAgent"));
        }
    }

    private async Task LaunchChoiceAsync(CliAgentChoice choice, bool split)
    {
        if (choice.Installed && _choices.Contains(choice))
        {
            var profile = choice.Agent.Profile;
            var arguments = choice.Agent.LaunchArguments((Connection.SelectedItem as LauncherConnectionViewModel)?.Id);
            await LaunchAsync(split, choice.Agent.Executable, arguments, profile?.Directory, profile);
        }
    }

    private async void OnTab(object? sender, RoutedEventArgs args) =>
        await LaunchAsync(false, Executable.Text, Arguments.Text, DirectoryInput.Text);

    private async void OnSplit(object? sender, RoutedEventArgs args) =>
        await LaunchAsync(true, Executable.Text, Arguments.Text, DirectoryInput.Text);

    private async Task LaunchAsync(bool split, string? executable, string? arguments, string? directory,
        CliAgentProfile? profile = null)
    {
        if (_launcher is not { } model || !LaunchForm.IsEnabled || _selection is not { } selection)
        {
            return;
        }

        LaunchForm.IsEnabled = false;
        try
        {
            if (await model.LaunchCliAgentAsync(Connection.SelectedItem as LauncherConnectionViewModel,
                executable?.Trim() ?? string.Empty, arguments ?? string.Empty, directory ?? string.Empty,
                split, profile, selection.Token) && selection == _selection)
            {
                CloseLauncher();
                FocusTerminal();
            }
        }
        catch (OperationCanceledException)
        {
            // The window or connection changed before the terminal was prepared.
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
}
