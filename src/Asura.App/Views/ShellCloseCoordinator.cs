using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.Views;

/// <summary>
/// Owns shell close preflight, confirmation round trips, and the state that
/// distinguishes a user close request from the approved native close.
/// </summary>
internal sealed class ShellCloseCoordinator(
    MainWindowViewModel viewModel,
    ShellClosePresentation presentation,
    CancellationToken lifetime)
{
    private readonly ShellClosePresentation _presentation = presentation.WithPrivacyGuard(
        () => viewModel.ApplicationSecurityEditor.IsLocked);
    private bool _windowCloseApproved;
    private bool _windowCloseInProgress;

    public bool IsWindowCloseApproved => _windowCloseApproved;

    public bool IsWindowCloseInProgress => _windowCloseInProgress;

    public Task RequestWindowCloseAsync()
    {
        if (_windowCloseApproved || _windowCloseInProgress)
        {
            return Task.CompletedTask;
        }

        _windowCloseInProgress = true;
        return CloseWindowCoreAsync();
    }

    public async Task<bool> TryCloseOverlayAsync()
    {
        if (viewModel.IsLayoutDesignerVisible
            && viewModel.LayoutDesignerEditor?.RequestCancel()
                == LayoutDesignerCancelDisposition.ConfirmDiscard
            && !await _presentation.ConfirmLayoutDiscardAsync())
        {
            return false;
        }

        if (viewModel.IsDefinitionEditorVisible
            && viewModel.WorkspaceEditor?.RequestCancel()
                == WorkspaceEditorCancelDisposition.ConfirmDiscard
            && !await _presentation.ConfirmDiscardAsync(
                ShellText.WorkspaceDiscardChangesTitle,
                ShellText.WorkspaceDiscardChangesMessage))
        {
            return false;
        }

        if (viewModel.IsLayoutDesignerVisible)
        {
            viewModel.DismissLayoutDesigner();
        }
        else if (viewModel.IsDefinitionEditorVisible)
        {
            viewModel.DismissWorkspaceEditor();
        }
        else
        {
            viewModel.CloseOverlay();
        }

        _presentation.FocusCurrentRoute();
        return true;
    }

    public Task<bool> RunHostCloseAsync(
        Func<CloseDecision, CancellationToken, ValueTask<HostResult<CloseScopeResult>>> close) =>
        MainWindowCloseFlow.RunAsync(
            close,
            _presentation.ConfirmScopeAsync,
            _presentation.ShowErrorAsync,
            _presentation.RestoreFocus,
            lifetime);

    public async Task<bool> ConfirmDiscardDatabaseChangesAsync(
        IEnumerable<RuntimePanelViewModel> panels)
    {
        var candidates = panels.ToArray();
        var kubernetes = candidates.OfType<KubernetesRuntimePanelViewModel>().Where(panel => panel.HasUnsavedChanges).ToArray();
        if (kubernetes.Length > 0 && !await _presentation.ConfirmDiscardAsync(ShellText.KubernetesDiscardTitle,
                ShellText.KubernetesDiscardMessage(kubernetes.Length)))
        {
            return false;
        }
        var dirtyPanels = candidates
            .OfType<DatabaseRuntimePanelViewModel>()
            .Where(panel => panel.HasPendingChanges)
            .ToArray();
        if (dirtyPanels.Length == 0)
        {
            return true;
        }

        var detail = dirtyPanels.Length == 1
            ? ShellText.DatabaseDiscardOneMessage(dirtyPanels[0].SelectedObjectName)
            : ShellText.DatabaseDiscardManyMessage(dirtyPanels.Length);
        return await _presentation.ConfirmDiscardAsync(
            ShellText.DatabaseDiscardTitle,
            detail);
    }

    /// <summary>
    /// The unsaved-edit questions this window asks before it can close. A quit
    /// asks every window these first, so cancelling one leaves all of them
    /// open.
    /// </summary>
    /// <param name="isQuitting">True when Asura quits, false when only this window closes.</param>
    public async Task<bool> ConfirmDiscardPendingEditsAsync(bool isQuitting)
    {
        // The messages' select keys: "quit" for the app, anything else for a window.
        var closing = isQuitting ? "quit" : "window";
        if (viewModel.LayoutDesignerEditor?.RequestCancel()
                == LayoutDesignerCancelDisposition.ConfirmDiscard
            && !await _presentation.ConfirmLayoutDiscardAsync())
        {
            return false;
        }

        if (viewModel.KeybindingEditorSession?.IsDirty == true
            && !await _presentation.ConfirmDiscardAsync(
                ShellText.ShortcutsDiscardTitle,
                ShellText.ShortcutsDiscardOnClose(closing)))
        {
            return false;
        }

        // The Settings window closes with this one. Its other drafts — a
        // previewed terminal palette, an unsaved network route or HTTP
        // authentication — are asked about here; shortcuts were just above.
        var settingsDraft = viewModel.IsSettingsVisible
            ? viewModel.PendingSettingsDraft(viewModel.SettingsPage)
            : null;
        if (settingsDraft is { Page: not SettingsPage.Keybindings } draft
            && !await _presentation.ConfirmDiscardAsync(draft.Heading, draft.Detail))
        {
            return false;
        }

        if (viewModel.WorkspaceEditor?.RequestCancel()
                == WorkspaceEditorCancelDisposition.ConfirmDiscard
            && !await _presentation.ConfirmDiscardAsync(
                ShellText.WorkspaceDiscardChangesTitle,
                ShellText.WorkspaceDiscardOnClose(closing)))
        {
            return false;
        }

        return await ConfirmDiscardDatabaseChangesAsync(
            viewModel.OpenWorkspaces.SelectMany(workspace =>
                workspace.Tabs.SelectMany(tab => tab.Panels)));
    }

    /// <summary>
    /// Closes this window as part of a quit the user has already confirmed
    /// once for every window, so its running sessions end without a second
    /// question.
    /// </summary>
    public async Task<bool> CloseForQuitAsync()
    {
        if (_windowCloseApproved)
        {
            return true;
        }

        if (_windowCloseInProgress)
        {
            return false;
        }

        _windowCloseInProgress = true;
        try
        {
            if (!await RunHostCloseAsync((_, cancellationToken) =>
                    viewModel.CloseWindowAsync(CloseDecision.Confirm, cancellationToken)))
            {
                return false;
            }

            await viewModel.QuiesceForShutdownAsync(CancellationToken.None);
            _windowCloseApproved = true;
            _presentation.CloseWindow();
            return true;
        }
        finally
        {
            if (!_windowCloseApproved)
            {
                viewModel.ResumeAfterWindowCloseAttempt();
            }

            _windowCloseInProgress = false;
        }
    }

    private async Task CloseWindowCoreAsync()
    {
        try
        {
            if (!await ConfirmDiscardPendingEditsAsync(isQuitting: false))
            {
                return;
            }

            if (await viewModel.WorkspaceAutoSave.FlushForCloseAsync()
                && await RunHostCloseAsync(viewModel.CloseWindowAsync))
            {
                await viewModel.QuiesceForShutdownAsync(CancellationToken.None);
                _windowCloseApproved = true;
                _presentation.CloseWindow();
            }
        }
        finally
        {
            if (!_windowCloseApproved)
            {
                viewModel.ResumeAfterWindowCloseAttempt();
            }

            _windowCloseInProgress = false;
        }
    }
}
