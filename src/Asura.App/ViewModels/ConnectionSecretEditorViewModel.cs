using System.Text;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>Creates a vault entry scoped to the connection draft's stable identity.</summary>
public sealed class ConnectionSecretEditorViewModel(
    ISecretVault vault,
    SecretScope scope,
    SecretKind kind,
    string label) : ObservableObject
{
    private readonly SecretRef _reference = SecretRef.New();
    private string _label = label;
    private string _value = string.Empty;
    private string _error = string.Empty;
    private bool _isSaving;

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public string Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }

    public string Error
    {
        get => _error;
        private set
        {
            if (SetProperty(ref _error, value))
            {
                ReportError(value);
            }
        }
    }

    public bool IsSaving
    {
        get => _isSaving;
        private set => SetProperty(ref _isSaving, value);
    }

    public string StorageHint => vault.Availability.CanPersist
        ? ConnectionsText.ConnectionCredentialStorageHint(PlatformTerms.SecretStore)
        : vault.Availability.Message;

    public string Title => kind == SecretKind.PrivateKey ? ConnectionsText.AddPrivateKeyTitle : ConnectionsText.AddCredentialTitle;

    public bool IsMultiline => kind is SecretKind.PrivateKey or SecretKind.Other;

    public string ValueHint => kind switch
    {
        SecretKind.PrivateKey => ConnectionsText.PrivateKeyValueHint,
        SecretKind.Other => ConnectionsText.S3CredentialValueHint,
        SecretKind.Passphrase => ConnectionsText.PassphraseValueHint,
        _ => ConnectionsText.PasswordValueHint,
    };

    public async Task<SecretMetadata?> SaveAsync(CancellationToken cancellationToken)
    {
        if (IsSaving)
        {
            return null;
        }

        Error = string.Empty;
        if (string.IsNullOrWhiteSpace(Label) || string.IsNullOrEmpty(Value))
        {
            Error = ConnectionsText.CredentialLabelAndValueRequired;
            return null;
        }

        IsSaving = true;
        try
        {
            using var material = SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(Value));
            Value = string.Empty;
            var request = new CreateSecretRequest(_reference, Label.Trim(), kind, scope,
                new SecretUsePurpose(SecretUseKind.UserManagement, scope.OwnerId!));
            var result = await vault.CreateAsync(request, material, cancellationToken);
            if (result is SecretVaultResult<SecretMetadata>.Success success)
            {
                return success.Value;
            }

            Error = SecretVaultError.Create(((SecretVaultResult<SecretMetadata>.Failure)result).Error.Code).Message;
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception)
        {
            // Provider exceptions can include input values; only show a fixed message.
            Error = ConnectionsText.CredentialSaveFailed(PlatformTerms.SecretStore);
            return null;
        }
        finally
        {
            Value = string.Empty;
            IsSaving = false;
        }
    }
}
