using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Exclr8Cef;

namespace Asura.Browser;

internal sealed partial class CefBrowserView
{
    private const int MaximumProductTextLength = 512;
    private readonly BrowserProductEventDispatch _productEvents;
    private CancellationTokenSource? _beforeUnload;
    private string? _activeFindText;
    private readonly Dictionary<int, string> _downloadFileNames = [];

    public bool StartFind(string searchText)
    {
        ArgumentNullException.ThrowIfNull(searchText);
        if (_disposed
            || string.IsNullOrWhiteSpace(searchText)
            || _browser is not { IsInitialized: true } browser)
        {
            return false;
        }

        _activeFindText = searchText;
        browser.Find(searchText, forward: true, matchCase: false, findNext: false);
        return true;
    }

    public bool FindNext(BrowserFindDirection direction)
    {
        if (_disposed
            || !Enum.IsDefined(direction)
            || _activeFindText is not { } searchText
            || _browser is not { IsInitialized: true } browser)
        {
            return false;
        }

        browser.Find(
            searchText,
            forward: direction == BrowserFindDirection.Next,
            matchCase: false,
            findNext: true);
        return true;
    }

    public bool StopFind()
    {
        _activeFindText = null;
        if (_disposed || _browser is not { IsInitialized: true } browser)
        {
            return false;
        }

        browser.StopFinding(clearSelection: true);
        return true;
    }

    private void OnJavaScriptDialog(object? sender, JsDialogEventArgs args)
    {
        if (args.Type == Cef.JsDialogType.BeforeUnload)
        {
            var navigation = _activeNavigation;
            Dispatcher.UIThread.Post(() => _ = ConfirmBeforeUnloadAsync(sender, navigation, args));
            return;
        }

        args.Cancel();
        PublishProductEvent(new BrowserProductEvent.JavaScriptDialogBlocked(
            args.Type switch
            {
                Cef.JsDialogType.Alert => BrowserJavaScriptDialogKind.Alert,
                Cef.JsDialogType.Confirm => BrowserJavaScriptDialogKind.Confirmation,
                Cef.JsDialogType.Prompt => BrowserJavaScriptDialogKind.Prompt,
                _ => BrowserJavaScriptDialogKind.Alert,
            },
            Bound(args.Message)));
    }

