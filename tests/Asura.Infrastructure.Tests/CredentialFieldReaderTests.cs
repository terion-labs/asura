using Asura.Application;

namespace Asura.Infrastructure.Tests;

public sealed class CredentialFieldReaderTests : IDisposable
{
    private const string Account = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string Vault = "abcdefghijklmnopqrstuvwxyz";
    private const string Item = "0123456789abcdefghijklmnop";

    private static readonly CredentialFieldRequest Login = new(
        CredentialFieldProvider.OnePassword, CredentialFieldKind.Password, Account, Vault + "/" + Item);

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("asura-credential-tests-");

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void Locators_are_validated_without_accessing_the_vault_or_the_cli()
    {
        var reader = new CredentialFieldReader(_ => throw new InvalidOperationException(), TimeSpan.FromSeconds(1));
        Assert.True(reader.CanRead(Login));
        Assert.True(reader.CanRead(Database()));
        Assert.False(reader.CanRead(Login with { Source = "--account" }));
        Assert.False(reader.CanRead(Login with { Entry = "op://personal/Login/password" }));
        Assert.False(reader.CanRead(Login with { Entry = Vault + "/" + Item + "?attribute=value" }));
        Assert.False(reader.CanRead(Login with { Entry = Vault + "/" + Item[..^1] + "$" }));
        Assert.False(reader.CanRead(Login with { Provider = (CredentialFieldProvider)100 }));
        Assert.False(reader.CanRead(Login with { Field = (CredentialFieldKind)100 }));
        Assert.False(reader.CanRead(Database() with { Source = "relative.kdbx" }));
        Assert.False(reader.CanRead(Database() with { Source = "//remote/share/data.kdbx" }));
        Assert.False(reader.CanRead(Database() with { Source = Path.Combine(_directory.FullName, "..", "data.kdbx") }));
        Assert.False(reader.CanRead(Database() with { Source = Path.Combine(_directory.FullName, "file.xml") }));
        Assert.False(reader.CanRead(Database() with { Entry = "--all" }));
        Assert.False(reader.CanRead(Database() with { Entry = "group/../login" }));
        Assert.False(reader.CanRead(Database() with { Entry = "x\ny" }));
        Assert.DoesNotContain(Account, Login.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Item, Login.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(_directory.FullName, Database().ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void OnePassword_uses_pinned_ids_and_desktop_integration_without_inherited_sessions()
    {
        var file = Path.Combine(_directory.FullName, "op");
        var password = CredentialFieldReader.CreateStartInfo(file, Login);
        Assert.Equal(["read", "--account", Account, "--no-newline", $"op://{Vault}/{Item}/password"], password.ArgumentList);
        Assert.False(password.UseShellExecute);
        Assert.True(password.RedirectStandardInput && password.RedirectStandardOutput && password.RedirectStandardError);
        Assert.Equal("true", password.Environment["OP_BIOMETRIC_UNLOCK_ENABLED"]);
        Assert.Equal("false", password.Environment["OP_CACHE"]);
        Assert.DoesNotContain("PATH", password.Environment.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("OP_SESSION", password.Environment.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("OP_SERVICE_ACCOUNT_TOKEN", password.Environment.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("BW_SESSION", password.Environment.Keys, StringComparer.OrdinalIgnoreCase);

        var code = CredentialFieldReader.CreateStartInfo(file, Login with { Field = CredentialFieldKind.OneTimeCode });
        Assert.Equal(["item", "get", Item, "--account", Account, "--vault", Vault, "--otp"], code.ArgumentList);
    }

    [Fact]
    public async Task Invalid_unlocks_and_absent_installations_fail_before_launch()
    {
        var launches = 0;
        var reader = new CredentialFieldReader(_ => { launches++; return null; }, TimeSpan.FromSeconds(1));
        using var unlock = SecretMaterial.CopyFrom("fixture"u8);
        Assert.Null(await reader.ReadAsync(Login, unlock, CancellationToken.None));
        Assert.Null(await reader.ReadAsync(Database(), null, CancellationToken.None));
        Assert.Equal(0, launches);
        var missing = new CredentialFieldReader(_ => null, TimeSpan.FromSeconds(1));
        Assert.False(missing.IsAvailable(Login.Provider));
        Assert.Null(await missing.ReadAsync(Login, null, CancellationToken.None));
        Assert.False(unlock.IsDisposed);
    }

    [Fact]
    public async Task KeePassXC_sends_one_unlock_line_only_on_stdin_and_requests_one_field()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var database = Database();
        await File.WriteAllTextAsync(database.Source, "fixture");
        var reader = Fixture("""
            [ "$1" = show ] && [ "$2" = --quiet ] || exit 2
            IFS= read -r unlock && [ "$unlock" = "test unlock" ] || exit 3
            if IFS= read -r extra; then exit 4; fi
            if [ "$3" = --attributes ]; then
                [ "$#" = 6 ] && [ "$4" = Password ] && [ "$6" = 'Work/My $entry' ] || exit 5
                printf '  sample password  \n'
            else
                [ "$#" = 5 ] && [ "$3" = --totp ] && [ "$5" = 'Work/My $entry' ] || exit 6
                printf '012345\n'
            fi
            """);
        using var unlock = SecretMaterial.CopyFrom("test unlock"u8);
        using var password = await reader.ReadAsync(database, unlock, CancellationToken.None);
        Assert.NotNull(password);
        Assert.True(SecretVaultBuffers.Copy(password).AsSpan().SequenceEqual("  sample password  "u8));
        using var code = await reader.ReadAsync(database with { Field = CredentialFieldKind.OneTimeCode }, unlock, CancellationToken.None);
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("012345"u8));
        Assert.False(unlock.IsDisposed);

        using var multiline = SecretMaterial.CopyFrom("test unlock\nsecond command"u8);
        Assert.Null(await reader.ReadAsync(database, multiline, CancellationToken.None));
    }

    [Fact]
    public async Task OnePassword_preserves_exact_utf8_password_and_ignores_diagnostics()
    {
        if (OperatingSystem.IsWindows()) { return; }
        var reader = Fixture("""
            if IFS= read -r data; then exit 1; fi
            printf 'fixture diagnostic' >&2
            printf '  söme value  '
            """);
        using var value = await reader.ReadAsync(Login, null, CancellationToken.None);
        Assert.NotNull(value);
        Assert.True(SecretVaultBuffers.Copy(value).AsSpan().SequenceEqual("  söme value  "u8));
    }

    [Theory]
    [InlineData("printf 'secret'; exit 1")]
    [InlineData("printf 'field\\nsecond field'")]
    [InlineData("printf 'secret\\000invalid'")]
    [InlineData("printf '\\377'")]
    [InlineData("printf '%20000s' x")]
    [InlineData("printf '%5000s' x >&2; printf secret")]
    [InlineData("exit 0")]
    public async Task Unsuccessful_or_unbounded_output_never_yields_material(string script)
    {
        if (OperatingSystem.IsWindows()) { return; }
        Assert.Null(await Fixture(script).ReadAsync(Login, null, CancellationToken.None));
    }

    [Theory]
    [InlineData("otpauth://totp/example?secret=fixture\n")]
    [InlineData("123456\n123456\n")]
    [InlineData("12345\n")]
    [InlineData("123456789\n")]
    [InlineData("123a56\n")]
    public void Rejects_non_code_output_even_after_a_successful_exit(string value)
    {
        var request = Login with { Field = CredentialFieldKind.OneTimeCode };
        Assert.Null(CredentialTool.ReadField(request, System.Text.Encoding.UTF8.GetBytes(value)));
    }

    [Theory]
    [InlineData("012345")]
    [InlineData("012345\n")]
    [InlineData("012345\r\n")]
    public void OnePassword_preserves_leading_zeroes_in_a_single_generated_code(string value)
    {
        var request = Login with { Field = CredentialFieldKind.OneTimeCode };
        using var code = CredentialTool.ReadField(request, System.Text.Encoding.UTF8.GetBytes(value));
        Assert.NotNull(code);
        Assert.True(SecretVaultBuffers.Copy(code).AsSpan().SequenceEqual("012345"u8));
    }

    [Fact]
    public async Task Cancellation_and_timeout_interrupt_blocked_pipes()
    {
        if (OperatingSystem.IsWindows()) { return; }
        const string script = "exec /bin/sleep 15";
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Fixture(script).ReadAsync(Login, null, cancellation.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
        var timeout = Fixture(script, TimeSpan.FromMilliseconds(150));
        Assert.Null(await timeout.ReadAsync(Login, null, CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private CredentialFieldRequest Database() =>
        new(CredentialFieldProvider.KeePassXc, CredentialFieldKind.Password, Path.Combine(_directory.FullName, "test file.kdbx"), "Work/My $entry");

    private CredentialFieldReader Fixture(string script, TimeSpan? timeout = null)
    {
        if (OperatingSystem.IsWindows()) { throw new NotSupportedException(); }
        var file = Path.Combine(_directory.FullName, "fixture");
        File.WriteAllText(file, "#!/bin/sh\n" + script + "\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return new CredentialFieldReader(_ => file, timeout ?? TimeSpan.FromSeconds(10));
    }
}
