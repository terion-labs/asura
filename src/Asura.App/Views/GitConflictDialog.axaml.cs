using Asura.App.Controls;
using Asura.Core.Vocabulary;
using Asura.Git;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class GitConflictDialog : DialogWindow
{
    private readonly string _path = "";
    private readonly string _fingerprint = "";
    private readonly string _fileName = "";

    public GitConflictDialog()
    {
        InitializeComponent();
        GitDialogFooter.Span(Shell, FooterRow, DeleteButton, ResolutionButtons);
    }

    public GitConflictDialog(
        GitConflictContent conflict,
        string? initialResult = null,
        GitOperationKind operationKind = GitOperationKind.Normal,
        string? currentBranchLabel = null) : this()
    {
        ArgumentNullException.ThrowIfNull(conflict);
        _path = conflict.Path;
        _fingerprint = conflict.Fingerprint;
        // What Current and Incoming mean is said on their segments, where the
        // choice is made, rather than in a line under the title.
        var named = !string.IsNullOrWhiteSpace(currentBranchLabel);
        ToolTip.SetTip(CurrentSegment, operationKind == GitOperationKind.Rebase
            ? named ? GitText.ConflictCurrentRebaseTip(currentBranchLabel!) : GitText.ConflictCurrentRebaseTipNoBranch
            : named ? GitText.ConflictCurrentTip(currentBranchLabel!) : GitText.ConflictCurrentTipNoBranch);
        ToolTip.SetTip(IncomingSegment, operationKind == GitOperationKind.Rebase
            ? GitText.ConflictIncomingRebaseTip
            : GitText.ConflictIncomingTip);
        PathLabel.Text = conflict.IsBinary ? GitText.ConflictBinaryPath(conflict.Path) : conflict.Path;
        _fileName = Path.GetFileName(conflict.Path);
        CurrentIdentity.Text = GitText.ConflictCurrentIdentity(conflict.CurrentRevision ?? GitText.ConflictNotAvailable, FileObject(conflict.CurrentObjectId, conflict.CurrentExists));
        IncomingIdentity.Text = GitText.ConflictIncomingIdentity(conflict.IncomingRevision ?? GitText.ConflictNoIncomingCommit, FileObject(conflict.IncomingObjectId, conflict.IncomingExists));
        BaseIdentity.Text = GitText.ConflictBaseIdentity(FileObject(conflict.BaseObjectId, conflict.BaseExists));
        BaseInput.Text = conflict.BaseExists ? conflict.Base : GitText.ConflictBaseMissing;
        CurrentInput.Text = conflict.CurrentExists ? conflict.Current : GitText.ConflictCurrentDeleted;
        IncomingInput.Text = conflict.IncomingExists ? conflict.Incoming : GitText.ConflictIncomingDeleted;
        ResultInput.Text = initialResult ?? conflict.Current;
        CurrentButton.Content = conflict.CurrentExists ? GitText.ConflictKeepCurrentButton : GitText.ConflictAcceptCurrentDeletionButton;
        IncomingButton.Content = conflict.IncomingExists ? GitText.ConflictKeepIncomingButton : GitText.ConflictAcceptIncomingDeletionButton;
        BothButton.IsEnabled = !conflict.IsBinary && conflict.CurrentExists && conflict.IncomingExists;
        ResultInput.IsEnabled = !conflict.IsBinary;
        SaveButton.IsEnabled = !conflict.IsBinary;
    }

    private static string FileObject(string? objectId, bool exists) => !exists ? GitText.ConflictObjectAbsent : objectId ?? GitText.ConflictNotAvailable;

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
    private void OnCurrent(object? sender, RoutedEventArgs e) => Close(new GitConflictRequest(_path, GitConflictResolution.Current, ExpectedFingerprint: _fingerprint));
    private void OnIncoming(object? sender, RoutedEventArgs e) => Close(new GitConflictRequest(_path, GitConflictResolution.Incoming, ExpectedFingerprint: _fingerprint));
    private async void OnDelete(object? sender, RoutedEventArgs e)
    {
        if (await new ConfirmationDialog(new ConfirmationDialogOptions
        {
            Heading = GitText.ConflictDeleteHeading(_fileName),
            Detail = GitText.ConflictDeleteDetail,
            Notice = GitText.ConflictDeleteNotice,
            ConfirmLabel = GitText.ConflictDeleteConfirm,
            Intent = ConfirmationIntent.Destructive,
        }).ShowDialog<bool>(this))
        {
            Close(new GitConflictRequest(_path, GitConflictResolution.Delete, ExpectedFingerprint: _fingerprint));
        }
    }
    private void OnSave(object? sender, RoutedEventArgs e) => Close(new GitConflictRequest(_path, GitConflictResolution.Edited, ResultInput.Text ?? "", _fingerprint));
    private void OnBoth(object? sender, RoutedEventArgs e) => ResultInput.Text = (CurrentInput.Text ?? "").TrimEnd('\r', '\n') + "\n" + IncomingInput.Text;
}
