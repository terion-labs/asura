using Asura.Core.Vocabulary;

namespace Asura.Files;

public abstract partial class RemoteHierarchicalFileProvider
{
    private async ValueTask<FileProviderResult<FileEntry>> CreateDirectoryCoreAsync(
        FileCreateDirectoryRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = Resolve(request.Location);
        if (!resolved.IsSuccess)
        {
            return FileProviderResult<FileEntry>.Failure(resolved.Error!);
        }

        if (resolved.Value!.Path.IsRoot)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.RootMutationNotAllowed,
                FilesText.RemoteProviderRootCreate);
        }

        await using var session = await _sessions.OpenAsync(cancellationToken).ConfigureAwait(false);
        var linkError = await EnsureNoLinksAsync(
            session,
            resolved.Value,
            includeLeaf: false,
            cancellationToken).ConfigureAwait(false);
        if (linkError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(linkError);
        }

        var existing = await session
            .StatAsync(resolved.Value.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        var preconditionError = CheckPrecondition(request.Location, request.Precondition, existing);
        if (preconditionError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(preconditionError);
        }

        if (existing is not null)
        {
            return existing.Kind == FileEntryKind.Directory
                ? ToFileEntry(request.Location, existing)
                : Failure<FileEntry>(
                    FileProviderErrorCode.Conflict,
                    FilesText.RemoteProviderNonFolderExists);
        }

        await session
            .CreateDirectoryAsync(resolved.Value.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        var created = await session
            .StatAsync(resolved.Value.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        if (created is null || created.Kind != FileEntryKind.Directory)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.IoFailure,
                FilesText.RemoteProviderCreatedFolderMissing);
        }

        return ToFileEntry(request.Location, created);
    }

    private async ValueTask<FileProviderResult<FileEntry>> RenameCoreAsync(
        FileRenameRequest request,
        CancellationToken cancellationToken)
    {
        var sourceResult = Resolve(request.Source);
        if (!sourceResult.IsSuccess)
        {
            return FileProviderResult<FileEntry>.Failure(sourceResult.Error!);
        }

        var destinationResult = Resolve(request.Destination);
        if (!destinationResult.IsSuccess)
        {
            return FileProviderResult<FileEntry>.Failure(destinationResult.Error!);
        }

        var source = sourceResult.Value!;
        var destination = destinationResult.Value!;
        if (source.Path.IsRoot || destination.Path.IsRoot)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.RootMutationNotAllowed,
                FilesText.RemoteProviderRootRename);
        }

        if (PathsMayAlias(source.RemotePath, destination.RemotePath))
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.InvalidLocation,
                FilesText.RemoteProviderRenameSame);
        }

        if (DestinationMayBeDescendant(source, destination))
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.InvalidLocation,
                FilesText.RemoteProviderRenameIntoDescendant);
        }

        await using var session = await _sessions.OpenAsync(cancellationToken).ConfigureAwait(false);
        var sourceLinkError = await EnsureNoLinksAsync(
            session,
            source,
            includeLeaf: false,
            cancellationToken).ConfigureAwait(false);
        if (sourceLinkError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(sourceLinkError);
        }

        var destinationLinkError = await EnsureNoLinksAsync(
            session,
            destination,
            includeLeaf: false,
            cancellationToken).ConfigureAwait(false);
        if (destinationLinkError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(destinationLinkError);
        }

        var sourceEntry = await session
            .StatAsync(source.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        if (sourceEntry is null)
        {
            return Failure<FileEntry>(FileProviderErrorCode.NotFound, FilesText.RemoteProviderSourceNotFound);
        }

        if (sourceEntry.Kind == FileEntryKind.Link)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.LinkNotAllowed,
                FilesText.RemoteProviderRenameLink);
        }

        if (sourceEntry.Kind == FileEntryKind.Other)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderRenameSpecial);
        }

        var sourceVersionError = CheckLocationVersion(request.Source, sourceEntry);
        if (sourceVersionError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(sourceVersionError);
        }

        var destinationEntry = await session
            .StatAsync(destination.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        var destinationError = CheckPrecondition(
            request.Destination,
            request.DestinationPrecondition,
            destinationEntry);
        if (destinationError is not null)
        {
            return FileProviderResult<FileEntry>.Failure(destinationError);
        }

        if (destinationEntry?.Kind == FileEntryKind.Link)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.LinkNotAllowed,
                FilesText.RemoteProviderRenameOverLink);
        }

        if (destinationEntry?.Kind == FileEntryKind.Other)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderRenameOverSpecial);
        }

        if (destinationEntry?.Kind == FileEntryKind.Directory)
        {
            return Failure<FileEntry>(
                FileProviderErrorCode.Conflict,
                FilesText.RemoteProviderRenameOverFolder);
        }

        var backupPath = destinationEntry is null
            ? null
            : ChildRemotePath(
                RemoteParent(destination.RemotePath),
                $".asura-{Guid.NewGuid():N}.backup");
        if (backupPath is not null)
        {
            await session
                .RenameAsync(destination.RemotePath, backupPath, cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            await session
                .RenameAsync(source.RemotePath, destination.RemotePath, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            if (backupPath is not null)
            {
                await TryRenameAsync(session, backupPath, destination.RemotePath).ConfigureAwait(false);
            }

            throw;
        }

        if (backupPath is not null)
        {
            await TryDeleteFileAsync(session, backupPath).ConfigureAwait(false);
        }

        var renamed = await session
            .StatAsync(destination.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        return renamed is null
            ? Failure<FileEntry>(
                FileProviderErrorCode.IoFailure,
                FilesText.RemoteProviderRenamedEntryMissing)
            : ToFileEntry(request.Destination, renamed);
    }

    private async ValueTask<FileProviderResult<FileDeleteReceipt>> DeleteCoreAsync(
        FileDeleteRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = Resolve(request.Location);
        if (!resolved.IsSuccess)
        {
            return FileProviderResult<FileDeleteReceipt>.Failure(resolved.Error!);
        }

        if (resolved.Value!.Path.IsRoot)
        {
            return Failure<FileDeleteReceipt>(
                FileProviderErrorCode.RootMutationNotAllowed,
                FilesText.RemoteProviderRootDelete);
        }

        await using var session = await _sessions.OpenAsync(cancellationToken).ConfigureAwait(false);
        var linkError = await EnsureNoLinksAsync(
            session,
            resolved.Value,
            includeLeaf: false,
            cancellationToken).ConfigureAwait(false);
        if (linkError is not null)
        {
            return FileProviderResult<FileDeleteReceipt>.Failure(linkError);
        }

        var existing = await session
            .StatAsync(resolved.Value.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        var preconditionError = CheckPrecondition(request.Location, request.Precondition, existing);
        if (preconditionError is not null)
        {
            return FileProviderResult<FileDeleteReceipt>.Failure(preconditionError);
        }

        if (existing is null)
        {
            return Failure<FileDeleteReceipt>(FileProviderErrorCode.NotFound, FilesText.RemoteProviderEntryNotFound);
        }

        if (existing.Kind == FileEntryKind.Link)
        {
            return Failure<FileDeleteReceipt>(
                FileProviderErrorCode.LinkNotAllowed,
                FilesText.RemoteProviderDeleteLink);
        }

        if (existing.Kind == FileEntryKind.Other)
        {
            return Failure<FileDeleteReceipt>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderDeleteSpecial);
        }

        if (existing.Kind == FileEntryKind.Directory)
        {
            if (request.Recursive)
            {
                await DeleteDirectoryTreeAsync(
                    session,
                    resolved.Value.RemotePath,
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                var children = await session
                    .ListAsync(resolved.Value.RemotePath, cancellationToken)
                    .ConfigureAwait(false);
                if (children.Count > 0)
                {
                    return Failure<FileDeleteReceipt>(
                        FileProviderErrorCode.DirectoryNotEmpty,
                        FilesText.RemoteProviderFolderNotEmpty);
                }

                await session
                    .DeleteDirectoryAsync(resolved.Value.RemotePath, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        else
        {
            // Remote delete is permanent. There is no provider-neutral trash or undo contract.
            await session
                .DeleteFileAsync(resolved.Value.RemotePath, cancellationToken)
                .ConfigureAwait(false);
        }

        return FileProviderResult<FileDeleteReceipt>.Success(new FileDeleteReceipt(
            request.Location.WithVersion(null),
            existing.Kind == FileEntryKind.Directory));
    }

    private async ValueTask DeleteDirectoryTreeAsync(
        IRemoteHierarchicalFileSession session,
        string directoryPath,
        CancellationToken cancellationToken)
    {
        var children = await session.ListAsync(directoryPath, cancellationToken).ConfigureAwait(false);
        foreach (var child in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (child.Name is "." or "..")
            {
                continue;
            }

            if (child.Name.Any(char.IsControl)
                || child.Name.Contains('/', StringComparison.Ordinal)
                || (!_allowBackslashSegments
                    && (child.Name.Contains('\\') || HasBoundaryWhitespace(child.Name)))
                || (_additionalNameValidator is not null
                    && !_additionalNameValidator(child.Name)))
            {
                throw new RemoteFileSessionException(
                    RemoteFileSessionErrorCode.InvalidName,
                    FilesText.RemoteProviderRecursiveUnsafeName);
            }

            var childPath = ChildRemotePath(directoryPath, child.Name);
            if (child.Kind == FileEntryKind.Link)
            {
                throw new RemoteFileSessionException(
                    RemoteFileSessionErrorCode.LinkNotAllowed,
                    FilesText.RemoteProviderRecursiveLink);
            }

            if (child.Kind == FileEntryKind.Other)
            {
                throw new RemoteFileSessionException(
                    RemoteFileSessionErrorCode.Unsupported,
                    FilesText.RemoteProviderRecursiveSpecial);
            }

            if (child.Kind == FileEntryKind.Directory)
            {
                await DeleteDirectoryTreeAsync(session, childPath, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await session.DeleteFileAsync(childPath, cancellationToken).ConfigureAwait(false);
            }
        }

        await session.DeleteDirectoryAsync(directoryPath, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<FileProviderResult<FileTransferReceipt>> TransferCoreAsync(
        FileTransferRequest request,
        IProgress<FileTransferProgress>? progress,
        CancellationToken cancellationToken)
    {
        var limitError = RemoteFileProviderUtilities.ValidateBufferSize(
            request.BufferSize,
            Capabilities.Limits.MaximumBufferSize);
        if (limitError is not null)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(limitError);
        }

        var sourceResult = Resolve(request.Source);
        if (!sourceResult.IsSuccess)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(sourceResult.Error!);
        }

        var destinationResult = Resolve(request.Destination);
        if (!destinationResult.IsSuccess)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(destinationResult.Error!);
        }

        var source = sourceResult.Value!;
        var destination = destinationResult.Value!;
        if (source.Path.IsRoot || destination.Path.IsRoot)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.RootMutationNotAllowed,
                FilesText.RemoteProviderTransferRoot);
        }

        if (PathsMayAlias(source.RemotePath, destination.RemotePath))
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.InvalidLocation,
                FilesText.RemoteProviderTransferSame);
        }

        await using var transferSessions = await OpenTransferSessionsAsync(
            cancellationToken).ConfigureAwait(false);
        var sourceSession = transferSessions.Source;
        var destinationSession = transferSessions.Destination;
        var sourceLinkError = await EnsureNoLinksAsync(
            sourceSession,
            source,
            includeLeaf: true,
            cancellationToken).ConfigureAwait(false);
        if (sourceLinkError is not null)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(sourceLinkError);
        }

        var destinationLinkError = await EnsureNoLinksAsync(
            destinationSession,
            destination,
            includeLeaf: false,
            cancellationToken).ConfigureAwait(false);
        if (destinationLinkError is not null)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(destinationLinkError);
        }

        var sourceEntry = await sourceSession
            .StatAsync(source.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        if (sourceEntry is null)
        {
            return Failure<FileTransferReceipt>(FileProviderErrorCode.NotFound, FilesText.RemoteProviderSourceNotFound);
        }

        if (sourceEntry.Kind == FileEntryKind.Directory)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderFolderTransfer);
        }

        if (sourceEntry.Kind == FileEntryKind.Link)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.LinkNotAllowed,
                FilesText.RemoteProviderCopyLink);
        }

        if (sourceEntry.Kind == FileEntryKind.Other)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderCopySpecial);
        }

        var sourceVersionError = CheckLocationVersion(request.Source, sourceEntry);
        if (sourceVersionError is not null)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(sourceVersionError);
        }

        if (sourceEntry.Size is not { } sourceSize)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderNoSourceSize(_protocolName));
        }

        var destinationEntry = await destinationSession
            .StatAsync(destination.RemotePath, cancellationToken)
            .ConfigureAwait(false);
        var preconditionError = CheckPrecondition(
            request.Destination,
            request.DestinationPrecondition,
            destinationEntry);
        if (preconditionError is not null)
        {
            return FileProviderResult<FileTransferReceipt>.Failure(preconditionError);
        }

        if (destinationEntry?.Kind == FileEntryKind.Directory)
        {
            return Failure<FileTransferReceipt>(FileProviderErrorCode.IsDirectory, FilesText.RemoteProviderDestinationFolder);
        }

        if (destinationEntry?.Kind == FileEntryKind.Link)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.LinkNotAllowed,
                FilesText.RemoteProviderTransferOverLink);
        }

        if (destinationEntry?.Kind == FileEntryKind.Other)
        {
            return Failure<FileTransferReceipt>(
                FileProviderErrorCode.UnsupportedCapability,
                FilesText.RemoteProviderTransferOverSpecial);
        }

        var temporaryPath = TemporarySibling(destination);
        var temporaryExists = false;
        try
        {
            await using var remoteSource = await sourceSession
                .OpenReadAsync(source.RemotePath, offset: 0, cancellationToken)
                .ConfigureAwait(false);
            await using (var remoteDestination = await destinationSession
                .OpenCreateNewAsync(temporaryPath, cancellationToken)
                .ConfigureAwait(false))
            {
                temporaryExists = true;
                var transferred = await RemoteFileProviderUtilities.CopyAtMostAsync(
                    remoteSource,
                    remoteDestination,
                    sourceSize,
                    request.BufferSize,
                    FileTransferStage.Writing,
                    progress,
                    sourceSize,
                    cancellationToken).ConfigureAwait(false);
                if (transferred != sourceSize)
                {
                    throw new EndOfStreamException("The remote source ended during transfer.");
                }

                await remoteDestination.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            var currentSource = await sourceSession
                .StatAsync(source.RemotePath, cancellationToken)
                .ConfigureAwait(false);
            if (currentSource is null || !string.Equals(currentSource.Revision, sourceEntry.Revision, StringComparison.Ordinal))
            {
                return Failure<FileTransferReceipt>(
                    FileProviderErrorCode.PreconditionFailed,
                    FilesText.RemoteProviderSourceChanged);
            }

            var committed = await CommitTemporaryAsync(
                destinationSession,
                temporaryPath,
                destination,
                request.DestinationPrecondition,
                cancellationToken).ConfigureAwait(false);
            if (!committed.IsSuccess)
            {
                return FileProviderResult<FileTransferReceipt>.Failure(committed.Error!);
            }

            temporaryExists = false;
            var sourceDeleted = false;
            if (request.Kind == FileTransferKind.Move)
            {
                progress?.Report(new FileTransferProgress(
                    FileTransferStage.DeletingSource,
                    sourceSize,
                    sourceSize));
                try
                {
                    await sourceSession
                        .DeleteFileAsync(source.RemotePath, cancellationToken)
                        .ConfigureAwait(false);
                    sourceDeleted = true;
                }
                catch (RemoteFileSessionException exception)
                {
                    return Failure<FileTransferReceipt>(
                        FileProviderErrorCode.PartialTransfer,
                        FilesText.RemoteProviderMoveDeleteFailed,
                        exception.Retryable);
                }
                catch (OperationCanceledException)
                {
                    return Failure<FileTransferReceipt>(
                        FileProviderErrorCode.PartialTransfer,
                        FilesText.RemoteProviderMoveDeleteCanceled);
                }
            }

            var destinationFile = ToFileEntry(request.Destination, committed.Value!.Entry);
            if (!destinationFile.IsSuccess)
            {
                return FileProviderResult<FileTransferReceipt>.Failure(destinationFile.Error!);
            }

            progress?.Report(new FileTransferProgress(
                FileTransferStage.Completed,
                sourceSize,
                sourceSize));
            return FileProviderResult<FileTransferReceipt>.Success(new FileTransferReceipt(
                request.Source,
                destinationFile.Value!,
                request.Kind,
                sourceSize,
                committed.Value.ReplacedExisting,
                sourceDeleted));
        }
        finally
        {
            if (temporaryExists)
            {
                await TryDeleteFileAsync(destinationSession, temporaryPath).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask<RemoteFileTransferSessions> OpenTransferSessionsAsync(
        CancellationToken cancellationToken)
    {
        if (_sessions is IRemoteFileTransferSessionFactory transferFactory)
        {
            return await transferFactory
                .OpenTransferSessionsAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        var source = await _sessions.OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var destination = await _sessions.OpenAsync(cancellationToken).ConfigureAwait(false);
            return new RemoteFileTransferSessions(source, destination);
        }
        catch
        {
            await source.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private bool PathsMayAlias(string sourcePath, string destinationPath) => string.Equals(sourcePath, destinationPath
, StringComparison.Ordinal) || (Capabilities.NameComparison != FileNameComparison.CaseSensitive
            && string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase));

    private bool DestinationMayBeDescendant(
        ResolvedRemotePath source,
        ResolvedRemotePath destination) =>
        destination.Path.IsDescendantOf(source.Path)
        || (Capabilities.NameComparison != FileNameComparison.CaseSensitive
            && destination.RemotePath.StartsWith(
                $"{source.RemotePath}/",
                StringComparison.OrdinalIgnoreCase));
}
