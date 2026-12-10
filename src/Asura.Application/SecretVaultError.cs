using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.Application;

public sealed record SecretVaultError(
    SecretVaultErrorCode Code,
    string StableCode,
    string Message,
    bool Retryable)
{
    public static SecretVaultError Create(SecretVaultErrorCode code, bool retryable = false) =>
        code switch
        {
            SecretVaultErrorCode.InvalidRequest =>
                new(code, "secret_invalid_request", SettingsText.SecretVaultInvalidRequest, retryable),
            SecretVaultErrorCode.Unavailable =>
                new(code, "secret_vault_unavailable", SettingsText.SecretVaultUnavailable(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.NotFound =>
                new(code, "secret_not_found", SettingsText.SecretVaultNotFound(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.AlreadyExists =>
                new(code, "secret_already_exists", SettingsText.SecretVaultAlreadyExists(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.AccessDenied =>
                new(code, "secret_access_denied", SettingsText.SecretVaultAccessDenied(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.AuthenticationRequired =>
                new(code, "secret_authentication_required", SettingsText.SecretVaultAuthenticationRequired(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.UserCancelled =>
                new(code, "secret_user_cancelled", SettingsText.SecretVaultCancelled, retryable),
            SecretVaultErrorCode.CorruptEntry =>
                new(code, "secret_entry_corrupt", SettingsText.SecretVaultCorruptEntry(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.PlatformFailure =>
                new(code, "secret_platform_failure", SettingsText.SecretVaultPlatformFailure(PlatformTerms.SecretStore), retryable),
            SecretVaultErrorCode.AuditPersistenceFailure =>
                new(
                    code,
                    "secret_audit_persistence_failure",
                    SettingsText.SecretVaultAuditFailed,
                    false),
            SecretVaultErrorCode.Cancelled =>
                new(code, "secret_operation_cancelled", SettingsText.SecretVaultCancelled, retryable),
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
        };
}
