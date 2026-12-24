using System.Security.Cryptography;
using Asura.Application;
using Asura.Core;

namespace Asura.Infrastructure.Tests;

public sealed partial class WorkspaceCredentialsTests
{
    [Fact]
    public async Task Touch_ID_survives_restart_rotation_and_lock_but_never_resumes_without_approval()
    {
        var root = Directory.CreateTempSubdirectory();
        using var key = new LocalVaultKey();
        key.Open(RandomNumberGenerator.GetBytes(32));
        var clock = new QuickClock();
        var sensor = new TestSessionProtector();
        var reader = new SiteReader { RotateSession = true };
        var owner = WorkspaceId.New();
        WorkspaceCredentials Open() => new(new PassphraseSecretVault(Path.Combine(root.FullName, "stores"), key),
            reader, sensor, new PassphraseSecretVault(Path.Combine(root.FullName, "values"), key), clock);
        try
        {
            CredentialStore personal;
            CredentialStore team;
            async Task<CredentialStore> EnrollAsync(WorkspaceCredentials credentials, bool global)
            {
                var store = await credentials.AddStoreAsync(owner, global, global ? "Personal" : "Team",
                    QuickBrowse.Provider, SiteReader.Account, None);
                Assert.NotNull(store);
                using var password = SecretMaterial.CopyFrom("synthetic"u8);
                using var proof = await credentials.DiscoverAsync(owner, store, QuickBrowse with { Browse = false }, password, null, null, None);
                Assert.True(await credentials.EnableQuickUnlockAsync(owner, store, proof, QuickUnlockMethod.Biometric, null, None));
                return store;
            }

            using (var first = Open())
            {
                personal = await EnrollAsync(first, true);
                team = await EnrollAsync(first, false);
                first.LockStore(owner, team);
                first.Lock();
            }
            clock.Minutes = 1440;
            using (var second = Open())
            {
                Assert.Equal(2, (await second.ListStoresAsync(owner, None))!.Count);
                Assert.Equal(QuickUnlockMethod.Biometric, second.QuickMethod(owner, personal));
                Assert.Equal(QuickUnlockMethod.Biometric, second.QuickMethod(owner, team));
                Assert.Equal(QuickUnlockMethod.Off, second.QuickMethod(WorkspaceId.New(), team));
                Assert.Equal(QuickUnlockMethod.Off, second.QuickMethod(owner, team with { Owner = null }));
                Assert.Equal(0, sensor.Prompts);
                Assert.Empty(await second.UnlockBiometricStoresAsync(owner, [personal, team], Website.Authority, None));
                Assert.Equal(0, reader.Queries);
                sensor.Approve = true;
                var results = await second.UnlockBiometricStoresAsync(owner, [personal, team], Website.Authority, None);
                Assert.Equal(2, sensor.Prompts);
                Assert.Equal(2, results.Count);
                foreach (var result in results.Values)
                {
                    using (result)
                    {
                        Assert.Single(result.Entries);
                    }
                }

                second.LockStore(owner, team);
                Assert.True(second.IsStoreLocked(team.Id));
                using var unlocked = await second.ResumeBitwardenAsync(owner, team, QuickBrowse, QuickUnlockMethod.Biometric, null, None);
                Assert.False(second.IsStoreLocked(team.Id));
                Assert.Single(unlocked.Entries);
                Assert.Equal(3, sensor.Prompts);
                Assert.True(await second.DisableBiometricUnlockAsync(owner, team, None));
                Assert.Equal(QuickUnlockMethod.Off, second.QuickMethod(owner, team));
            }
            using (var third = Open())
            {
                _ = await third.ListStoresAsync(owner, None);
                Assert.Equal(QuickUnlockMethod.Off, third.QuickMethod(owner, team));
                Assert.Equal(QuickUnlockMethod.Biometric, third.QuickMethod(owner, personal));
                using var password = SecretMaterial.CopyFrom("synthetic"u8);
                using var proof = await third.DiscoverAsync(owner, team, QuickBrowse with { Browse = false }, password, null, null, None);
                _ = await third.DisconnectAsync(owner, personal, None);
                Assert.False(await third.EnableQuickUnlockAsync(owner, team, proof, QuickUnlockMethod.Biometric, null, None));
            }
            using var last = Open();
            _ = await last.ListStoresAsync(owner, None);
            Assert.Equal(QuickUnlockMethod.Off, last.QuickMethod(owner, personal));
        }
        finally
        {
            root.Delete(true);
        }
    }

    private sealed class TestSessionProtector : IBiometricAuthenticator, IBiometricSessionProtector
    {
        private readonly Dictionary<string, (string Binding, byte[] Session)> _values = new(StringComparer.Ordinal);
        public bool IsAvailable => true;
        public bool CanProtectSessions => true;
        public string MethodName => "Touch ID";
        public bool Approve { get; set; }
        public int Prompts { get; private set; }

        public byte[] Seal(SecretMaterial session, string binding)
        {
            var handle = Guid.NewGuid().ToByteArray();
            _values[Convert.ToHexString(handle)] = (binding, SecretVaultBuffers.Copy(session));
            return handle;
        }

        public Task<bool> AuthenticateAsync(string reason, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Only an approved device context can open the session.");

        public Task<IBiometricApproval?> RequestApprovalAsync(string reason, CancellationToken token)
        {
            Prompts++;
            return Task.FromResult<IBiometricApproval?>(Approve ? new Approval(this) : null);
        }

        private sealed class Approval(TestSessionProtector source) : IBiometricApproval
        {
            public SecretMaterial? Open(byte[] envelope, string binding)
            {
                var record = source._values[Convert.ToHexString(envelope)];
                Assert.Equal(record.Binding, binding);
                return SecretMaterial.CopyFrom(record.Session);
            }

            public void Dispose() { }
        }
    }
}
