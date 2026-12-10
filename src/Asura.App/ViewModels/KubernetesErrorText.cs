using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>What the Kubernetes panel was doing when a request failed.</summary>
internal enum KubernetesActivity
{
    /// <summary>Listing, inspecting, watching, or reading logs.</summary>
    Request,

    /// <summary>Opening the session with the connection's settings.</summary>
    Connect,

    /// <summary>Reviewing or applying a manifest the person edited.</summary>
    ManifestEdit,

    /// <summary>Reviewing or confirming a scale, restart, or delete.</summary>
    ResourceChange,

    /// <summary>Reviewing or confirming a Helm upgrade, rollback, or uninstall.</summary>
    HelmChange,

    /// <summary>Reviewing or confirming a cordon, uncordon, or drain.</summary>
    NodeMaintenance,

    /// <summary>Browsing Helm releases or a release's history.</summary>
    Helm,

    /// <summary>Reading current CPU and memory usage.</summary>
    Metrics,

    /// <summary>Reading a pod's usage history from a metrics service.</summary>
    MetricHistory,

    /// <summary>Keeping a port forward open.</summary>
    PortForward,

    /// <summary>Reading a kubeconfig file in the connection editor.</summary>
    ConfigurationReview,
}

/// <summary>
/// A Kubernetes request failure as a person reads it: what happened and what
/// to do next, chosen by the failure's code.
///
/// The panel used to show the request exception's own message, which is
/// written by the client layer for diagnostics: it names HTTP status codes
/// ("The Kubernetes API returned HTTP 503."), raw error codes ("Kubernetes
/// request failed: Forbidden."), and internal limits ("The mutation body is
/// not valid JSON."). The code says enough to choose a sentence; the message
/// goes to secret-safe diagnostics with the code.
///
/// <see cref="KubernetesErrorCode.InvalidConfiguration"/> covers both the
/// connection's settings and what the person entered (a namespace, a
/// manifest, Helm values), so the activity decides which one the sentence
/// points at.
/// </summary>
internal static class KubernetesErrorText
{
    public static string Describe(
        KubernetesRequestException exception,
        KubernetesActivity activity = KubernetesActivity.Request)
    {
        ArgumentNullException.ThrowIfNull(exception);
        SecretSafeDiagnostics.WriteTrace(DiagnosticCode(activity), exception);
        return activity switch
        {
            KubernetesActivity.ConfigurationReview => ReviewText(exception.Code),
            KubernetesActivity.PortForward => ForwardText(exception.Code),
            _ when exception.Code == KubernetesErrorCode.InvalidConfiguration => InputText(activity),
            KubernetesActivity.Helm or KubernetesActivity.HelmChange when exception.Code == KubernetesErrorCode.Unsupported =>
                KubernetesText.HelmUnavailableError,
            KubernetesActivity.Helm when exception.Code == KubernetesErrorCode.Forbidden =>
                KubernetesText.HelmForbiddenError,
            KubernetesActivity.Metrics or KubernetesActivity.MetricHistory
                when exception.Code is KubernetesErrorCode.Unsupported or KubernetesErrorCode.NotFound =>
                KubernetesText.MetricsUnavailableError,
            KubernetesActivity.Metrics or KubernetesActivity.MetricHistory
                when exception.Code == KubernetesErrorCode.Forbidden =>
                KubernetesText.MetricsForbiddenError,
            _ => RequestText(exception.Code),
        };
    }

    /// <summary>What to check when the request itself was refused before it was sent.</summary>
    private static string InputText(KubernetesActivity activity) => activity switch
    {
        KubernetesActivity.Connect =>
            KubernetesText.ConnectSettingsError,
        KubernetesActivity.ManifestEdit =>
            KubernetesText.ManifestInputError,
        KubernetesActivity.ResourceChange =>
            KubernetesText.ResourceChangeInputError,
        KubernetesActivity.HelmChange =>
            KubernetesText.HelmChangeInputError,
        KubernetesActivity.NodeMaintenance =>
            KubernetesText.NodeChangeInputError,
        KubernetesActivity.Helm =>
            KubernetesText.HelmInputError,
        KubernetesActivity.Metrics or KubernetesActivity.MetricHistory =>
            KubernetesText.MetricsInputError,
        _ =>
            KubernetesText.RequestInputError,
    };

