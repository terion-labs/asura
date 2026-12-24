using Asura.Application;

namespace Asura.Infrastructure.Tests;

public sealed class CredentialDirectoryTests : IDisposable
{
    private const string Account = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Vault = "abcdefghijklmnopqrstuvwxyz";
    private const string Item = "0123456789abcdefghijklmnop";
    private const string Origin = "https://login.example.test";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("asura-directory-tests-");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public async Task Desktop_accounts_and_login_summaries_are_read_without_requesting_any_fields()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var directory = Fixture("""
            [ "$OP_BIOMETRIC_UNLOCK_ENABLED" = true ] && [ "$OP_CACHE" = false ] || exit 1
            [ -z "$OP_SESSION" ] && [ -z "$OP_SERVICE_ACCOUNT_TOKEN" ] || exit 2
            if IFS= read -r data; then exit 3; fi
            case "$*" in
              'account list --format json')
                printf '%s' '[{"user_uuid":"ABCDEFGHIJKLMNOPQRSTUVWXYZ","url":"team.1password.com","email":"dev@example.test"},{"account_uuid":"abcdefghijklmnopqrstuvwxyz"},{"user_uuid":"--bad"}]'
                ;;
              'item list --categories Login --format json --account ABCDEFGHIJKLMNOPQRSTUVWXYZ')
                printf '%s' '[
                {"title":"Login","category":"LOGIN","id":"0123456789abcdefghijklmnop","vault":{"id":"abcdefghijklmnopqrstuvwxyz"},"additional_information":"dev@example.test","urls":[{"href":"http://insecure.example.test"},{"primary":true,"href":"https://login.example.test/path?token=fixture"},{"href":"https://other.example.test/"}]},
                {"title":"Bad","category":"LOGIN","id":"--bad","vault":{"id":"abcdefghijklmnopqrstuvwxyz"}},
                {"title":"Other","category":"SECURE_NOTE","id":"0123456789abcdefghijklmnop","vault":{"id":"abcdefghijklmnopqrstuvwxyz"}}
                ]'
                ;;
              *) exit 4 ;;
            esac
            """);
        var accounts = await directory.ListAccountsAsync(CancellationToken.None);
        Assert.Collection(accounts,
            account => Assert.Equal(new CredentialAccount(Account, "dev@example.test (team.1password.com)"), account),
            account => Assert.Equal(Vault, account.Id));
        var query = new CredentialSearch(CredentialFieldProvider.OnePassword, Account, "DEV@");
        using var listed = await DiscoverAsync(directory, query);
        Assert.Equal(CredentialDiscoveryStatus.Success, listed.Status);
        Assert.Equal(Account, listed.Source);
        Assert.Null(listed.Session);
        Assert.Equal(new CredentialCandidate(Vault + "/" + Item, "Login", "dev@example.test", Origin), Assert.Single(listed.Entries));

