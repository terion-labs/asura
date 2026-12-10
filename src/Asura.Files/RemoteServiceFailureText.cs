using System.Globalization;
using System.Net;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.Files;

/// <summary>
/// Sentences for failures reported by an HTTP file service (WebDAV, S3). HTTP
/// libraries and SDKs word their messages for developers and can quote URLs,
/// so the message people read comes from here, and the status or exception
/// goes to secret-safe diagnostics. The Files panel adds what to do next from
/// the error code.
/// </summary>
internal static class RemoteServiceFailureText
{
    /// <summary>
    /// Describes an HTTP status from <paramref name="service"/>, <c>s3</c> or
    /// <c>webdav</c>, and records the status in diagnostics.
    /// </summary>
    public static string ForStatus(
        string service,
        string diagnosticPrefix,
        HttpStatusCode status,
        bool targetMustNotExist = false)
    {
        var statusNumber = (int)status;
        SecretSafeDiagnosticProjection.WriteTrace(
            string.Create(CultureInfo.InvariantCulture, $"{diagnosticPrefix}.http-{statusNumber}"),
            SecretSafeDiagnosticKind.Unexpected);
        return status switch
        {
            HttpStatusCode.PreconditionFailed when targetMustNotExist => FilesText.RemoteServiceNameExists(service),
            HttpStatusCode.PreconditionFailed => FilesText.RemoteServiceItemChanged(service),
            HttpStatusCode.BadRequest => FilesText.RemoteServiceBadRequest(service),
            HttpStatusCode.Unauthorized => FilesText.RemoteServiceSignInRejected(service),
            HttpStatusCode.Forbidden => FilesText.RemoteServiceForbidden(service),
            HttpStatusCode.NotFound => FilesText.RemoteServiceItemGone(service),
            HttpStatusCode.MethodNotAllowed => FilesText.RemoteServiceUnsupported(service),
            HttpStatusCode.Conflict => FilesText.RemoteServiceConflict(service),
            HttpStatusCode.RequestedRangeNotSatisfiable => FilesText.RemoteServiceRangeUnavailable(service),
            (HttpStatusCode)423 => FilesText.RemoteServiceItemLocked(service),
            (HttpStatusCode)507 => FilesText.RemoteServiceStorageFull(service),
            (HttpStatusCode)207 => FilesText.RemoteServicePartial(service),
            HttpStatusCode.TooManyRequests => FilesText.RemoteServiceBusy(service),
            >= HttpStatusCode.InternalServerError => FilesText.RemoteServiceServerError(service),
            _ => FilesText.RemoteServiceFailed(service),
        };
    }

    /// <summary>
    /// Describes a transport failure talking to <paramref name="service"/> and
    /// records the exception in diagnostics.
    /// </summary>
    public static string ForException(string service, string diagnosticPrefix, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        SecretSafeDiagnosticProjection.WriteTrace($"{diagnosticPrefix}.request-failed", exception);
        return exception switch
        {
            OperationCanceledException or TimeoutException => FilesText.RemoteServiceTimedOut(service),
            EndOfStreamException => FilesText.RemoteServiceClosedEarly(service),
            System.Xml.XmlException => FilesText.RemoteServiceUnreadableReply(service),
            HttpRequestException => FilesText.RemoteServiceUnreachable(service),
            _ => FilesText.RemoteServiceInterrupted(service),
        };
    }
}
