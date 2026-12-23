using System.Text;
using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    [Fact]
    public async Task Named_stores_survive_empty_state_and_cannot_be_forged_or_deleted_while_in_use()
    {
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), new TestReader());
        var first = WorkspaceId.New();
        var second = WorkspaceId.New();
        var provider = CredentialFieldProvider.OnePassword;
        Assert.Null(await credentials.AddStoreAsync(null, false, "Private", null, "", None));
        Assert.Null(await credentials.AddStoreAsync(first, false, "Private", null, "extra", None));
        Assert.Null(await credentials.AddStoreAsync(first, false, "Private", provider, "", None));
        Assert.Null(await credentials.AddStoreAsync(first, false, "Private", CredentialFieldProvider.Bitwarden, "host", None));
        var named = await credentials.AddStoreAsync(first, false, "Private", provider, "account", None);
        var shared = await credentials.AddStoreAsync(first, true, "Shared", null, "", None);
        Assert.NotNull(named);
        Assert.NotNull(shared);
        var catalog = await credentials.ListCatalogAsync(first, None);
        Assert.NotNull(catalog);
        Assert.Equal([named, shared], catalog.Stores);
        Assert.Empty(catalog.Entries);
        Assert.Equal(shared, Assert.Single((await credentials.ListStoresAsync(second, None))!));
        Assert.False(await credentials.RemoveStoreAsync(second, named, None));
        Assert.False(await credentials.RemoveStoreAsync(first, named with { Name = "Forged" }, None));
        var item = External with { StoreId = named.Id };
        Assert.False(await credentials.AddAsync(second, false, item, null, null, None));
        Assert.False(await credentials.AddAsync(first, true, item, null, null, None));
        Assert.False(await credentials.AddAsync(first, false, item with { Source = "wrong" }, null, null, None));
        Assert.False(await credentials.AddAsync(first, false, item with { StoreId = null }, null, null, None));
        Assert.True(await credentials.AddAsync(first, false, item, null, null, None));
        Assert.False(await credentials.RemoveStoreAsync(first, named, None));
        var entry = Assert.Single((await credentials.ListAsync(first, None))!);
        Assert.Equal(named.Id, WorkspaceCredentials.StoreIdFor(entry));
        Assert.True(await credentials.RemoveAsync(first, entry, None));
        Assert.True(await credentials.RemoveStoreAsync(first, named, None));
        Assert.False(await credentials.AddAsync(first, false, item, null, null, None));
        Assert.True(await credentials.RemoveStoreAsync(second, shared, None));
        Assert.Empty((await credentials.ListStoresAsync(first, None))!);
    }

    [Fact]
    public async Task Legacy_registration_survives_edit_and_remains_usable_without_migration()
    {
        var vault = new InMemorySecretVault();
        var owner = WorkspaceId.New();
        var scope = new SecretScope(SecretScopeKind.CredentialStore, "workspace/" + owner.Value);
        var purpose = new SecretUsePurpose(SecretUseKind.CredentialStore, scope.OwnerId!);
        var id = SecretRef.New();
        using var credentials = new WorkspaceCredentials(vault, new TestReader());
        using var password = SecretMaterial.CopyFrom("legacy fixture"u8);
        using var saved = SecretMaterial.CopyFrom("""
            {"Label":"Local","Destination":{"Authority":"https://login.example.test","Profile":null,"Database":null,"Username":null},"Provider":null,"Source":"","Entry":""}
            """u8);
        Assert.IsType<SecretVaultResult<SecretMetadata>.Success>(await vault.CreateAsync(
            new(id, "asura-registration-v1", SecretKind.Other, scope, purpose), saved, None));
        Assert.IsType<SecretVaultResult<SecretMetadata>.Success>(await vault.CreateAsync(
            new(new SecretRef("password-" + id.Value), "asura-password-v1", SecretKind.Password, scope, purpose), password, None));
        var old = Assert.Single((await credentials.ListAsync(owner, None))!);
        Assert.Equal(Local, old.Registration);
        var implicitStore = Assert.Single((await credentials.ListStoresAsync(owner, None))!);
        Assert.True(implicitStore.IsImplicit);
        Assert.Equal(implicitStore.Id, WorkspaceCredentials.StoreIdFor(old));
        Assert.False(await credentials.RemoveStoreAsync(owner, implicitStore, None));
        var update = Local with { Label = "Updated", StoreId = implicitStore.Id, Username = "user", Notes = "one\ntwo", Favorite = true };
        Assert.True(await credentials.UpdateAsync(owner, old, update, null, null, false, None));
        var current = Assert.Single((await credentials.ListAsync(owner, None))!);
        Assert.Equal(old.Id, current.Id);
        Assert.Equal(implicitStore.Id, WorkspaceCredentials.StoreIdFor(current));
        Assert.True(current.Registration.Favorite);
        Assert.Equal("one\ntwo", current.Registration.Notes);
        Assert.Null(await credentials.ReadAsync(owner, old, Website, Password, null, None));
        using var value = await credentials.ReadAsync(owner, current, Website, Password, null, None);
        Assert.NotNull(value);
        Assert.True(SecretVaultBuffers.Copy(value).AsSpan().SequenceEqual("legacy fixture"u8));
        Assert.True(await credentials.AddAsync(owner, false, update, password, null, None));
        Assert.True(await credentials.RemoveAsync(owner, current, None));
        Assert.Equal(implicitStore, Assert.Single((await credentials.ListStoresAsync(owner, None))!));
    }

    [Fact]
    public async Task Supplied_username_requires_current_scope_and_origin_but_no_external_access()
    {
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var workspace = WorkspaceId.New();
        var item = await RegisterAsync(credentials, workspace, External with { Username = "alex" });
        const CredentialFieldKind username = CredentialFieldKind.Username;
        Assert.Null(await credentials.ReadAsync(WorkspaceId.New(), item, Website, username, null, None));
        Assert.Null(await credentials.ReadAsync(workspace, item, new("https://other.example.test"), username, null, None));
        using var name = await credentials.ReadAsync(workspace, item, Website, username, null, None);
        Assert.NotNull(name);
        Assert.True(SecretVaultBuffers.Copy(name).AsSpan().SequenceEqual("alex"u8));
        Assert.Empty(reader.Requests);
        Assert.False(await credentials.UpdateAsync(workspace, item, item.Registration with { Source = "foreign" }, null, null, false, None));
        Assert.False(await credentials.UpdateAsync(workspace, item, item.Registration with
        {
            Destination = new("https://other.example.test"),
        }, null, null, false, None));
    }

    [Fact]
    public async Task Lock_revokes_all_operations_and_late_results_even_when_unlocked_during_a_read()
    {
        var reader = new TestReader();
        var biometric = new Biometric();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader, biometric);
        var workspace = WorkspaceId.New();
        var selected = await RegisterAsync(credentials, workspace, External);
        var locks = 0;
        credentials.Locked += (_, _) => locks++;
        reader.DuringRead = async () =>
        {
            credentials.Lock();
            Assert.True(credentials.IsLocked);
            Assert.Null(await credentials.ListAsync(workspace, None));
            Assert.Null(await credentials.ListStoresAsync(workspace, None));
            Assert.Null(await credentials.ReadAsync(workspace, selected, Website, Password, null, None));
            Assert.Null(await credentials.AddStoreAsync(workspace, false, "store", null, "", None));
            Assert.False(await credentials.AddAsync(workspace, false, External, null, None));
            Assert.False(await credentials.RemoveAsync(workspace, selected, None));
            Assert.False(await credentials.UnlockAsync(None));
            Assert.True(credentials.IsLocked);
            biometric.Approve = true;
            Assert.True(await credentials.UnlockAsync(None));
        };

        Assert.Null(await credentials.ReadAsync(workspace, selected, Website, Password, null, None));
        Assert.True(reader.Returned?.IsDisposed);
        Assert.False(credentials.IsLocked);
        Assert.Equal(1, locks);
        Assert.Equal(selected, Assert.Single((await credentials.ListAsync(workspace, None))!));
    }

    [Fact]
    public async Task Local_password_and_code_are_independently_protected_and_can_rotate_without_prior_reads()
    {
        var fieldPolicy = new RecordingPolicy();
        var fields = new InMemorySecretVault(accessPolicy: fieldPolicy);
        var clock = new FixedTime(59);
        var metadata = new InMemorySecretVault();
        using var credentials = new WorkspaceCredentials(metadata, new TestReader(), passwords: fields, timeProvider: clock);
        var owner = WorkspaceId.New();
        var store = await credentials.AddStoreAsync(owner, false, "Local", null, "", None);
        Assert.NotNull(store);
        var registration = Local with { StoreId = store.Id, Username = "alex", Notes = "workspace" };
        using var first = SecretMaterial.CopyFrom("first fixture"u8);
        using var second = SecretMaterial.CopyFrom("second fixture"u8);
        using var setup = SecretMaterial.CopyFrom("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"u8);
        using var bad = SecretMaterial.CopyFrom("not-a-key"u8);
        Assert.False(await credentials.AddAsync(owner, false, registration, first, bad, None));
        Assert.True(await credentials.AddAsync(owner, false, registration, first, setup, None));
        var selected = Assert.Single((await credentials.ListAsync(owner, None))!);
        Assert.True(selected.Registration.HasOneTimeCode);
        var scope = new SecretScope(SecretScopeKind.CredentialStore, "workspace/" + owner.Value);
        var purpose = new SecretUsePurpose(SecretUseKind.CredentialStore, scope.OwnerId!);
        var stored = Assert.IsType<SecretVaultResult<SecretMaterial>.Success>(
            await metadata.ResolveAsync(new(selected.Id, scope, purpose), None));
        using (var details = stored.Value)
        {
            var bytes = SecretVaultBuffers.Copy(details);
            Assert.Equal(-1, bytes.AsSpan().IndexOf("GEZDGNBV"u8));
            Assert.Equal(-1, bytes.AsSpan().IndexOf("12345678901234567890"u8));
            Assert.Equal(-1, bytes.AsSpan().IndexOf("first fixture"u8));
        }

        Assert.True(await credentials.UpdateAsync(owner, selected, registration, second, null, false, None));
        var rotated = Assert.Single((await credentials.ListAsync(owner, None))!);
        Assert.True(rotated.Registration.HasOneTimeCode);
        Assert.Null(await credentials.ReadAsync(owner, selected, Website, Password, null, None));
        Assert.Equal(0, fieldPolicy.Lookups);
        using var password = await credentials.ReadAsync(owner, rotated, Website, Password, null, None);
        Assert.NotNull(password);
        Assert.True(SecretVaultBuffers.Copy(password).AsSpan().SequenceEqual("second fixture"u8));
        using var code = await credentials.ReadAsync(owner, rotated, Website, Code, null, None);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("287082"u8));
        Assert.Equal(2, fieldPolicy.Lookups);
        Assert.True(await credentials.UpdateAsync(owner, rotated, registration, null, null, true, None));
        var withoutCode = Assert.Single((await credentials.ListAsync(owner, None))!);
        Assert.False(withoutCode.Registration.HasOneTimeCode);
        Assert.Null(await credentials.ReadAsync(owner, withoutCode, Website, Code, null, None));
        Assert.True(await credentials.RemoveAsync(owner, withoutCode, None));
        await AssertEmptyAsync(fields, owner);
    }

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    public void Local_code_matches_the_last_six_digits_of_rfc_6238_appendix_b(long seconds, string expected)
    {
        using var setup = SecretMaterial.CopyFrom("gezd gnbv gy3t qojq gezd gnbv gy3t qojq"u8);
        using var seed = LocalOneTimeCode.Decode(setup);
        Assert.NotNull(seed);
        using var code = LocalOneTimeCode.Generate(seed, DateTimeOffset.FromUnixTimeSeconds(seconds));
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual(Encoding.ASCII.GetBytes(expected)));
    }

    [Theory]
    [InlineData("otpauth://totp/example?secret=JBSWY3DPEHPK3PXP")]
    [InlineData("JBSWY3DPEHPK3PX0")]
    [InlineData("JBSWY3DPEHPK3PXP=")]
    [InlineData("JBSWY3DPEHPK3PXPX")]
    [InlineData("JBSW=Y3DPEHPK3PXP")]
    [InlineData("TOO-SHORT")]
    public void Invalid_setup_keys_are_rejected(string input)
    {
        using var setup = SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(input));
        Assert.Null(LocalOneTimeCode.Decode(setup));
    }

    [Fact]
    public async Task Failure_to_replace_metadata_preserves_both_old_fields_and_cleans_up_the_staged_pair()
    {
        var metadata = new InMemorySecretVault(accessPolicy: new RecordingPolicy { DenyReplace = true });
        var fields = new InMemorySecretVault();
        using var credentials = new WorkspaceCredentials(metadata, new TestReader(), passwords: fields, timeProvider: new FixedTime(59));
        var owner = WorkspaceId.New();
        var store = await credentials.AddStoreAsync(owner, false, "Private", null, "", None);
        Assert.NotNull(store);
        var registration = Local with { StoreId = store.Id };
        using var password = SecretMaterial.CopyFrom("initial"u8);
        using var setup = SecretMaterial.CopyFrom("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"u8);
        Assert.True(await credentials.AddAsync(owner, false, registration, password, setup, None));
        var selected = Assert.Single((await credentials.ListAsync(owner, None))!);
        using var replacement = SecretMaterial.CopyFrom("replacement"u8);
        using var otherSetup = SecretMaterial.CopyFrom("JBSWY3DPEHPK3PXP"u8);
        Assert.False(await credentials.UpdateAsync(owner, selected, registration, replacement, otherSetup, false, None));
        using var original = await credentials.ReadAsync(owner, selected, Website, Password, null, None);
        using var code = await credentials.ReadAsync(owner, selected, Website, Code, null, None);
        Assert.NotNull(original);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(original).AsSpan().SequenceEqual("initial"u8));
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("287082"u8));
        Assert.True(await credentials.RemoveAsync(owner, selected, None));
        await AssertEmptyAsync(fields, owner);
    }

    [Fact]
    public async Task A_local_code_requires_separate_approval_and_replacement_revokes_the_previous_selection()
    {
        var biometric = new Biometric { Approve = true };
        var fields = new InMemorySecretVault();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), new TestReader(), biometric, fields, new FixedTime(59));
        var owner = WorkspaceId.New();
        var store = await credentials.AddStoreAsync(owner, false, "Private", null, "", None);
        Assert.NotNull(store);
        var registration = Local with { StoreId = store.Id };
        using var password = SecretMaterial.CopyFrom("fixture"u8);
        using var setup = SecretMaterial.CopyFrom("JBSWY3DPEHPK3PXP"u8);
        Assert.True(await credentials.AddAsync(owner, false, registration, password, setup, None));
        var selected = Assert.Single((await credentials.ListAsync(owner, None))!);
        using var login = await credentials.ReadAsync(owner, selected, Website, Password, null, None);
        Assert.NotNull(login);
        Assert.Equal(1, biometric.Calls);
        biometric.Approve = false;
        Assert.Null(await credentials.ReadAsync(owner, selected, Website, Code, null, None));
        Assert.Equal(2, biometric.Calls);
        using var newSetup = SecretMaterial.CopyFrom("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"u8);
        Assert.True(await credentials.UpdateAsync(owner, selected, registration, null, newSetup, false, None));
        biometric.Approve = true;
        Assert.Null(await credentials.ReadAsync(owner, selected, Website, Code, null, None));
        var updated = Assert.Single((await credentials.ListAsync(owner, None))!);
        using var code = await credentials.ReadAsync(owner, updated, Website, Code, null, None);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("287082"u8));
        Assert.Equal(3, biometric.Calls);
        Assert.True(await credentials.RemoveAsync(owner, updated, None));
        await AssertEmptyAsync(fields, owner);
    }

    private sealed class FixedTime(long seconds) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(seconds);
    }
}
