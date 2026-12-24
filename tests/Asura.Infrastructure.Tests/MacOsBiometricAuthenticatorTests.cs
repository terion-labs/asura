using Asura.Application;

namespace Asura.Infrastructure.Tests;

/// <summary>
/// The Objective-C interop under Touch ID, exercised without ever showing
/// the sheet: availability is a pure query, and an invalid policy makes the
/// framework answer the reply block immediately with an error — the whole
/// hand-built block ABI runs, headless.
/// </summary>
public sealed class MacOsBiometricAuthenticatorTests
{
    [Fact]
    public void Availability_is_a_question_not_a_crash()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var authenticator = new MacOsBiometricAuthenticator();
        // True on a Touch ID Mac, false in a VM or CI box; both are answers.
        _ = authenticator.IsAvailable;
        Assert.Equal("Touch ID", authenticator.MethodName);
    }

    [Fact]
    public void Secure_Enclave_session_cannot_be_opened_by_an_unapproved_context()
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(14))
        {
            return;
        }
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "libAsuraBiometrics.dylib")));
        var authenticator = new MacOsBiometricAuthenticator();
        if (!authenticator.CanProtectSessions || !authenticator.IsAvailable)
        {
            return;
        }
        using var session = SecretMaterial.CopyFrom("synthetic-session-material"u8);
        var envelope = authenticator.Seal(session, "fixture");
        Assert.NotNull(envelope);
        Assert.True(envelope.AsSpan().IndexOf("synthetic-session-material"u8) < 0);
        using var denied = MacOsBiometricAuthenticator.UnapprovedContextForTesting();
        Assert.Null(denied.Open(envelope, "fixture"));
        Assert.Null(denied.Open([1, 2, 3], "fixture"));
    }

    [Fact]
    public async Task The_reply_block_round_trips_without_ui()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var authenticator = new MacOsBiometricAuthenticator();
        if (!authenticator.IsAvailable)
        {
            return;
        }

        // An invalidated context: LAContext answers the reply immediately
        // with an error before any UI could exist. If the block layout were
        // wrong this is where the process would die, not a test fail.
        var answered = await MacOsBiometricAuthenticator
            .EvaluateInvalidatedContextForTesting()
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(answered);
    }
}
