using Asura.Application;

namespace Asura.Infrastructure.Tests;

public sealed class BitwardenCliTests : IDisposable
{
    private const string User = "be571185-e77d-479e-bc67-338d3d204a62";
    private const string Entry = "15bdbc44-cd60-419b-a610-c813dd2e5cd4";
    private const string Email = "alice@example.invalid";
    private const string Origin = "https://demo.invalid";
    private const string Account = BitwardenAccount.Europe + "/" + User;

    private static readonly CredentialSearch Enroll = new(CredentialFieldProvider.Bitwarden, BitwardenAccount.Europe, "", Email);
    private static readonly CredentialFieldRequest Password = new(
        CredentialFieldProvider.Bitwarden, CredentialFieldKind.Password, Account, Entry);

    private readonly DirectoryInfo _profile = Directory.CreateTempSubdirectory("asura-bw-");

    public void Dispose() => _profile.Delete(true);

    [Theory]
    [InlineData("Two-step login code:")]
    [InlineData("New device verification required. Enter OTP sent to login email:")]
    public async Task Login_only_answers_known_stderr_challenges_and_pins_account(string challenge)
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture($"""
            if [ "$1" = login ]; then
                [ "$*" = 'login alice@example.invalid --passwordenv ASURA_BW_PASSWORD --method 0 --raw' ] || exit 21
                [ "$ASURA_BW_PASSWORD" = 'fixture password' ] && [ -z "$BW_SESSION" ] || exit 22
                [ "$BW_NOINTERACTION" = false ] || exit 23
                printf '%s' '{challenge}' >&2
                IFS= read -r code && [ "$code" = 001234 ] || exit 24
                : > authenticated
                printf '%s' "$session"
            else
                exit 25
            fi
            """);
        using var unlock = SecretMaterial.CopyFrom("fixture password"u8);
        using var first = await cli.DiscoverAsync(Enroll, unlock, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.CodeRequired, first.Status);
        Assert.Null(first.Session);
        using var response = SecretMaterial.CopyFrom("001234"u8);
        using var result = await cli.DiscoverAsync(Enroll, unlock, response, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Success, result.Status);
        Assert.Equal(Account, result.Source);
        Assert.NotNull(result.Session);
        Assert.Empty(result.Entries);
        Assert.False(response.IsDisposed);
        Assert.False(unlock.IsDisposed);
    }

    [Fact]
    public async Task Email_challenge_completes_in_the_same_login_and_consumes_the_callback_code()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$1" = login ] && [ ! -e challenged ] || exit 71
            : > challenged
            printf 'New device verification required. Enter OTP sent to login email:' >&2
            IFS= read -r code && [ "$code" = 001234 ] || exit 72
            : > authenticated
            printf '%s' "$session"
            """);
        using var unlock = SecretMaterial.CopyFrom("fixture password"u8);
        using var answer = SecretMaterial.CopyFrom("001234"u8);
        var calls = 0;
        var request = Enroll with
        {
            RequestCode = async token =>
            {
                Assert.True(File.Exists(ProfilePath("challenged")));
                Assert.True(token.CanBeCanceled);
                calls++;
                await Task.Yield();
                return answer;
            },
        };
        using var result = await cli.DiscoverAsync(request, unlock, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Success, result.Status);
        Assert.NotNull(result.Session);
        Assert.Equal(1, calls);
        Assert.True(answer.IsDisposed);
        Assert.False(unlock.IsDisposed);
    }

    [Fact]
    public async Task Declining_a_challenge_stops_the_existing_process_without_retrying()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$1" = login ] || exit 73
            printf 'Two-step login code:' >&2
            IFS= read -r code || exit 74
            : > unexpected
            """);
        using var unlock = SecretMaterial.CopyFrom("fixture password"u8);
        var request = Enroll with { RequestCode = _ => Task.FromResult<SecretMaterial?>(null) };
        using var result = await cli.DiscoverAsync(request, unlock, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.UnlockFailed, result.Status);
        Assert.Null(result.Session);
        Assert.False(File.Exists(ProfilePath("unexpected")));
    }

    [Fact]
    public async Task Unlock_does_not_need_email_and_syncs_before_explicit_search()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            case "$1" in
                unlock)
                    [ "$*" = 'unlock --passwordenv ASURA_BW_PASSWORD --raw' ] || exit 31
                    [ "$ASURA_BW_PASSWORD" = 'fixture password' ] && [ -z "$BW_SESSION" ] || exit 32
                    printf '%s' "$session"
                    ;;
                sync)
                    : > synced
                    ;;
                list)
                    [ -e synced ] && [ "$*" = "list items --search Test account" ] && [ "$#" = 4 ] || exit 34
                    printf '[%s]' "$item"
                    ;;
                *) exit 35 ;;
            esac
            """, authenticated: true);
        using var master = SecretMaterial.CopyFrom("fixture password"u8);
        var search = Enroll with { Source = Account, Email = "", Query = "Test account" };
        using var result = await cli.DiscoverAsync(search, master, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Success, result.Status);
        Assert.Equal(new CredentialCandidate(Entry, "Test account", "demo", Origin), Assert.Single(result.Entries));
    }

    [Fact]
    public async Task Url_search_rechecks_exact_origin_and_excludes_reprompt_deleted_or_inaccessible_items()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$*" = 'list items --url https://demo.invalid' ] || exit 41
            printf '[%s,' "$item"
            printf '%s,' '{"type":1,"name":"other","id":"11111111-1111-1111-1111-111111111111","reprompt":0,"login":{"password":"fixture","uris":[{"uri":"https://other.demo.invalid"}]}}'
            printf '%s,' '{"type":1,"name":"locked","id":"22222222-2222-2222-2222-222222222222","reprompt":1,"login":{"password":"fixture","uris":[{"uri":"https://demo.invalid"}]}}'
            printf '%s,' '{"type":1,"name":"hidden","id":"33333333-3333-3333-3333-333333333333","reprompt":0,"viewPassword":false,"login":{"password":"fixture","uris":[{"uri":"https://demo.invalid"}]}}'
            printf '%s]' '{"type":1,"name":"deleted","id":"44444444-4444-4444-4444-444444444444","reprompt":0,"deletedDate":"today","login":{"password":"fixture","uris":[{"uri":"https://demo.invalid"}]}}'
            """, authenticated: true);
        using var session = Session();
        var search = Enroll with { Source = Account, Query = Origin, ByUrl = true };
        using var result = await cli.DiscoverAsync(search, null, null, session, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Success, result.Status);
        var candidate = Assert.Single(result.Entries);
        Assert.Equal(new CredentialCandidate(Entry, "Test account", "demo", Origin), candidate);
        Assert.Equal("Test account", candidate.ToString());
        Assert.NotSame(result.Session, session);
        Assert.False(session.IsDisposed);
    }

    [Fact]
    public async Task Browsing_an_enrolled_account_lists_eligible_logins_beyond_the_quick_search_limit()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            if [ "$*" = sync ]; then : > synced; exit 0; fi
            [ "$*" = 'list items' ] && [ "$#" = 2 ] || exit 91
            printf '[%s,' "$item"
            n=0
            while [ "$n" -lt 125 ]; do
                printf '{"type":1,"name":"login","id":"11111111-1111-4111-8111-%012d","reprompt":0,"login":{"password":"fixture"}},' "$n"
                n=$((n+1))
            done
            printf '%s]' '{"type":1,"name":"hidden","id":"33333333-3333-3333-3333-333333333333","reprompt":1,"login":{"password":"fixture"}}'
            """, authenticated: true);
        using var session = Session();
        var search = new CredentialSearch(CredentialFieldProvider.Bitwarden, Account, "") { Browse = true };
        using var result = await cli.DiscoverAsync(search, null, null, session, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Success, result.Status);
        Assert.Equal(126, result.Entries.Count);
        Assert.True(result.Entries[0].HasCode);
        Assert.True(result.Entries[0].HasPassword);
        Assert.False(result.Entries[1].HasCode);
        Assert.Equal(Origin, result.Entries[0].Origin);
        Assert.Empty(result.Entries[1].Origin);
        Assert.All(result.Entries, item => Assert.Null(item.SiteMatch));
        Assert.False(File.Exists(ProfilePath("synced")));
        using var refreshed = await cli.DiscoverAsync(search with { Refresh = true }, null, null, session, CancellationToken.None);
        Assert.True(File.Exists(ProfilePath("synced")));
        Assert.Equal(126, refreshed.Entries.Count);
        using var unauthorized = await cli.DiscoverAsync(Enroll with { Browse = true }, null, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, unauthorized.Status);
    }

    [Fact]
    public async Task Reads_only_one_approved_field_from_verified_item()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$1" = get ] && [ "$3" = "$entry" ] && [ "$#" = 3 ] || exit 51
            case "$2" in
                item) printf '%s' "$item"; : > verified ;;
                password) [ -e verified ] || exit 52; /bin/rm verified; printf ' fixture value ' ;;
                totp) [ -e verified ] || exit 53; printf '012345' ;;
                *) exit 54 ;;
            esac
            """, authenticated: true);
        using var session = Session();
        using var value = await cli.ReadAsync(Password with { Origin = Origin }, session, CancellationToken.None);
        Assert.NotNull(value);
        Assert.True(SecretVaultBuffers.Copy(value).AsSpan().SequenceEqual(" fixture value "u8));
        using var code = await cli.ReadAsync(Password with { Field = CredentialFieldKind.OneTimeCode }, session, CancellationToken.None);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("012345"u8));
    }

    [Fact]
    public async Task Origin_must_still_be_present_in_the_selected_item_before_releasing_a_field()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            if [ "$1 $2" = 'get item' ]; then
                printf '%s' "$item"
            else
                : > unexpected
                printf 'unexpected'
            fi
            """, authenticated: true);
        using var session = Session();
        var request = Password with { Origin = "https://other.demo.invalid" };
        using var value = await cli.ReadAsync(request, session, CancellationToken.None);
        Assert.Null(value);
        Assert.False(File.Exists(ProfilePath("unexpected")));
    }

    [Theory]
    [InlineData("be571185-e77d-479e-bc67-338d3d204a62", 0)]
    [InlineData(Entry, 1)]
    public async Task Changed_item_identity_or_reprompt_prevents_field_read(string id, int reprompt)
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture($$"""
            if [ "$1 $2" = 'get item' ]; then
                printf '%s' '{"id":"{{id}}","type":1,"reprompt":{{reprompt}},"login":{"password":"fixture"} }'
            else
                : > unexpected
                printf 'unexpected'
            fi
            """, authenticated: true);
        using var session = Session();
        using var value = await cli.ReadAsync(Password, session, CancellationToken.None);
        Assert.Null(value);
        Assert.False(File.Exists(ProfilePath("unexpected")));
    }

    [Fact]
    public async Task Rejects_unapproved_region_wrong_account_and_malformed_session_before_use()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture(": > unexpected", authenticated: true);
        using var session = Session();
        using var unlock = SecretMaterial.CopyFrom("fixture password"u8);
        using var wrong = await cli.DiscoverAsync(Enroll with { Email = "other@example.invalid" },
            unlock, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.AccountChanged, wrong.Status);
        using var untrusted = await cli.DiscoverAsync(Enroll with { Source = "https://server.invalid" },
            unlock, null, null, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, untrusted.Status);
        using var badQuery = await cli.DiscoverAsync(Enroll with { Source = Account, Query = "--help" },
            null, null, session, CancellationToken.None);
        Assert.Equal(CredentialDiscoveryStatus.Unavailable, badQuery.Status);
        using var wrongAccount = await cli.ReadAsync(Password with { Source = BitwardenAccount.Europe + "/" + Entry },
            session, CancellationToken.None);
        Assert.Null(wrongAccount);
        using var badSession = await cli.ReadAsync(Password, unlock, CancellationToken.None);
        Assert.Null(badSession);
        Assert.False(File.Exists(ProfilePath("unexpected")));
    }

    [Fact]
    public async Task Sign_out_requires_exact_account_and_verifies_logout()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$*" = logout ] && [ -z "$BW_SESSION$ASURA_BW_PASSWORD" ] || exit 61
            : > logout
            if [ -e permit ]; then /bin/rm authenticated; fi
            """, authenticated: true);
        Assert.False(await cli.SignOutAsync(BitwardenAccount.Europe + "/" + Entry, CancellationToken.None));
        Assert.False(File.Exists(ProfilePath("logout")));
        Assert.False(await cli.SignOutAsync(Account, CancellationToken.None));
        Assert.True(File.Exists(ProfilePath("logout")));
        await File.WriteAllTextAsync(ProfilePath("permit"), "");
        Assert.True(await cli.SignOutAsync(Account, CancellationToken.None));
        File.Delete(ProfilePath("logout"));
        Assert.True(await cli.SignOutAsync(Account, CancellationToken.None));
        Assert.False(File.Exists(ProfilePath("logout")));
    }

    [Fact]
    public async Task Explicit_region_reset_only_signs_out_the_verified_hosted_profile()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var cli = Fixture("""
            [ "$*" = logout ] && [ -z "$BW_SESSION$ASURA_BW_PASSWORD" ] || exit 62
            : > logout
            /bin/rm authenticated
            """, authenticated: true);
        Assert.False(await cli.SignOutAsync(BitwardenAccount.Europe + "/wrong", CancellationToken.None));
        Assert.False(await cli.SignOutAsync("https://server.invalid", CancellationToken.None));
        await File.WriteAllTextAsync(ProfilePath("mismatched"), "");
        Assert.False(await cli.SignOutAsync(BitwardenAccount.Europe, CancellationToken.None));
        Assert.False(File.Exists(ProfilePath("logout")));
        File.Delete(ProfilePath("mismatched"));
        Assert.True(await cli.SignOutAsync(BitwardenAccount.Europe, CancellationToken.None));
        Assert.True(File.Exists(ProfilePath("logout")));
    }

    private static SecretMaterial Session() =>
        SecretMaterial.TakeOwnership(System.Text.Encoding.ASCII.GetBytes(Convert.ToBase64String(new byte[64])));

    private string ProfilePath(string name) => Path.Combine(_profile.FullName, "bitwarden-cli", "eu", name);

    private BitwardenCli Fixture(string body, bool authenticated = false)
    {
        if (OperatingSystem.IsWindows()) { throw new PlatformNotSupportedException(); }
        var executable = Path.Combine(_profile.FullName, "bw");
        var preamble = $$"""
            #!/bin/sh
            set -e
            session='{{Convert.ToBase64String(new byte[64])}}'
            entry='{{Entry}}'
            item='{"id":"{{Entry}}","type":1,"reprompt":0,"name":"Test account","login":{"username":"demo","password":"sensitive","totp":"seed","uris":[{"uri":"https://demo.invalid/sign-in?ignored"}]} }'
            [ "$PWD" -ef "$BITWARDENCLI_APPDATA_DIR" ] && [ "$HOME" = "$BITWARDENCLI_APPDATA_DIR" ] || exit 1
            [ "$BITWARDENCLI_APPDATA_DIR" = '{{Path.GetDirectoryName(ProfilePath("state"))}}' ] || exit 2
            [ -z "$BW_CLIENTSECRET" ] && [ -z "$NODE_OPTIONS" ] || exit 3
            if [ "$1" = config ]; then
                [ "$*" = 'config server https://vault.bitwarden.eu' ] && [ -z "$BW_SESSION$ASURA_BW_PASSWORD" ] || exit 4
                : > configured
                exit 0
            fi
            if [ "$1" = status ]; then
                [ -z "$ASURA_BW_PASSWORD" ] || exit 5
                if [ -e authenticated ]; then
                    state=locked
                    if [ "$BW_SESSION" = "$session" ]; then state=unlocked; fi
                    server=https://vault.bitwarden.eu
                    if [ -e mismatched ]; then server=https://vault.bitwarden.com; fi
                    printf '{"serverUrl":"%s","userId":"{{User}}","userEmail":"{{Email}}","status":"%s"}' "$server" "$state"
                elif [ -e configured ]; then
                    printf '{"serverUrl":"https://vault.bitwarden.eu","status":"unauthenticated"}'
                else
                    printf '{"serverUrl":null,"status":"unauthenticated"}'
                fi
                exit 0
            fi
            if [ "$1" != login ] && [ "$1" != unlock ] && [ "$1" != logout ]; then
                [ -z "$ASURA_BW_PASSWORD" ] && [ "$BW_SESSION" = "$session" ] && [ "$BW_NOINTERACTION" = true ] || exit 6
            fi
            """;
        File.WriteAllText(executable, preamble + "\n" + body + "\n");
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        if (authenticated)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath("state"))!,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(ProfilePath("authenticated"), "");
        }

        return new(executable, _profile.FullName, TimeSpan.FromSeconds(5));
    }
}