        using var byUrl = await DiscoverAsync(directory, query with { ByUrl = true, Query = "https://other.example.test" });
        Assert.Equal("https://other.example.test", Assert.Single(byUrl.Entries).Origin);
        using var wrong = await DiscoverAsync(directory, query with { ByUrl = true, Query = Origin + ".invalid" });
        Assert.Empty(wrong.Entries);
        using var wrongPort = await DiscoverAsync(directory, query with { ByUrl = true, Query = Origin + ":9443" });
        Assert.Empty(wrongPort.Entries);
    }

    [Fact]
    public async Task KeePassXC_browses_paths_only_skips_ambiguous_entries_and_filters_locally()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var directory = Fixture("""
            [ "$#" = 5 ] && [ "$1" = ls ] && [ "$2" = --quiet ] && [ "$3" = --recursive ] && [ "$4" = --flatten ] || exit 1
            [ -f "$5" ] || exit 2
            IFS= read -r line && [ "$line" = "fixture unlock" ] || exit 3
            if IFS= read -r extra; then exit 4; fi
            printf '%s\n' 'Root' 'Work/' 'Work/日本語 $name' 'Work/Duplicate' 'Work/Duplicate' 'Empty/' 'Empty/[empty]' '--flag' 'Work/../entry'
            """);
        using var unlock = SecretMaterial.CopyFrom("fixture unlock"u8);
        var file = Path.Combine(_directory.FullName, "空 file.kdbx");
        await File.WriteAllTextAsync(file, "synthetic database");
        var search = new CredentialSearch(CredentialFieldProvider.KeePassXc, file, string.Empty);
        using var listed = await DiscoverAsync(directory, search, unlock);
        Assert.Equal(CredentialDiscoveryStatus.Success, listed.Status);
        Assert.Equal(file, listed.Source);
        Assert.Collection(listed.Entries,
            first => Assert.Equal(new CredentialCandidate("/Root", "Root"), first),
            second => Assert.Equal(new CredentialCandidate("Work/日本語 $name", "日本語 $name"), second));

        using var selected = await DiscoverAsync(directory, search with { Query = "work/" }, unlock);
        Assert.Equal("Work/日本語 $name", Assert.Single(selected.Entries).Entry);
        using var wrong = SecretMaterial.CopyFrom("wrong"u8);
        using var denied = await DiscoverAsync(directory, search, wrong);
        Assert.Equal(CredentialDiscoveryStatus.UnlockFailed, denied.Status);
        Assert.Empty(denied.Entries);
        Assert.False(unlock.IsDisposed);
    }

    [Fact]
    public async Task Invalid_queries_never_launch_a_process_or_forward_unrelated_material()
    {
        var directory = new CredentialFieldReader(_ => throw new Xunit.Sdk.XunitException("unexpected launch"), TimeSpan.FromSeconds(1));
        var op = new CredentialSearch(CredentialFieldProvider.OnePassword, Account, string.Empty);
        using var material = SecretMaterial.CopyFrom("fixture"u8);
        using var unwanted = await DiscoverAsync(directory, op, material);
        using var wrongId = await DiscoverAsync(directory, op with { Source = "--bad" });
        using var unknown = await DiscoverAsync(directory, op with { Provider = (CredentialFieldProvider)99 });
        using var url = await DiscoverAsync(directory, op with { ByUrl = true, Query = Origin + "/login" });
        using var remote = await DiscoverAsync(directory, new(CredentialFieldProvider.KeePassXc, "//server/share.kdbx", ""), material);
        Assert.All<CredentialDiscovery>([unwanted, wrongId, unknown, url, remote],
            value => Assert.Equal(CredentialDiscoveryStatus.Unavailable, value.Status));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => directory.ListAccountsAsync(cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => directory.DiscoverAsync(op, null, null, null, cancellation.Token));
    }

    [Theory]
    [InlineData("printf '{\"title\": \"no array\"}'")]
    [InlineData("printf '[{\"title\": \"truncated\"}'")]
    [InlineData("printf '[]'; exit 1")]
    public async Task Failed_or_malformed_listings_never_return_data(string script)
    {
        if (OperatingSystem.IsWindows()) { return; }
        var directory = Fixture(script);
        Assert.Empty(await directory.ListAccountsAsync(CancellationToken.None));
        using var result = await DiscoverAsync(directory, new(CredentialFieldProvider.OnePassword, Account, string.Empty));
        Assert.NotEqual(CredentialDiscoveryStatus.Success, result.Status);
        Assert.Empty(result.Entries);
    }

    private static Task<CredentialDiscovery> DiscoverAsync(ICredentialDirectory directory, CredentialSearch query,
        SecretMaterial? unlock = null) => directory.DiscoverAsync(query, unlock, null, null, CancellationToken.None);

    private CredentialFieldReader Fixture(string script)
    {
        if (OperatingSystem.IsWindows()) { throw new NotSupportedException(); }
        var file = Path.Combine(_directory.FullName, "fixture");
        File.WriteAllText(file, "#!/bin/sh\n" + script + "\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return new CredentialFieldReader(_ => file, TimeSpan.FromSeconds(10));
    }
}
