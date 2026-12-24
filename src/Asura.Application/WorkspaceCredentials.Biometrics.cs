using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Asura.Core;

namespace Asura.Application;

public sealed partial class WorkspaceCredentials
{
    // The CLI rotates a single session for the region, including stores in
    // other workspaces. Keep the opaque envelopes together for atomic rotation.
    // Every envelope is independently bound to its account, owner and store.
    private sealed record BiometricGrants(string Source, Dictionary<string, byte[]> Stores);

    [JsonSerializable(typeof(BiometricGrants))]
    private sealed partial class BiometricJson : JsonSerializerContext;

    private readonly SemaphoreSlim _biometricChanges = new(1, 1);
    private IBiometricSessionProtector? Protector => biometrics as IBiometricSessionProtector;
    public bool SupportsPersistentBiometrics => Protector is { CanProtectSessions: true } && Passwords.Availability.CanPersist;

    private static string Binding(CredentialStore store) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join('\n', "asura-bitwarden-v1", store.Source, Scope(store.Owner).OwnerId, store.Id.Value))));

    private static SecretRef GrantId(string server) =>
        new(server is BitwardenAccount.Europe ? "bitwarden-touch-eu-v1" : "bitwarden-touch-us-v1");

    private async Task<BiometricGrants?> ReadGrantsAsync(string server, CancellationToken token)
    {
        var scope = Scope(null);
        var result = await Passwords.ResolveAsync(new(GrantId(server), scope, Purpose(scope)), token).ConfigureAwait(false);
        if (result is SecretVaultResult<SecretMaterial>.Failure { Error.Code: SecretVaultErrorCode.NotFound })
        {
            return new(string.Empty, []);
        }
        if (result is not SecretVaultResult<SecretMaterial>.Success success)
        {
            return null;
        }
        using var material = success.Value;
        var bytes = new byte[material.Length];
        material.CopyTo(bytes);
        try
        {
            var grants = JsonSerializer.Deserialize(bytes, BiometricJson.Default.BiometricGrants);
            return grants is { Stores.Count: > 0 }
                && BitwardenAccount.TryParse(grants.Source, out var region, out _) && string.Equals(server, region, StringComparison.Ordinal)
                && grants.Stores.All(pair => pair.Key.Length == 64 && pair.Key.All(char.IsAsciiHexDigit)
                    && pair.Value is { Length: > 0 and <= 4096 }) ? grants : null;
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private async Task<bool> WriteGrantsAsync(string server, BiometricGrants grants, bool create, CancellationToken token)
    {
        var scope = Scope(null);
        var id = GrantId(server);
        if (grants.Stores.Count == 0)
        {
            return create || await DeleteAsync(Passwords, id, scope, token).ConfigureAwait(false);
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(grants, BiometricJson.Default.BiometricGrants);
        if (bytes.Length > SecretMaterial.MaximumLength)
        {
            return false;
        }
        using var material = SecretMaterial.TakeOwnership(bytes);
        return create
            ? await CreateAsync(Passwords, new(id, "asura-bitwarden-touch-v1", SecretKind.Token, scope, Purpose(scope)),
                material, token).ConfigureAwait(false)
            : await Passwords.ReplaceAsync(new(id, scope, Purpose(scope)), material, token).ConfigureAwait(false)
                is SecretVaultResult<SecretMetadata>.Success;
    }

    private async Task RestoreBiometricsAsync(IReadOnlyList<CredentialStore> stores, CancellationToken token)
    {
        if (!SupportsPersistentBiometrics)
        {
            return;
        }
        foreach (var group in stores.Where(store => store.Provider == CredentialFieldProvider.Bitwarden)
            .GroupBy(store => store.Source, StringComparer.Ordinal))
        {
            if (!BitwardenAccount.TryParse(group.Key, out var server, out _))
            {
                continue;
            }
            await _biometricChanges.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var grants = await ReadGrantsAsync(server, token).ConfigureAwait(false);
                lock (_state)
                {
                    if (token.IsCancellationRequested || _session is null)
                    {
                        return;
                    }
                    foreach (var store in group)
                    {
                        var current = _quickSessions.GetValueOrDefault(store.Id);
                        if (grants is not null && string.Equals(grants.Source, store.Source, StringComparison.Ordinal) && grants.Stores.TryGetValue(Binding(store), out var envelope))
                        {
                            if (current is null)
                            {
                                _quickSessions.Add(store.Id, new(store, server, envelope));
                            }
                            else if (current.Envelope is not null && !envelope.AsSpan().SequenceEqual(current.Envelope))
                            {
                                Expire(current);
                                _quickSessions.Add(store.Id, new(store, server, envelope));
                            }
                        }
                        else if (current?.Envelope is not null)
                        {
                            Expire(current);
                        }
                    }
                }
            }
            finally
            {
                _biometricChanges.Release();
            }
        }
    }

    private enum GrantChange { Enable, Remove, Rotate, Disconnect }

    private async Task<bool> ChangeGrantsAsync(string server, GrantChange change, CredentialStore? store,
        CredentialDiscovery? login, CancellationToken token, Authentication? proof = null)
    {
        if (Protector is not { } protector)
        {
            return change != GrantChange.Enable;
        }
        await _biometricChanges.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (change == GrantChange.Enable)
            {
                lock (_state)
                {
                    if (proof is null || _generation != proof.Generation || _regionalRevisions.GetValueOrDefault(server) != proof.Revision)
                    {
                        return false;
                    }
                }
            }

            if (change == GrantChange.Disconnect)
            {
                return await DeleteAsync(Passwords, GrantId(server), Scope(null), token).ConfigureAwait(false);
            }

            var previous = await ReadGrantsAsync(server, token).ConfigureAwait(false);
            if (previous is null)
            {
                // A damaged or unavailable shortcut must not prevent a master-password login.
                return change == GrantChange.Rotate;
            }
            var create = previous.Stores.Count == 0;
            var binding = store is null ? null : Binding(store);
            var next = previous;
            if (change == GrantChange.Remove)
            {
                if (!next.Stores.Remove(binding!))
                {
                    return true;
                }
            }
            else
            {
                if (login?.Session is not { } access)
                {
                    return false;
                }
                next = string.Equals(previous.Source, login.Source, StringComparison.Ordinal) ? previous : new(login.Source, []);
                if (change == GrantChange.Enable)
                {
                    var envelope = await Task.Run(() => protector.Seal(access, binding!), token).ConfigureAwait(false);
                    if (envelope is null)
                    {
                        return false;
                    }
                    next.Stores[binding!] = envelope;
                }
                else
                {
                    if (binding is not null)
                    {
                        next.Stores.Remove(binding);
                    }
                    foreach (var key in next.Stores.Keys.ToArray())
                    {
                        var replacement = await Task.Run(() => protector.Seal(access, key), token).ConfigureAwait(false);
                        if (replacement is null)
                        {
                            // A changed fingerprint set or missing hardware must leave
                            // master-password access available. Drop the stale envelope.
                            next.Stores.Remove(key);
                            continue;
                        }
                        next.Stores[key] = replacement;
                    }
                }
            }

            if (token.IsCancellationRequested || !await WriteGrantsAsync(server, next, create, token).ConfigureAwait(false))
            {
                return false;
            }
            lock (_state)
            {
                foreach (var entry in _quickSessions.Values.Where(entry => entry.Envelope is not null
                    && string.Equals(entry.Server, server, StringComparison.Ordinal)).ToArray())
                {
                    if (!string.Equals(entry.Store.Source, next.Source, StringComparison.Ordinal) || !next.Stores.TryGetValue(Binding(entry.Store), out var value))
                    {
                        Expire(entry);
                    }
                    else if (!value.AsSpan().SequenceEqual(entry.Envelope))
                    {
                        Expire(entry);
                        _quickSessions[entry.Store.Id] = new(entry.Store, server, value);
                    }
                }
                if (change == GrantChange.Enable && !token.IsCancellationRequested && _session is not null)
                {
                    if (_quickSessions.TryGetValue(store!.Id, out var old))
                    {
                        Expire(old);
                    }
                    _quickSessions[store.Id] = new(store, server, next.Stores[binding!]);
                }
            }
            return true;
        }
        finally
        {
            _biometricChanges.Release();
        }
    }

    public async Task<bool> DisableBiometricUnlockAsync(WorkspaceId? workspace, CredentialStore store, CancellationToken token)
    {
        using var session = Session(token);
        return store.Provider == CredentialFieldProvider.Bitwarden && BitwardenAccount.TryParse(store.Source, out var server, out _)
            && await CanBrowseAsync(workspace, store, session.Token).ConfigureAwait(false)
            && await ChangeGrantsAsync(server, GrantChange.Remove, store, null, session.Token).ConfigureAwait(false);
    }
}
