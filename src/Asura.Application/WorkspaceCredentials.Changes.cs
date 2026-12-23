using System.Text.Json;
using Asura.Core;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    // Compatibility with callers that predate store enrollment.
    public Task<bool> AddAsync(WorkspaceId? workspace, bool global, CredentialRegistration item,
        SecretMaterial? password, CancellationToken cancellationToken) =>
        SaveAsync(workspace, global, null, item, password, null, false, cancellationToken);

    public Task<bool> AddAsync(WorkspaceId? workspace, bool global, CredentialRegistration item,
        SecretMaterial? password, SecretMaterial? oneTimeSecret, CancellationToken cancellationToken) =>
        item.StoreId is null ? Task.FromResult(false)
            : SaveAsync(workspace, global, null, item, password, oneTimeSecret, false, cancellationToken);

    public Task<bool> UpdateAsync(WorkspaceId? workspace, WorkspaceCredential selected, CredentialRegistration item,
        SecretMaterial? password, SecretMaterial? oneTimeSecret, bool removeOneTimeCode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return SaveAsync(workspace, selected.Owner is null, selected, item, password,
            oneTimeSecret, removeOneTimeCode, cancellationToken);
    }

    private async Task<bool> SaveAsync(WorkspaceId? workspace, bool global, WorkspaceCredential? selected,
        CredentialRegistration item, SecretMaterial? password, SecretMaterial? setup, bool removeCode, CancellationToken cancellationToken)
    {
        using var session = Session(cancellationToken);
        var token = session.Token;
        if (token.IsCancellationRequested || !IsValid(item) || !global && workspace is null
            || selected is null && item.Provider is null && password is null
            || item.Provider is not null && (password is not null || setup is not null)
            || setup is not null && (removeCode || item.Destination.Profile is not null)
            || selected is not null && !SameTarget(selected, item))
        {
            return false;
        }

        using var seed = setup is null ? null : LocalOneTimeCode.Decode(setup);
        if (setup is not null && seed is null || !await EnterAsync(token).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            var owner = global ? null : workspace;
            if (selected is not null
                ? !await CurrentAsync(workspace, selected, token).ConfigureAwait(false)
                : !await MatchesStoreAsync(owner, item, token).ConfigureAwait(false))
            {
                return false;
            }

            var previous = selected?.Registration;
            var registration = item with
            {
                // Keep implicit membership for v1 records so the store survives deletion of the original entry.
                StoreId = item.StoreId?.Value.StartsWith("legacy-", StringComparison.Ordinal) == true ? null : item.StoreId,
                Revision = selected is null ? Guid.Empty : Guid.NewGuid(),
                PasswordVersion = selected is not null && password is not null ? Guid.NewGuid() : previous?.PasswordVersion ?? Guid.Empty,
                HasOneTimeCode = seed is not null || !removeCode && previous?.HasOneTimeCode == true,
                CodeVersion = seed is not null ? Guid.NewGuid() : removeCode ? Guid.Empty : previous?.CodeVersion ?? Guid.Empty,
            };
            var next = new WorkspaceCredential(selected?.Id ?? SecretRef.New(), owner, registration);
            return await CommitAsync(selected, next, password, seed, token).ConfigureAwait(false);
        }
        finally
        {
            _changes.Release();
        }
    }

    private static bool SameTarget(WorkspaceCredential selected, CredentialRegistration item)
    {
        var saved = selected.Registration;
        return saved.Destination == item.Destination && saved.Provider == item.Provider
            && string.Equals(saved.Entry, item.Entry, StringComparison.Ordinal)
            && string.Equals(saved.Source, item.Source, StringComparison.Ordinal)
            && (saved.StoreId == item.StoreId || item.StoreId == StoreIdFor(selected));
    }

    // Stage freshly protected fields first. Only replacing the registration commits
    // their IDs. An edit never has to read the previous password or setup key.
    private async Task<bool> CommitAsync(WorkspaceCredential? previous, WorkspaceCredential next,
        SecretMaterial? password, SecretMaterial? seed, CancellationToken token)
    {
        var scope = Scope(next.Owner);
        var purpose = Purpose(scope);
        var stagedPassword = false;
        var stagedCode = false;
        var committed = false;
        using var metadata = SecretMaterial.TakeOwnership(JsonSerializer.SerializeToUtf8Bytes(
            next.Registration, CredentialJsonContext.Default.CredentialRegistration));
        try
        {
            if (password is not null)
            {
                stagedPassword = await CreateAsync(Passwords,
                    new(PasswordId(next), PasswordLabel, SecretKind.Password, scope, purpose), password, token).ConfigureAwait(false);
                if (!stagedPassword)
                {
                    return false;
                }
            }

            if (seed is not null)
            {
                stagedCode = await CreateAsync(Passwords,
                    new(CodeId(next), CodeLabel, SecretKind.Token, scope, purpose), seed, token).ConfigureAwait(false);
                if (!stagedCode)
                {
                    return false;
                }
            }

            if (token.IsCancellationRequested)
            {
                return false;
            }

            if (previous is null)
            {
                committed = await CreateAsync(vault, new(next.Id, RegistrationLabel, SecretKind.Other, scope, purpose),
                    metadata, token).ConfigureAwait(false);
                return committed && !token.IsCancellationRequested;
            }

            var replaced = await vault.ReplaceAsync(new(next.Id, scope, purpose), metadata, token).ConfigureAwait(false);
            if (replaced is SecretVaultResult<SecretMetadata>.Failure { Error.Code: SecretVaultErrorCode.AuditPersistenceFailure })
            {
                // The platform may already have committed. Keep both versions if the audit
                // failure prevents verifying which one the registration now references.
                committed = true;
                return false;
            }

            committed = replaced is SecretVaultResult<SecretMetadata>.Success;
            if (committed && stagedPassword)
            {
                _ = await DeleteAsync(Passwords, PasswordId(previous), scope, CancellationToken.None).ConfigureAwait(false);
            }

            if (committed && previous.Registration.HasOneTimeCode && (stagedCode || !next.Registration.HasOneTimeCode))
            {
                _ = await DeleteAsync(Passwords, CodeId(previous), scope, CancellationToken.None).ConfigureAwait(false);
            }

            return committed && !token.IsCancellationRequested;
        }
        finally
        {
            if (!committed && stagedPassword)
            {
                _ = await DeleteAsync(Passwords, PasswordId(next), scope, CancellationToken.None).ConfigureAwait(false);
            }

            if (!committed && stagedCode)
            {
                _ = await DeleteAsync(Passwords, CodeId(next), scope, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    private static async Task<bool> CreateAsync(ISecretVault store, CreateSecretRequest request, SecretMaterial material,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        var result = await store.CreateAsync(request, material, cancellationToken).ConfigureAwait(false);
        if (result is SecretVaultResult<SecretMetadata>.Failure { Error.Code: SecretVaultErrorCode.AuditPersistenceFailure })
        {
            // The final audit write can fail after the platform accepted the new entry.
            _ = await DeleteAsync(store, request.Reference, request.Scope, CancellationToken.None).ConfigureAwait(false);
        }

        return result is SecretVaultResult<SecretMetadata>.Success;
    }

    public async Task<bool> RemoveAsync(WorkspaceId? workspace, WorkspaceCredential selected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);
        using var session = Session(cancellationToken);
        if (!await EnterAsync(session.Token).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            if (!await CurrentAsync(workspace, selected, session.Token).ConfigureAwait(false)
                || !await RemovePreferenceAsync(workspace, selected, session.Token).ConfigureAwait(false))
            {
                return false;
            }

            var scope = Scope(selected.Owner);
            if (selected.Registration.Provider is null
                && !await DeleteAsync(Passwords, PasswordId(selected), scope, session.Token).ConfigureAwait(false))
            {
                return false;
            }

            if (selected.Registration.HasOneTimeCode
                && !await DeleteAsync(Passwords, CodeId(selected), scope, CancellationToken.None).ConfigureAwait(false))
            {
                return false;
            }

            return await DeleteAsync(vault, selected.Id, scope, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _changes.Release();
        }
    }

    private static async Task<bool> DeleteAsync(ISecretVault store, SecretRef id, SecretScope scope, CancellationToken token) =>
        await store.DeleteAsync(new(id, scope, Purpose(scope)), token).ConfigureAwait(false)
            is SecretVaultResult<Unit>.Success or SecretVaultResult<Unit>.Failure { Error.Code: SecretVaultErrorCode.NotFound };

    private async Task<bool> EnterAsync(CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            await _changes.WaitAsync(token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return false;
        }
    }
}
