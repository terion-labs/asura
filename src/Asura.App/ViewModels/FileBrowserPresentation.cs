using System.Windows.Input;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public enum FileBrowserViewMode
{
    Details,
    List,
    Grid,
}

public enum FileEntrySortField
{
    Name,
    Kind,
    Size,
    Modified,
}

public enum FileEntrySortDirection
{
    Ascending,
    Descending,
}

public enum FileOperationIssueKind
{
    Validation,
    Configuration,
    PermissionDenied,
    AuthenticationRequired,
    Offline,
    QuotaExceeded,
    Conflict,
    Stale,
    Unsupported,
    Partial,
    Cancelled,
    Unexpected,
}

public enum FileBrowserContentState
{
    Loading,
    Ready,
    EmptyLocation,
    SearchNoResults,
    RecoverableError,
    AccessRequired,
    Unsupported,
    Unavailable,
}

/// <summary>
/// Provider-independent directory presentation. Keeping this state explicit prevents an empty
/// folder, an empty search, and an inaccessible location from collapsing into the same message.
/// </summary>
public sealed record FileBrowserContentPresentation(
    FileBrowserContentState State,
    string Title,
    string Message,
    string SuggestedAction,
    string AccessibleName,
    bool CanRetry)
{
    public bool IsError => State is FileBrowserContentState.RecoverableError
        or FileBrowserContentState.AccessRequired
        or FileBrowserContentState.Unsupported
        or FileBrowserContentState.Unavailable;

    public static FileBrowserContentPresentation Resolve(
        bool isLoading,
        bool hasLoadedListing,
        int loadedCount,
        int visibleCount,
        string filter,
        FileOperationIssue? issue,
        string? errorMessage,
        bool canCreateFolder,
        bool hasCurrentLocation)
    {
        if (isLoading || (!hasLoadedListing && issue is null))
        {
            return new FileBrowserContentPresentation(
                FileBrowserContentState.Loading,
                FilesText.LoadingFilesHeading,
                FilesText.LoadingFilesBody,
                string.Empty,
                FilesText.PanelLoadingName,
                CanRetry: false);
        }

        if (issue is not null)
        {
            var state = issue.Kind switch
            {
                FileOperationIssueKind.PermissionDenied
                    or FileOperationIssueKind.AuthenticationRequired =>
                    FileBrowserContentState.AccessRequired,
                FileOperationIssueKind.Unsupported => FileBrowserContentState.Unsupported,
                _ when issue.CanRetry => FileBrowserContentState.RecoverableError,
                _ => FileBrowserContentState.Unavailable,
            };
            var accessibleName = state switch
            {
                FileBrowserContentState.AccessRequired => FilesText.PanelAccessRequiredName,
                FileBrowserContentState.Unsupported => FilesText.PanelUnsupportedName,
                FileBrowserContentState.RecoverableError => FilesText.PanelRecoverableErrorName,
                _ => FilesText.PanelUnavailableName,
            };
            return new FileBrowserContentPresentation(
                state,
                issue.Title,
                string.IsNullOrWhiteSpace(errorMessage) ? issue.Message : errorMessage,
                issue.SuggestedAction,
                accessibleName,
                issue.CanRetry && hasCurrentLocation);
        }

        if (loadedCount == 0)
        {
            return new FileBrowserContentPresentation(
                FileBrowserContentState.EmptyLocation,
                FilesText.LocationEmpty,
                FilesText.EmptyLocationBody,
                canCreateFolder
                    ? FilesText.EmptyLocationCreateAction
                    : FilesText.ChooseAnotherLocation,
                FilesText.PanelEmptyLocationName,
                CanRetry: false);
        }

        if (visibleCount == 0 && !string.IsNullOrWhiteSpace(filter))
        {
            return new FileBrowserContentPresentation(
                FileBrowserContentState.SearchNoResults,
                FilesText.NoMatchingItems,
                FilesText.NoMatchesForFilter(filter.Trim()),
                FilesText.ClearFilterAction,
                FilesText.PanelNoSearchResultsName,
                CanRetry: false);
        }

        return new FileBrowserContentPresentation(
            FileBrowserContentState.Ready,
            string.Empty,
            string.Empty,
            string.Empty,
            FilesText.PanelContentsName,
            CanRetry: false);
    }
}