    /// <summary>
    /// True when the failure is about what the person entered for a change,
    /// not about the table or the connection, so the table's status stays.
    /// </summary>
    public static bool IsRefusedChange(KubernetesRequestException exception, KubernetesActivity activity) =>
        exception.Code == KubernetesErrorCode.InvalidConfiguration
        && activity is KubernetesActivity.ManifestEdit or KubernetesActivity.ResourceChange
            or KubernetesActivity.HelmChange or KubernetesActivity.NodeMaintenance;

    private static string RequestText(KubernetesErrorCode code) => code switch
    {
        KubernetesErrorCode.Unauthorized =>
            KubernetesText.UnauthorizedError,
        KubernetesErrorCode.Forbidden =>
            KubernetesText.ForbiddenError,
        KubernetesErrorCode.NotFound =>
            KubernetesText.NotFoundError,
        KubernetesErrorCode.Conflict =>
            KubernetesText.ConflictError,
        KubernetesErrorCode.ResourceExpired =>
            KubernetesText.ResourceExpiredError,
        KubernetesErrorCode.TooManyRequests =>
            KubernetesText.TooManyRequestsError,
        KubernetesErrorCode.ServerUnavailable =>
            KubernetesText.ServerUnavailableError,
        KubernetesErrorCode.InvalidResponse =>
            KubernetesText.InvalidResponseError,
        KubernetesErrorCode.ResponseTooLarge =>
            KubernetesText.ResponseTooLargeError,
        KubernetesErrorCode.TargetChanged =>
            KubernetesText.TargetChangedError,
        KubernetesErrorCode.ConnectionFailed =>
            KubernetesText.ConnectionFailedError,
        KubernetesErrorCode.Unsupported =>
            KubernetesText.UnsupportedError,
        _ => KubernetesText.RequestFailedError,
    };

    private static string ForwardText(KubernetesErrorCode code) => code switch
    {
        KubernetesErrorCode.ConnectionFailed or KubernetesErrorCode.ServerUnavailable =>
            KubernetesText.ForwardConnectionLostError,
        KubernetesErrorCode.Forbidden =>
            KubernetesText.ForwardForbiddenError,
        KubernetesErrorCode.NotFound or KubernetesErrorCode.TargetChanged =>
            KubernetesText.ForwardTargetGoneError,
        _ => KubernetesText.ForwardStoppedError,
    };

    private static string ReviewText(KubernetesErrorCode code) => code switch
    {
        KubernetesErrorCode.InvalidConfiguration =>
            KubernetesText.KubeconfigUnreadableError,
        KubernetesErrorCode.Unsupported =>
            KubernetesText.KubeconfigReviewUnsupportedError,
        _ => KubernetesText.KubeconfigReviewFailedError,
    };

    private static string DiagnosticCode(KubernetesActivity activity) => activity switch
    {
        KubernetesActivity.Helm => "kubernetes.helm.failed",
        KubernetesActivity.Metrics => "kubernetes.metrics.failed",
        KubernetesActivity.MetricHistory => "kubernetes.metric-history.failed",
        KubernetesActivity.PortForward => "kubernetes.forward.failed",
        KubernetesActivity.ConfigurationReview => "kubernetes.kubeconfig.review.failed",
        KubernetesActivity.Connect => "kubernetes.connect.failed",
        KubernetesActivity.ManifestEdit => "kubernetes.manifest.failed",
        KubernetesActivity.ResourceChange => "kubernetes.change.failed",
        KubernetesActivity.HelmChange => "kubernetes.helm-change.failed",
        KubernetesActivity.NodeMaintenance => "kubernetes.node.failed",
        _ => "kubernetes.request.failed",
    };
}
