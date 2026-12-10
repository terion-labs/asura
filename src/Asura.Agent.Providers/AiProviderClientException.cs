using Asura.Agent;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.Agent.Providers;

internal sealed class AiProviderClientException : AgentProviderException
{
    public AiProviderClientException(
        AiProviderRuntimeErrorCode code,
        string stableCode,
        string message,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(stableCode, message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stableCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        RetryAfter = retryAfter;
    }

    public AiProviderRuntimeErrorCode Code { get; }

    public TimeSpan? RetryAfter { get; }

    /// <summary>
    /// The provider refused the request and said why with an error code of its
    /// own. Only that identifier is shown, never the provider's free text.
    /// </summary>
    /// <summary>
    /// The connection broke while the response was still arriving. It read as
    /// "the AI provider is unavailable" on a network that cuts long-lived
    /// connections, though the provider was fine.
    /// </summary>
    public static AiProviderClientException ConnectionLost(Exception innerException) =>
        new(
            AiProviderRuntimeErrorCode.ProviderUnavailable,
            "ai_provider_connection_lost",
            AgentText.ProviderConnectionDropped,
            innerException: innerException);

    /// <summary>No connection to the provider could be made at all.</summary>
    public static AiProviderClientException Unreachable(Exception innerException) =>
        new(
            AiProviderRuntimeErrorCode.ProviderUnavailable,
            "ai_provider_unreachable",
            AgentText.ProviderUnreachable,
            innerException: innerException);

    /// <summary>
    /// A response stream that ended in a failure event says why in it, as a
    /// refused request does in its body. Every such event read as "the AI
    /// provider is unavailable", so a conversation longer than the model reads
    /// was never compacted, and a rate limit or an exhausted quota looked like
    /// an outage. <paramref name="error"/> is the event's error, or the object
    /// that holds one.
    /// </summary>
    public static AiProviderClientException FromStreamFailure(System.Text.Json.JsonElement error)
    {
        var refusal = error.ValueKind == System.Text.Json.JsonValueKind.Object
            ? AiProviderRequestRefusal.Parse(System.Text.Encoding.UTF8.GetBytes(error.GetRawText()))
            : default;
        if (refusal.IsContextOverflow)
        {
            return Create(AiProviderRuntimeErrorCode.RequestTooLarge);
        }

        // An event's own type ("error") is not a reason.
        var code = string.Equals(refusal.Code, "error", StringComparison.OrdinalIgnoreCase) ? null : refusal.Code;
        return code?.ToLowerInvariant() switch
        {
            null => new(
                AiProviderRuntimeErrorCode.ProviderUnavailable,
                "ai_provider_unavailable",
                AgentText.ProviderEndedWithoutReason),
            "rate_limit_exceeded" or "rate_limit_error" or "rate_limited" =>
                Create(AiProviderRuntimeErrorCode.RateLimited),
            "insufficient_quota" or "quota_exceeded" or "billing_hard_limit_reached" =>
                Create(AiProviderRuntimeErrorCode.QuotaExceeded),
            "server_error" or "internal_error" or "api_error" or "overloaded_error" or "server_is_overloaded"
                or "service_unavailable" or "timeout" => new(
                    AiProviderRuntimeErrorCode.ProviderUnavailable,
                    "ai_provider_unavailable",
                    AgentText.ProviderUnavailableWithCode(code)),
            _ => Rejected(code),
        };
    }

    public static AiProviderClientException Rejected(string providerCode) =>
        new(
            AiProviderRuntimeErrorCode.RequestRejected,
            "ai_provider_request_rejected",
            AgentText.ProviderRejectedWithCode(providerCode));

    /// <summary>
    /// The provider sent something this version doesn't understand — a new
    /// kind of output, say — named so the failure says what changed. Only a
    /// short protocol identifier is kept. <paramref name="kind"/> is
    /// <c>output</c> or <c>stop</c>, the branch of the message to show.
    /// </summary>
    public static AiProviderClientException Unsupported(string kind, string identifier)
    {
        var safe = identifier is { Length: > 0 and <= 64 }
            && identifier.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '.' or '-')
                ? identifier
                : "unrecognized";
        return new(
            AiProviderRuntimeErrorCode.ProtocolError,
            "ai_provider_protocol_error",
            AgentText.ProviderUnsupportedResponsePart(kind, safe));
    }

    /// <summary>
    /// A response Asura could not read, naming the check that failed so a
    /// report pinpoints it. The site comes from Asura's code, never from the
    /// provider, so it is safe to show.
    /// </summary>
    public static AiProviderClientException Malformed(string site, Exception? innerException = null) =>
        new(
            AiProviderRuntimeErrorCode.ProtocolError,
            "ai_provider_protocol_error",
            AgentText.ProviderMalformedResponse(site),
            innerException: innerException);

    public static AiProviderClientException Create(
        AiProviderRuntimeErrorCode code,
        TimeSpan? retryAfter = null,
        Exception? innerException = null) =>
        code switch
        {
            AiProviderRuntimeErrorCode.InvalidConfiguration => new(
                code,
                "ai_provider_configuration_invalid",
                AgentText.ProviderConfigurationInvalid,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.CredentialUnavailable => new(
                code,
                "ai_provider_credential_unavailable",
                AgentText.ProviderCredentialUnavailable,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.AuthenticationFailed => new(
                code,
                "ai_provider_authentication_failed",
                AgentText.ProviderCredentialRejected,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.AccessDenied => new(
                code,
                "ai_provider_access_denied",
                AgentText.ProviderAccessDenied,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.ModelUnavailable => new(
                code,
                "ai_provider_model_unavailable",
                AgentText.ProviderModelUnavailable,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.RateLimited => new(
                code,
                "ai_provider_rate_limited",
                AgentText.ProviderRateLimited,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.QuotaExceeded => new(
                code,
                "ai_provider_quota_exceeded",
                AgentText.ProviderQuotaExceeded,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.ProviderUnavailable => new(
                code,
                "ai_provider_unavailable",
                AgentText.ProviderUnavailable,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.ProtocolError => new(
                code,
                "ai_provider_protocol_error",
                AgentText.ProviderInvalidResponse,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.RequestRejected => new(
                code,
                "ai_provider_request_rejected",
                AgentText.ProviderRequestRejected,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.RequestTooLarge => new(
                code,
                "ai_provider_request_too_large",
                AgentText.ProviderRequestTooLarge,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.ResponseTooLarge => new(
                code,
                "ai_provider_response_too_large",
                AgentText.ProviderResponseTooLarge,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.Timeout => new(
                code,
                "ai_provider_timeout",
                AgentText.ProviderRequestTimedOut,
                retryAfter,
                innerException),
            AiProviderRuntimeErrorCode.Cancelled => new(
                code,
                "ai_provider_cancelled",
                AgentText.ProviderRequestCanceled,
                retryAfter,
                innerException),
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
        };

}