public sealed class AsyncActionCommand(
    Func<Task> execute,
    Func<bool> canExecute) : ICommand
{
    private bool _isExecuting;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        _ = parameter;
        return !_isExecuting && canExecute();
    }

    public async void Execute(object? parameter)
    {
        _ = parameter;
        if (!CanExecute(null))
        {
            return;
        }

        _isExecuting = true;
        RaiseCanExecuteChanged();
        try
        {
            await execute();
        }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// A provider-independent problem that the File Viewer can render without interpreting
/// protocol-specific error strings.
/// </summary>
public sealed record FileOperationIssue(
    FileOperationIssueKind Kind,
    string Title,
    string Message,
    string SuggestedAction,
    bool CanRetry)
{
    public static FileOperationIssue FromProvider(FilePanelError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Code switch
        {
            FilePanelErrorCode.AccessDenied => Create(
                FileOperationIssueKind.PermissionDenied,
                FilesText.IssuePermissionDenied,
                error,
                FilesText.IssuePermissionDeniedAction),
            FilePanelErrorCode.AuthenticationRequired => Create(
                    FileOperationIssueKind.AuthenticationRequired,
                    FilesText.IssueAuthenticationFailed,
                    error,
                    FilesText.IssueAuthenticationFailedAction,
                    canRetry: true),
            FilePanelErrorCode.CertificateRejected
                or FilePanelErrorCode.HostKeyRejected
                or FilePanelErrorCode.HostKeyUnknown
                or FilePanelErrorCode.HostKeyChanged
                or FilePanelErrorCode.HostKeyStoreInvalid => Create(
                    FileOperationIssueKind.AuthenticationRequired,
                    FilesText.IssueTrustRequired,
                    error,
                    FilesText.IssueTrustRequiredAction,
                    canRetry: true),
            FilePanelErrorCode.Offline => Create(
                FileOperationIssueKind.Offline,
                FilesText.IssueOffline,
                error,
                FilesText.IssueOfflineAction,
                canRetry: true),
            FilePanelErrorCode.QuotaExceeded => Create(
                FileOperationIssueKind.QuotaExceeded,
                FilesText.IssueQuotaExceeded,
                error,
                FilesText.IssueQuotaExceededAction),
            FilePanelErrorCode.AlreadyExists => Create(
                FileOperationIssueKind.Conflict,
                FilesText.IssueAlreadyExists,
                error,
                FilesText.IssueAlreadyExistsAction,
                canRetry: true),
            FilePanelErrorCode.SharingViolation => Create(
                FileOperationIssueKind.Conflict,
                FilesText.IssueInUse,
                error,
                FilesText.IssueInUseAction,
                canRetry: true),
            FilePanelErrorCode.DirectoryNotEmpty => Create(
                FileOperationIssueKind.Conflict,
                FilesText.IssueFolderNotEmpty,
                error,
                FilesText.IssueFolderNotEmptyAction,
                canRetry: true),
            FilePanelErrorCode.Conflict => Create(
                FileOperationIssueKind.Conflict,
                FilesText.IssueConflict,
                error,
                FilesText.IssueConflictAction,
                canRetry: true),
            FilePanelErrorCode.PreconditionFailed => Create(
                FileOperationIssueKind.Stale,
                FilesText.IssueChanged,
                error,
                FilesText.IssueChangedAction,
                canRetry: true),
            FilePanelErrorCode.UnsupportedCapability
                or FilePanelErrorCode.LinkNotAllowed
                or FilePanelErrorCode.RangeNotSatisfiable => Create(
                    FileOperationIssueKind.Unsupported,
                    FilesText.IssueUnsupported,
                    error,
                    // The message already says what the location doesn't support.
                    FilesText.IssueUnsupportedAction),
            FilePanelErrorCode.PartialTransfer
                or FilePanelErrorCode.UnexpectedEndOfStream => Create(
                    FileOperationIssueKind.Partial,
                    FilesText.IssuePartial,
                    error,
                    FilesText.IssuePartialAction,
                    canRetry: true),
            FilePanelErrorCode.NotFound => Create(
                FileOperationIssueKind.Stale,
                FilesText.IssueNotFound,
                error,
                FilesText.IssueNotFoundAction,
                canRetry: true),
            FilePanelErrorCode.InvalidName => Create(
                FileOperationIssueKind.Validation,
                FilesText.IssueInvalidName,
                error,
                FilesText.IssueInvalidNameAction),
            FilePanelErrorCode.NotDirectory
                or FilePanelErrorCode.IsDirectory
                or FilePanelErrorCode.InvalidLocation => Create(
                    FileOperationIssueKind.Validation,
                    FilesText.IssueInvalidLocation,
                    error,
                    FilesText.IssueInvalidLocationAction),
            FilePanelErrorCode.OutsideRoot
                or FilePanelErrorCode.RootMutationNotAllowed => Create(
                    FileOperationIssueKind.Configuration,
                    FilesText.IssueOutsideRoot,
                    error,
                    FilesText.IssueOutsideRootAction),
            FilePanelErrorCode.LimitExceeded => Create(
                FileOperationIssueKind.QuotaExceeded,
                FilesText.IssueTooLarge,
                error,
                FilesText.IssueTooLargeAction),
            FilePanelErrorCode.UnknownProfile => Create(
                FileOperationIssueKind.Configuration,
                FilesText.IssueUnknownProfile,
                error,
                FilesText.IssueUnknownProfileAction),
            FilePanelErrorCode.Cancelled => Create(
                FileOperationIssueKind.Cancelled,
                CommonText.Canceled,
                error,
                FilesText.IssueCanceledAction,
                canRetry: true),
            _ => Create(
                FileOperationIssueKind.Unexpected,
                FilesText.FileOperationFailedTitle,
                error,
                error.Retryable
                    ? FilesText.IssueUnexpectedRetryAction
                    : FilesText.IssueUnexpectedAction),
        };
    }

    public static FileOperationIssue Validation(string message) => new(
        FileOperationIssueKind.Validation,
        FilesText.IssueValidation,
        message,
        FilesText.IssueValidationAction,
        CanRetry: true);

    public static FileOperationIssue Configuration(string message) => new(
        FileOperationIssueKind.Configuration,
        FilesText.IssueConfiguration,
        message,
        FilesText.IssueConfigurationAction,
        CanRetry: false);

    public static FileOperationIssue Unexpected(string message) => new(
        FileOperationIssueKind.Unexpected,
        FilesText.FileOperationFailedTitle,
        message,
        FilesText.IssueUnexpectedRetryAction,
        CanRetry: true);

    private static FileOperationIssue Create(
        FileOperationIssueKind kind,
        string title,
        FilePanelError error,
        string suggestedAction,
        bool? canRetry = null) => new(
            kind,
            title,
            error.Message,
            suggestedAction,
            canRetry ?? error.Retryable);
}

/// <summary>
/// Selected-entry metadata. <see cref="IsStatBacked"/> distinguishes a fresh provider stat
/// from the bounded metadata returned as part of a directory listing.
/// </summary>
public sealed class FileEntryMetadataViewModel
{
    public FileEntryMetadataViewModel(
        FilePanelEntry entry,
        bool isStatBacked,
        bool providerKeepsVersions = false)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        IsStatBacked = isStatBacked;
        _providerKeepsVersions = providerKeepsVersions;
    }

    private readonly bool _providerKeepsVersions;

    public FilePanelEntry Entry { get; }

    public bool IsStatBacked { get; }

    public string Name => Entry.Name;

    /// <summary>
    /// The kind in Finder's words: "Folder", "Alias", "Markdown document",
    /// "ZIP archive". On macOS the system's own description of the content
    /// type is used, so the words match Finder's Kind column exactly;
    /// elsewhere, and for a type the system has never seen, a table of common
    /// kinds answers.
    /// </summary>
    public string Kind => Entry.Kind switch
    {
        FilePanelEntryKind.Directory => CommonText.Folder,
        FilePanelEntryKind.Link => FilesText.KindAlias,
        _ => FileTypeIcons.KindDescription(Entry.Name),
    };

    public string Size => Entry.Kind == FilePanelEntryKind.Directory
        ? CommonText.Folder
        : FileEntryViewModel.FormatSize(Entry.Size);

    public string Modified => DateText.Format(Entry.LastModifiedAt, CommonText.Unknown);

    public string Location => FileLocationPresentation.Display(Entry.Location);

    /// <summary>
    /// The provider's version tag (an ETag, a revision), when the provider
    /// keeps versions people can tell apart. It is a hash to most people, so
    /// the panel keeps it behind a disclosure. Every other provider's tag is
    /// only a change stamp the panel uses to notice edits — a local file has
    /// one, Finder shows none — so the details say nothing about it.
    /// </summary>
    public string? Version => !_providerKeepsVersions
        || string.IsNullOrWhiteSpace(Entry.Location.Version)
        ? null
        : Entry.Location.Version;

    public bool HasVersion => Version is not null;
}
