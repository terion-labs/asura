using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    [Theory]
    [InlineData(CredentialFieldProvider.Bitwarden)]
    [InlineData(CredentialFieldProvider.KeePassBrowser)]
    public async Task Site_lookup_supports_fill_without_saving_and_rejects_stale_or_copied_results(CredentialFieldProvider provider)
    {
        var reader = new SiteReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader, passwords: new InMemorySecretVault());
        var owner = WorkspaceId.New();
        using var lifetime = new CancellationTokenSource();
        using var access = SecretMaterial.CopyFrom("unlock"u8);
        var isBrowser = provider == CredentialFieldProvider.KeePassBrowser;
        var server = isBrowser ? string.Empty : BitwardenAccount.Europe;
        using var open = await credentials.DiscoverAsync(owner, null, new(provider, server, string.Empty),
            isBrowser ? null : access, null, null, lifetime.Token);
        Assert.NotNull(open.Session);
        var store = await credentials.AddStoreAsync(owner, false, "Provider", provider, open.Source,
            isBrowser ? open.Session : null, lifetime.Token);
        Assert.NotNull(store);
        var session = isBrowser ? null : open.Session;
        var query = new CredentialSearch(provider, store.Source, Website.Authority, ByUrl: true);
        using var forbidden = await credentials.DiscoverAsync(WorkspaceId.New(), store, query, null, null, session, lifetime.Token);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, forbidden.Status);
        Assert.Equal(0, reader.Queries);
        using var matches = await credentials.DiscoverAsync(owner, store, query, null, null, session, lifetime.Token);
        var match = Assert.Single(matches.Entries).SiteMatch;
        Assert.NotNull(match);
        Assert.True(credentials.IsSiteMatch(match));
        Assert.Empty((await credentials.ListAsync(owner, lifetime.Token))!);
        Assert.Equal(1, reader.Queries);
        Assert.Null(await credentials.ReadAsync(owner, match with { }, Website, Password, session, lifetime.Token));
        Assert.Null(await credentials.ReadAsync(WorkspaceId.New(), match, Website, Password, session, lifetime.Token));
        Assert.Null(await credentials.ReadAsync(owner, match, new("https://other.example.test"), Password, session, lifetime.Token));
        Assert.Empty(reader.Fields);
        using var password = await credentials.ReadAsync(owner, match, Website, Password, session, lifetime.Token);
        Assert.NotNull(password);
        Assert.True(SecretVaultBuffers.Copy(password).AsSpan().SequenceEqual("from the provider"u8));
        var field = Assert.Single(reader.Fields);
        Assert.Equal(Website.Authority, field.Origin);
        Assert.Equal(SiteReader.Id, field.Entry);
        Assert.Equal(store.Source, field.Source);
        credentials.LockStore(owner, store);
        Assert.True(await credentials.UnlockStoreAsync(owner, store, lifetime.Token));
        Assert.Null(await credentials.ReadAsync(owner, match, Website, Password, session, lifetime.Token));
        using var fresh = await credentials.DiscoverAsync(owner, store, query, null, null, session, lifetime.Token);
        var other = Assert.Single(fresh.Entries).SiteMatch!;
        await lifetime.CancelAsync();
        Assert.Null(await credentials.ReadAsync(owner, other, Website, Password, session, None));
        Assert.Single(reader.Fields);
        Assert.True(await credentials.RemoveStoreAsync(owner, store, None));
        Assert.Empty((await credentials.ListStoresAsync(owner, None))!);
    }

    [Fact]
    public async Task Bitwarden_browsing_requires_the_current_workspace_and_unlocked_pinned_store()
    {
        var reader = new SiteReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        var owner = WorkspaceId.New();
        var provider = CredentialFieldProvider.Bitwarden;
        var store = await credentials.AddStoreAsync(owner, false, "Work", provider, SiteReader.Account, None);
        Assert.NotNull(store);
        var search = new CredentialSearch(provider, store.Source, string.Empty) { Browse = true };
        using var session = SecretMaterial.CopyFrom("session"u8);
        using var absent = await credentials.DiscoverAsync(owner, null, search, null, null, session, None);
        using var outside = await credentials.DiscoverAsync(WorkspaceId.New(), store, search, null, null, session, None);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, absent.Status);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, outside.Status);
        Assert.Equal(0, reader.Queries);
        using var allowed = await credentials.DiscoverAsync(owner, store, search, null, null, session, None);
        Assert.Equal(CredentialDiscoveryStatus.Success, allowed.Status);
        Assert.Null(Assert.Single(allowed.Entries).SiteMatch);
        Assert.Empty((await credentials.ListAsync(owner, None))!);
        credentials.LockStore(owner, store);
        using var locked = await credentials.DiscoverAsync(owner, store, search, null, null, session, None);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, locked.Status);
        Assert.Equal(1, reader.Queries);
    }

    [Fact]
    public async Task Bitwarden_never_forwards_a_session_as_a_password_or_accepts_a_changed_server()
    {
        var reader = new SiteReader();
        using var credentials = new WorkspaceCredentials(new InMemorySecretVault(), reader);
        using var access = SecretMaterial.CopyFrom("unlock"u8);
        using var failure = await credentials.DiscoverAsync(null, null, new(CredentialFieldProvider.Bitwarden,
            BitwardenAccount.UnitedStates, string.Empty), access, null, null, None);
        Assert.Equal(CredentialDiscoveryStatus.AccountChanged, failure.Status);
        Assert.Null(failure.Session);
        var old = await credentials.AddStoreAsync(null, true, "Demo", CredentialFieldProvider.Bitwarden, string.Empty, None);
        Assert.NotNull(old);
        var upgraded = await credentials.EnrollBitwardenAsync(null, old, SiteReader.Account, None);
        Assert.NotNull(upgraded);
        Assert.Null(await credentials.EnrollBitwardenAsync(null, old, SiteReader.Account, None));
        Assert.Equal(old.Id, upgraded.Id);
        var registration = new CredentialRegistration("Demo", Website, CredentialFieldProvider.Bitwarden, SiteReader.Account,
            SiteReader.Id, upgraded.Id, "alice");
        Assert.True(await credentials.AddAsync(null, true, registration, null, null, None));
        var login = Assert.Single((await credentials.ListAsync(null, None))!);
        Assert.Null(await credentials.BitwardenLinkAsync(null, login, None));
        Assert.Null(await credentials.ReadAsync(null, login, Website, Password, null, None));
        using var session = SecretMaterial.CopyFrom("session"u8);
        using var result = await credentials.ReadAsync(null, login, Website, Password, session, None);
        Assert.NotNull(result);
        Assert.True(SecretVaultBuffers.Copy(result).AsSpan().SequenceEqual("from the provider"u8));
        Assert.Single(reader.Fields);
    }

    private sealed class SiteReader : ICredentialDirectory, ICredentialFieldReader
    {
        public const string Account = "https://vault.bitwarden.eu/aaaaaaaa-1111-4111-8111-111111111111";
        public const string Id = "0123456789abcdef0123456789abcdef";
        public List<CredentialFieldRequest> Fields { get; } = [];
        public int Queries { get; private set; }
        public bool RotateSession { get; init; }
        private byte[] _currentSession = "session"u8.ToArray();
        public bool CanRead(CredentialFieldRequest request) => true;
        public bool IsAvailable(CredentialFieldProvider provider) => true;
        public bool IsInstalled(CredentialFieldProvider provider) => true;

        public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) => throw new NotSupportedException();

        public Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code,
            SecretMaterial? session, CancellationToken token)
        {
            var source = search.Provider == CredentialFieldProvider.KeePassBrowser ? new string('a', 64) : Account;
            if (search.Query.Length == 0 && !search.Browse)
            {
                if (RotateSession && unlock is not null)
                {
                    // Each fresh master unlock invalidates the previous regional CLI session.
                    _currentSession = Guid.NewGuid().ToByteArray();
                }
                return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success, [], source, SecretMaterial.CopyFrom(_currentSession)));
            }

            Assert.NotNull(session);
            Assert.True(SecretVaultBuffers.Copy(session).AsSpan().SequenceEqual(_currentSession));
            Queries++;
            return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success,
                [new(Id, "Website", "alice", Website.Authority)], source));
        }

        public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock, CancellationToken cancellationToken)
        {
            if (unlock is null)
            {
                return ValueTask.FromResult<SecretMaterial?>(null);
            }

            Assert.True(SecretVaultBuffers.Copy(unlock).AsSpan().SequenceEqual("session"u8));
            Fields.Add(request);
            return ValueTask.FromResult<SecretMaterial?>(SecretMaterial.CopyFrom("from the provider"u8));
        }
    }
}