    private async Task ConfirmBeforeUnloadAsync(
        object? sender,
        ActiveNativeNavigation? navigation,
        JsDialogEventArgs args)
    {
        bool IsCurrent() => !_disposed && ReferenceEquals(sender, _browser)
            && ReferenceEquals(navigation, _activeNavigation);

        if (!IsCurrent() || _beforeUnload is not null)
        {
            args.Cancel();
            return;
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _beforeUnload = lifetime;
        var confirmed = false;
        void CancelOnDetach(object? source, Avalonia.VisualTreeAttachmentEventArgs e) => lifetime.Cancel();
        _view.DetachedFromVisualTree += CancelOnDetach;
        try
        {
            if (navigation?.StopRequested != true
                && _contentPolicy != CefBrowserContentPolicy.RestrictedLocalPreview
                && _view.GetVisualAncestors().OfType<IBrowserBeforeUnloadPrompt>().FirstOrDefault() is { } host)
            {
                // The binding does not expose CEF's is_reload flag. Only label
                // the action Reload when the host actually requested one.
                confirmed = await host.ConfirmBeforeUnloadAsync(
                    navigation?.IsReload == true, lifetime.Token).ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // The owning view went away or Stop was requested.
        }
        catch (InvalidOperationException exception)
        {
            SecretSafeDiagnosticProjection.WriteTrace("browser.before-unload.failed", exception);
        }
        finally
        {
            _view.DetachedFromVisualTree -= CancelOnDetach;
            _beforeUnload = null;
            if (confirmed && !lifetime.IsCancellationRequested && IsCurrent())
            {
                args.Continue();
            }
            else
            {
                args.Cancel();
                // Staying can suppress LoadStart and LoadError entirely. Release
                // this request so the next reload or navigation can start.
                if (navigation is not null && IsCurrent())
                {
                    _queuedAddress = null;
                    CompleteNavigation(null, isSuccess: false, wasStopped: true);
                }
            }
        }
    }

    /// <summary>
    /// A page's file picker, and a download's Save As, open the system's own
    /// picker: an upload button, a folder upload, a page's save. Only what the
    /// person picks reaches the page; dismissing the picker cancels.
    /// </summary>
    private void OnFileDialog(object? sender, FileDialogEventArgs args)
    {
        _ = sender;
        Dispatcher.UIThread.Post(() => _ = ChooseFilesAsync(args));
    }

    private async Task ChooseFilesAsync(FileDialogEventArgs args)
    {
        string[] paths = [];
        try
        {
            if (!_disposed && TopLevel.GetTopLevel(_view)?.StorageProvider is { } storage)
            {
                paths = await PickAsync(storage, args).ConfigureAwait(true);
            }
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or InvalidOperationException)
        {
            SecretSafeDiagnosticProjection.WriteTrace(
                "browser.file-dialog.failed",
                exception);
        }

        // Nothing picked cancels: a download then reports itself cancelled.
        // So does a path CEF could not carry intact (FileDialogPaths).
        if (paths.Length == 0 || _disposed || !FileDialogPaths.CanReachThePage(paths))
        {
            args.Cancel();
        }
        else
        {
            args.Continue(paths);
        }
    }

    private static async Task<string[]> PickAsync(
        IStorageProvider storage,
        FileDialogEventArgs args)
    {
        var title = string.IsNullOrWhiteSpace(args.Title) ? null : args.Title;
        switch (args.Mode)
        {
            case Cef.FileDialogMode.Save when storage.CanSave:
                var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = title ?? CommonText.Save,
                    SuggestedFileName = Path.GetFileName(args.DefaultPath),
                    SuggestedStartLocation = await storage
                        .TryGetWellKnownFolderAsync(WellKnownFolder.Downloads)
                        .ConfigureAwait(true),
                    FileTypeChoices = PageFileTypes.From(args.AcceptFilters),
                    ShowOverwritePrompt = true,
                }).ConfigureAwait(true);
                return file?.TryGetLocalPath() is { } path ? [path] : [];
            case Cef.FileDialogMode.OpenFolder when storage.CanPickFolder:
                return LocalPaths(await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = title,
                }).ConfigureAwait(true));
            case Cef.FileDialogMode.Open or Cef.FileDialogMode.OpenMultiple when storage.CanOpen:
                return LocalPaths(await storage.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = args.Mode == Cef.FileDialogMode.OpenMultiple,
                    FileTypeFilter = PageFileTypes.From(args.AcceptFilters),
                }).ConfigureAwait(true));
            default:
                return [];
        }
    }

    private static string[] LocalPaths(IEnumerable<IStorageItem> items) =>
        [.. items.Select(item => item.TryGetLocalPath()).OfType<string>()];

    private void OnDownloadStarting(object? sender, DownloadStartingEventArgs args)
    {
        _ = sender;
        var fileName = SafeDownloadFileName(args.SuggestedName, args.DownloadId);
        try
        {
            var downloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
            args.Continue(Path.Combine(downloads, fileName), showDialog: true);
            _downloadFileNames[args.DownloadId] = fileName;
            PublishProductEvent(new BrowserProductEvent.DownloadRequested(
                args.DownloadId,
                fileName,
                args.TotalBytes >= 0 ? args.TotalBytes : null));
        }
        catch
        {
            args.Cancel();
            PublishProductEvent(new BrowserProductEvent.DownloadCancelled(
                args.DownloadId));
        }
    }

    private void OnDownloadProgress(object? sender, DownloadProgressEventArgs args)
    {
        _ = sender;
        var fileName = _downloadFileNames.GetValueOrDefault(
            args.DownloadId,
            $"download-{args.DownloadId}");
        BrowserProductEvent productEvent = args.State switch
        {
            Cef.DownloadState.InProgress =>
                new BrowserProductEvent.DownloadProgressed(
                    args.DownloadId,
                    fileName,
                    args.ReceivedBytes,
                    args.TotalBytes >= 0 ? args.TotalBytes : null,
                    args.PercentComplete >= 0 ? args.PercentComplete : null),
            Cef.DownloadState.Complete =>
                new BrowserProductEvent.DownloadCompleted(
                    args.DownloadId,
                    string.IsNullOrWhiteSpace(args.FullPath)
                        ? fileName
                        : Bound(Path.GetFileName(args.FullPath))),
            Cef.DownloadState.Canceled =>
                new BrowserProductEvent.DownloadCancelled(args.DownloadId),
            _ => new BrowserProductEvent.DownloadCancelled(args.DownloadId),
        };
        if (args.State is not Cef.DownloadState.InProgress)
        {
            _downloadFileNames.Remove(args.DownloadId);
        }

        PublishProductEvent(productEvent);
    }

    private void OnFindResult(object? sender, FindResultEventArgs args)
    {
        _ = sender;
        PublishProductEvent(new BrowserProductEvent.FindUpdated(
            args.Count,
            args.ActiveMatchOrdinal,
            args.FinalUpdate));
    }

    private void BlockPermission(object? sender, PermissionRequestEventArgs args)
    {
        _ = sender;
        args.Deny();
        PublishProductEvent(new BrowserProductEvent.PermissionDenied(
            Bound(args.Origin),
            MapPermissions(args.RequestedPermissions)));
    }

    private void BlockMediaAccess(object? sender, MediaAccessRequestEventArgs args)
    {
        _ = sender;
        args.Deny();
        var permissions = BrowserPermissionKind.None;
        if (args.RequestedPermissions.HasFlag(Cef.MediaAccessPermissions.DeviceAudioCapture))
        {
            permissions |= BrowserPermissionKind.Microphone;
        }

        if (args.RequestedPermissions.HasFlag(Cef.MediaAccessPermissions.DeviceVideoCapture))
        {
            permissions |= BrowserPermissionKind.Camera;
        }

        if ((args.RequestedPermissions
                & (Cef.MediaAccessPermissions.DesktopAudioCapture
                    | Cef.MediaAccessPermissions.DesktopVideoCapture)) != 0)
        {
            permissions |= BrowserPermissionKind.ScreenCapture;
        }

        PublishProductEvent(new BrowserProductEvent.PermissionDenied(
            Bound(args.Origin),
            permissions == BrowserPermissionKind.None
                ? BrowserPermissionKind.Other
                : permissions));
    }

    private void BlockCertificateError(object? sender, CertErrorEventArgs args)
    {
        _ = sender;
        args.Cancel();
        if (!BrowserAddress.TryParse(args.RequestUrl, out var address))
        {
            address = BrowserAddress.Blank;
        }

        PublishProductEvent(new BrowserProductEvent.CertificateRejected(
            address,
            MapCertificateError(args.ErrorCode),
            Bound(args.SubjectCommonName),
            Bound(args.IssuerCommonName)));
    }

    private void PublishProductEvent(BrowserProductEvent productEvent) =>
        _productEvents.Publish(productEvent);

    internal static NativeBrowserLoadFailureKind MapLoadFailure(
        Cef.CefErrorCode errorCode) => errorCode switch
        {
            Cef.CefErrorCode.TimedOut => NativeBrowserLoadFailureKind.TimedOut,
            Cef.CefErrorCode.InternetDisconnected
                or Cef.CefErrorCode.NameNotResolved
                or Cef.CefErrorCode.AddressUnreachable
                or Cef.CefErrorCode.ConnectionFailed
                or Cef.CefErrorCode.ConnectionClosed
                or Cef.CefErrorCode.ConnectionReset
                or Cef.CefErrorCode.ConnectionRefused
                or Cef.CefErrorCode.TunnelConnectionFailed =>
                    NativeBrowserLoadFailureKind.NetworkUnavailable,
            Cef.CefErrorCode.CertCommonNameInvalid
                or Cef.CefErrorCode.CertDateInvalid
                or Cef.CefErrorCode.CertAuthorityInvalid
                or Cef.CefErrorCode.CertContainsErrors
                or Cef.CefErrorCode.CertNoRevocationMechanism
                or Cef.CefErrorCode.CertUnableToCheckRevocation
                or Cef.CefErrorCode.CertRevoked
                or Cef.CefErrorCode.CertInvalid =>
                    NativeBrowserLoadFailureKind.CertificateRejected,
            _ => NativeBrowserLoadFailureKind.Other,
        };

    internal static BrowserCertificateErrorKind MapCertificateError(
        Cef.CefErrorCode errorCode) => errorCode switch
        {
            Cef.CefErrorCode.CertCommonNameInvalid =>
                BrowserCertificateErrorKind.NameMismatch,
            Cef.CefErrorCode.CertDateInvalid =>
                BrowserCertificateErrorKind.ExpiredOrNotYetValid,
            Cef.CefErrorCode.CertAuthorityInvalid =>
                BrowserCertificateErrorKind.UntrustedAuthority,
            Cef.CefErrorCode.CertRevoked => BrowserCertificateErrorKind.Revoked,
            _ => BrowserCertificateErrorKind.Invalid,
        };

    internal static BrowserPermissionKind MapPermissions(
        Cef.PermissionRequestType permissions)
    {
        var result = BrowserPermissionKind.None;
        if ((permissions & (Cef.PermissionRequestType.CameraPanTiltZoom
                | Cef.PermissionRequestType.CameraStream)) != 0)
        {
            result |= BrowserPermissionKind.Camera;
        }

        if (permissions.HasFlag(Cef.PermissionRequestType.MicStream))
        {
            result |= BrowserPermissionKind.Microphone;
        }

        if (permissions.HasFlag(Cef.PermissionRequestType.Geolocation))
        {
            result |= BrowserPermissionKind.Location;
        }

        if (permissions.HasFlag(Cef.PermissionRequestType.Notifications))
        {
            result |= BrowserPermissionKind.Notifications;
        }

        if (permissions.HasFlag(Cef.PermissionRequestType.Clipboard))
        {
            result |= BrowserPermissionKind.Clipboard;
        }

        if (permissions.HasFlag(Cef.PermissionRequestType.FileSystemAccess))
        {
            result |= BrowserPermissionKind.FileSystem;
        }

        if ((permissions & (Cef.PermissionRequestType.StorageAccess
                | Cef.PermissionRequestType.TopLevelStorageAccess
                | Cef.PermissionRequestType.DiskQuota)) != 0)
        {
            result |= BrowserPermissionKind.Storage;
        }

        const Cef.PermissionRequestType known =
            Cef.PermissionRequestType.CameraPanTiltZoom
            | Cef.PermissionRequestType.CameraStream
            | Cef.PermissionRequestType.MicStream
            | Cef.PermissionRequestType.Geolocation
            | Cef.PermissionRequestType.Notifications
            | Cef.PermissionRequestType.Clipboard
            | Cef.PermissionRequestType.FileSystemAccess
            | Cef.PermissionRequestType.StorageAccess
            | Cef.PermissionRequestType.TopLevelStorageAccess
            | Cef.PermissionRequestType.DiskQuota;
        if ((permissions & ~known) != 0 || result == BrowserPermissionKind.None)
        {
            result |= BrowserPermissionKind.Other;
        }

        return result;
    }

    private static string SafeDownloadFileName(string value, int downloadId)
    {
        var name = Path.GetFileName(value);
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return string.IsNullOrWhiteSpace(name)
            ? $"download-{downloadId}"
            : Bound(name);
    }

    private static string Bound(string? value)
    {
        var safe = (value ?? string.Empty).Replace('\0', '\uFFFD');
        return safe.Length <= MaximumProductTextLength
            ? safe
            : safe[..MaximumProductTextLength];
    }
}
