using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Asura.Git;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views.RuntimePanels;

public sealed partial class GitRuntimePanelView
{
    private async void OnCommitAssistance(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow?.DataContext is not MainWindowViewModel { AgentChat: { } chat } main)
        {
            return;
        }

        var prompt = await viewModel.ComposeCommitAssistanceAsync();
        if (prompt is null)
        {
            return;
        }

        chat.Prompt = string.IsNullOrWhiteSpace(chat.Prompt) ? prompt : chat.Prompt + "\n\n" + prompt;
        main.IsAgentPanelVisible = true;
    }

    private void OnReviewSelection(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow?.DataContext is not MainWindowViewModel { AgentChat: { } chat } main)
        {
            return;
        }

        var scope = viewModel.ReviewScope;
        if (scope is null)
        {
            return;
        }

        var prompt = $"Review {scope} in {viewModel.RepositoryRoot} on {viewModel.ConnectionDisplayName}. Report actionable findings with file paths and line references. Keep the review scoped to these exact revisions. Do not change files, commit, or push.";
        chat.Prompt = string.IsNullOrWhiteSpace(chat.Prompt) ? prompt : chat.Prompt + "\n\n" + prompt;
        main.IsAgentPanelVisible = true;
    }

    private async void OnCustomCommand(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel || OwnerWindow is not { } window)
        {
            return;
        }

        var preferences = await viewModel.ReadGitPreferencesAsync();
        var saved = preferences.CustomCommands;
        Asura.Application.GitCustomCommandDefinition? preset = null;
        if (saved.Count > 0)
        {
            var selection = await ShowGitFormAsync(GitText.CustomCommandPickTitle, GitText.CustomCommandPickAction, GitText.CustomCommandPickDetail,
                new GitWorkflowField("preset", GitText.CustomCommandField, GitText.CustomCommandNewChoice, Choices: [GitText.CustomCommandNewChoice, .. saved.Select(command => command.Name)]));
            if (selection is null)
            {
                return;
            }
            preset = saved.FirstOrDefault(command => string.Equals(command.Name, selection["preset"], StringComparison.Ordinal));
        }

        var values = await ShowGitFormAsync(new GitWorkflowForm(
            GitText.CustomCommandFormTitle,
            GitText.CustomCommandFormDetail(viewModel.ConnectionDisplayName, viewModel.RepositoryRoot),
            new GitWorkflowAction(GitText.CustomCommandRunAction),
            [
                new("name", GitText.CustomCommandSaveAsField, preset?.Name ?? "", Required: false),
                new("executable", GitText.CustomCommandExecutableField, preset?.Executable ?? "git"),
                new("arguments", GitText.CustomCommandArgumentsField, preset is null ? "status" : string.Join("\n", preset.Arguments), Required: false, Multiline: true),
                new("action", GitText.CustomCommandWhenDoneField, GitText.CustomCommandRunChoice, Choices: preset is null ? [GitText.CustomCommandRunChoice, GitText.CustomCommandSaveChoice] : [GitText.CustomCommandRunChoice, GitText.CustomCommandSaveChoice, GitText.CustomCommandDeleteChoice]),
            ])
        {
            // The button says which of the three the choice above it will do.
            ActionFor = current => string.Equals(current.GetValueOrDefault("action"), GitText.CustomCommandSaveChoice, StringComparison.Ordinal)
                ? new GitWorkflowAction(CommonText.Save)
                : string.Equals(current.GetValueOrDefault("action"), GitText.CustomCommandDeleteChoice, StringComparison.Ordinal)
                    ? new GitWorkflowAction(GitText.CustomCommandDeleteAction, IsDestructive: true)
                    : new GitWorkflowAction(GitText.CustomCommandRunAction),
            Validate = current => string.Equals(current["action"], GitText.CustomCommandDeleteChoice, StringComparison.Ordinal)
                ? null
                : GitPreferenceRules.ExecutableError(current["executable"]) is { } problem
                    ? new GitWorkflowFieldError("executable", problem)
                    : null,
        });
        if (values is null)
        {
            return;
        }
        if (string.Equals(values["action"], GitText.CustomCommandDeleteChoice, StringComparison.Ordinal))
        {
            await viewModel.RemoveCustomCommandAsync(preset!.Name);
            return;
        }

        var template = values["arguments"].Length == 0 ? [] : values["arguments"].Split('\n').Select(argument => argument.TrimEnd('\r')).ToArray();
        if (values["name"].Length > 0)
        {
            await viewModel.SaveCustomCommandAsync(new(values["name"], values["executable"], template));
        }
        if (string.Equals(values["action"], GitText.CustomCommandSaveChoice, StringComparison.Ordinal))
        {
            return;
        }

        var arguments = template.Select(argument => argument
            .Replace("{repository}", viewModel.RepositoryRoot, StringComparison.Ordinal)
            .Replace("{path}", viewModel.SelectedChange?.Path ?? viewModel.SelectedCommitChange?.Path ?? "", StringComparison.Ordinal)
            .Replace("{revision}", viewModel.SelectedCommit?.Commit.Sha ?? "HEAD", StringComparison.Ordinal)).ToArray();
        var output = await viewModel.RunCustomCommandAsync(new(values["executable"], arguments));
        if (output is not null)
        {
            await new GitOutputDialog(GitText.CustomCommandOutputTitle, output).ShowDialog(window);
        }
    }
}
