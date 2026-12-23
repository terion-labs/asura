using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    private static readonly CredentialDestination Website = new("https://login.example.test");
    private static readonly CredentialRegistration External = new(
        "Work", Website, CredentialFieldProvider.OnePassword, "account", "vault/item");
    private static readonly CredentialRegistration Local = new("Local", Website, null, string.Empty, string.Empty);
    private static readonly CancellationToken None = CancellationToken.None;
    private const CredentialFieldKind Password = CredentialFieldKind.Password;
    private const CredentialFieldKind Code = CredentialFieldKind.OneTimeCode;

    [Fact]
    public void Registration_keeps_only_an_exact_https_origin()
    {
        Assert.Equal(Website, CredentialDestination.Website("HTTPS://LOGIN.example.test:443/sign-in?code=unused#token"));
        Assert.Equal(new CredentialDestination("https://example.test:8443"), CredentialDestination.Website("https://example.test:8443/login"));
        Assert.Null(CredentialDestination.Website("https://user:password@example.test"));
        Assert.Null(CredentialDestination.Website("http://example.test"));
        Assert.Null(CredentialDestination.Website("file:///example"));
        Assert.Null(CredentialDestination.Website("example.test"));
        Assert.DoesNotContain(Website.Authority, Website.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(External.Entry, External.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Global_entries_follow_the_user_and_private_entries_follow_only_their_workspace()
    {
        var policy = new RecordingPolicy();
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(accessPolicy: policy), reader);
        var first = WorkspaceId.New();
        var second = WorkspaceId.New();
        Assert.False(await credentials.AddAsync(null, false, External, null, None));
        Assert.True(await credentials.AddAsync(first, false, External, null, None));
        Assert.True(await credentials.AddAsync(first, true, External with { Label = "Shared" }, null, None));

        var visible = await credentials.ListAsync(first, None);
        Assert.NotNull(visible);
        var personal = Assert.Single(visible, item => item.Owner == first);
        var shared = Assert.Single(visible, item => item.Owner is null);
        Assert.Equal(shared, Assert.Single((await credentials.ListAsync(second, None))!));
        Assert.Equal(shared, Assert.Single((await credentials.ListAsync(null, None))!));
        Assert.Empty(reader.Requests);

        var before = policy.Lookups;
        Assert.Null(await credentials.ReadAsync(second, personal, Website, Password, null, None));
        Assert.Null(await credentials.ReadAsync(null, personal, Website, Password, null, None));
        Assert.False(await credentials.RemoveAsync(second, personal, None));
        Assert.Equal(before, policy.Lookups);
        Assert.Empty(reader.Requests);

        using var value = await credentials.ReadAsync(second, shared, Website, Code, null, None);
        Assert.NotNull(value);
        Assert.Equal(new CredentialFieldRequest(CredentialFieldProvider.OnePassword, Code, External.Source, External.Entry),
            Assert.Single(reader.Requests));
    }

    [Fact]
    public async Task Forged_registrations_and_changed_origins_cannot_query_a_provider_or_remove_an_entry()
    {
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var workspace = WorkspaceId.New();
        var item = await RegisterAsync(credentials, workspace, External);
        var different = new CredentialDestination("https://login.example.test:444");
        Assert.Null(await credentials.ReadAsync(workspace, item, different, Password, null, None));
        Assert.Null(await credentials.ReadAsync(workspace, item, new("https://sub.login.example.test"), Code, null, None));
        Assert.Null(await credentials.ReadAsync(workspace, item, Website, (CredentialFieldKind)99, null, None));
        foreach (var forged in new[]
        {
            item with { Id = SecretRef.New() },
            item with { Id = new SecretRef("password-" + item.Id.Value) },
            item with { Owner = null },
            item with { Registration = External with { Entry = "different" } },
            item with { Registration = External with { Destination = different } },
        })
        {
            Assert.Null(await credentials.ReadAsync(workspace, forged, forged.Registration.Destination, Password, null, None));
            Assert.False(await credentials.RemoveAsync(workspace, forged, None));
        }

        Assert.Empty(reader.Requests);
        Assert.Equal(item, Assert.Single((await credentials.ListAsync(workspace, None))!));
    }

    [Fact]
    public async Task Database_password_requires_the_exact_profile_host_database_and_user()
    {
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var workspace = WorkspaceId.New();
        var target = new CredentialDestination("db.example.test:5432", "primary", "reporting", "reader");
        var item = await RegisterAsync(credentials, workspace, External with { Destination = target });
        foreach (var other in new[]
        {
            target with { Profile = "secondary" },
            target with { Authority = "db.example.test:5433" },
            target with { Database = "billing" },
            target with { Username = "admin" },
        })
        {
            Assert.Null(await credentials.ReadAsync(workspace, item, other, Password, null, None));
        }

        Assert.Null(await credentials.ReadAsync(workspace, item, target, Code, null, None));
        Assert.Empty(reader.Requests);
        using var value = await credentials.ReadAsync(workspace, item, target, Password, null, None);
        Assert.NotNull(value);
        Assert.Equal(Password, Assert.Single(reader.Requests).Field);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_or_revocation_during_provider_approval_clears_the_late_result(bool revoke)
    {
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        using var cancellation = new CancellationTokenSource();
        var workspace = WorkspaceId.New();
        var item = await RegisterAsync(credentials, workspace, External);
        reader.DuringRead = async () =>
        {
            if (revoke)
            {
                Assert.True(await credentials.RemoveAsync(workspace, item, None));
                var replacement = await RegisterAsync(credentials, workspace, External);
                Assert.NotEqual(item.Id, replacement.Id);
            }
            else
            {
                await cancellation.CancelAsync();
            }
        };

        Assert.Null(await credentials.ReadAsync(workspace, item, Website, Password, null, cancellation.Token));
        Assert.True(reader.Returned?.IsDisposed);
        if (revoke)
        {
            Assert.Null(await credentials.ReadAsync(workspace, item, Website, Password, null, None));
            Assert.False(await credentials.RemoveAsync(workspace, item, None));
        }

        Assert.Single(reader.Requests);
    }

    [Fact]
    public async Task Local_registration_never_opens_a_password_for_listing_or_otp_and_removes_both_records()
    {
        var reader = new TestReader();
        var biometric = new Biometric();
        var vault = new InMemorySecretVault();
        using var credentials = new WorkspaceCredentials(vault, reader, biometric);
        using var password = SecretMaterial.CopyFrom("fixture password"u8);
        var workspace = WorkspaceId.New();
        Assert.False(credentials.CanPersist);
        Assert.False(await credentials.AddAsync(workspace, false, External, password, None));
        Assert.False(await credentials.AddAsync(workspace, false, Local, null, None));
        Assert.False(await credentials.AddAsync(workspace, false, Local with { Entry = "foreign" }, password, None));
        Assert.False(await credentials.AddAsync(workspace, false, External with { Entry = "invalid" }, null, None));
        Assert.False(await credentials.AddAsync(workspace, false, External with { Label = "bad\u202ename" }, null, None));
        Assert.True(await credentials.AddAsync(workspace, false, Local, password, None));
        Assert.False(password.IsDisposed);
        var item = Assert.Single((await credentials.ListAsync(workspace, None))!);
        Assert.Equal(Local, item.Registration);
        Assert.Null(await credentials.ReadAsync(workspace, item, Website, Code, null, None));
        Assert.Equal(0, biometric.Calls);
        Assert.Null(await credentials.ReadAsync(workspace, item, Website, Password, null, None));
        Assert.Equal(1, biometric.Calls);

        biometric.Approve = true;
        using var value = await credentials.ReadAsync(workspace, item, Website, Password, null, None);
        Assert.NotNull(value);
        Assert.True(SecretVaultBuffers.Copy(value).AsSpan().SequenceEqual("fixture password"u8));
        Assert.Equal(2, biometric.Calls);
        Assert.True(await credentials.RemoveAsync(workspace, item, None));
        Assert.Null(await credentials.ReadAsync(workspace, item, Website, Password, null, None));
        Assert.Empty(reader.Requests);
        await AssertEmptyAsync(vault, workspace);
    }

    [Fact]
    public async Task Bitwarden_requires_the_person_to_supply_a_field_and_rechecks_scope_for_each_handoff()
    {
        var reader = new TestReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var workspace = WorkspaceId.New();
        var registration = new CredentialRegistration("Test", Website, CredentialFieldProvider.Bitwarden,
            "https://vault.bitwarden.eu", "5fc46268-5b9b-462a-a3db-7c8f889bd429");
        var item = await RegisterAsync(credentials, workspace, registration);
        Assert.NotNull(await credentials.BitwardenLinkAsync(workspace, item, None));
        Assert.Null(await credentials.BitwardenLinkAsync(WorkspaceId.New(), item, None));
        Assert.Null(await credentials.ReadAsync(workspace, item, Website, Password, null, None));
        using var field = SecretMaterial.CopyFrom("012345"u8);
        using var value = await credentials.ReadAsync(workspace, item, Website, Code, field, None);
        Assert.NotNull(value);
        Assert.True(SecretVaultBuffers.Copy(value).AsSpan().SequenceEqual("012345"u8));
        Assert.Empty(reader.Requests);
        Assert.True(await credentials.RemoveAsync(workspace, item, None));
        Assert.Null(await credentials.BitwardenLinkAsync(workspace, item, None));
    }

    [Fact]
    public async Task Failed_registration_rolls_back_the_password()
    {
        var vault = new InMemorySecretVault(accessPolicy: new RecordingPolicy { DenySecondCreate = true });
        using var credentials = new WorkspaceCredentials(vault, new TestReader());
        using var password = SecretMaterial.CopyFrom("fixture"u8);
        var workspace = WorkspaceId.New();
        Assert.False(await credentials.AddAsync(workspace, false, Local, password, None));
        await AssertEmptyAsync(vault, workspace);
    }

    [Fact]
    public void Credential_store_purpose_does_not_grant_access_to_another_store_or_secret_namespace()
    {
        var policy = SecretScopeAccessPolicy.Default;
        var store = new SecretScope(SecretScopeKind.CredentialStore, "global");
        var purpose = new SecretUsePurpose(SecretUseKind.CredentialStore, "global");
        foreach (var operation in Enum.GetValues<SecretVaultOperation>())
        {
            Assert.True(policy.IsAllowed(operation, store, purpose));
            Assert.False(policy.IsAllowed(operation, new(SecretScopeKind.CredentialStore, "workspace/id"), purpose));
            Assert.False(policy.IsAllowed(operation, SecretScope.Global, purpose));
            Assert.False(policy.IsAllowed(operation, store, new(SecretUseKind.DatabaseConnectionAuthentication, "global")));
            Assert.False(policy.IsAllowed(operation, store, SecretUsePurpose.ManageGlobal()));
        }
    }

    private static async Task<WorkspaceCredential> RegisterAsync(
        WorkspaceCredentials credentials, WorkspaceId workspace, CredentialRegistration registration)
    {
        Assert.True(await credentials.AddAsync(workspace, false, registration, null, None));
        return Assert.Single((await credentials.ListAsync(workspace, None))!);
    }

    private static async Task AssertEmptyAsync(InMemorySecretVault vault, WorkspaceId workspace)
    {
        var scope = new SecretScope(SecretScopeKind.CredentialStore, "workspace/" + workspace.Value);
        var purpose = new SecretUsePurpose(SecretUseKind.CredentialStore, scope.OwnerId!);
        var result = await vault.ListMetadataAsync(new(scope, purpose), None);
        Assert.Empty(Assert.IsType<SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success>(result).Value);
    }

    private sealed class RecordingPolicy : ISecretAccessPolicy
    {
        private int _creates;
        public int Lookups { get; private set; }
        public bool DenySecondCreate { get; init; }
        public bool DenyReplace { get; init; }

        public bool IsAllowed(SecretVaultOperation operation, SecretScope? scope, SecretUsePurpose purpose)
        {
            if (operation == SecretVaultOperation.Resolve) { Lookups++; }
            if (DenyReplace && operation == SecretVaultOperation.Replace) { return false; }
            if (DenySecondCreate && operation == SecretVaultOperation.Create && ++_creates == 2) { return false; }
            return SecretScopeAccessPolicy.Default.IsAllowed(operation, scope, purpose);
        }
    }

    private sealed class TestReader : ICredentialFieldReader
    {
        public List<CredentialFieldRequest> Requests { get; } = [];
        public Func<Task>? DuringRead { get; set; }
        public SecretMaterial? Returned { get; private set; }

        public bool IsAvailable(CredentialFieldProvider provider) => true;

        public bool CanRead(CredentialFieldRequest request) =>
            !string.Equals(request.Entry, "invalid", StringComparison.Ordinal);

        public async ValueTask<SecretMaterial?> ReadAsync(
            CredentialFieldRequest request, SecretMaterial? unlock, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (DuringRead is not null) { await DuringRead(); }
            Returned = SecretMaterial.CopyFrom("012345"u8);
            return Returned;
        }
    }

    private sealed class Biometric : IBiometricAuthenticator
    {
        public bool IsAvailable => true;
        public string MethodName => "test";
        public bool Approve { get; set; }
        public int Calls { get; private set; }

        public Task<bool> AuthenticateAsync(string reason, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Approve);
        }
    }
}
