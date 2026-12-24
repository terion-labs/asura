using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using Asura.Application;
using Asura.Processes;
using static Asura.Application.CredentialDiscoveryStatus;

namespace Asura.Infrastructure;

internal sealed partial class BitwardenCli
{
    private async Task<(CredentialDiscoveryStatus Status, SecretMaterial? Session)> AuthenticateAsync(
        string directory, string? email, SecretMaterial unlock, SecretMaterial? code,
        Func<CancellationToken, Task<SecretMaterial?>>? requestCode, CancellationToken token)
    {
        var start = CreateStartInfo(directory, email is null
            ? ["unlock", "--passwordenv", PasswordVariable, "--raw"]
            : ["login", email, "--passwordenv", PasswordVariable, "--method", "0", "--raw"]);
        try
        {
            if (!SetChildSecret(start, PasswordVariable, unlock))
            {
                return (UnlockFailed, null);
            }

            if (email is null)
            {
                var session = await CredentialTool.ExecuteAsync(start, default, timeout, 256,
                    ReadSession, token).ConfigureAwait(false);
                return session is null ? (UnlockFailed, null) : (Success, session);
            }

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(requestCode is null ? timeout : TimeSpan.FromMinutes(2));
            deadline.Token.ThrowIfCancellationRequested();
            using var process = ChildProcess.Start(start);
            start.Environment.Remove(PasswordVariable);
            return await LoginAsync(process, code, requestCode, deadline.Token).ConfigureAwait(false);
        }
        finally
        {
            start.Environment.Remove(PasswordVariable);
        }
    }

    private static async Task<(CredentialDiscoveryStatus Status, SecretMaterial? Session)> LoginAsync(
        ChildProcess process, SecretMaterial? code, Func<CancellationToken, Task<SecretMaterial?>>? requestCode,
        CancellationToken token)
    {
        var output = new byte[257];
        var errors = new byte[4096];
        using var registration = token.Register(() => CredentialTool.Stop(process));
        try
        {
            var stdout = CaptureSessionAsync(process, output, token);
            var prompt = AnswerPromptAsync(process, errors, code, requestCode, token);
            await Task.WhenAll(stdout, prompt, process.WaitForExitAsync(token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (await prompt.ConfigureAwait(false) is { } failure)
            {
                return (failure, null);
            }

            var length = await stdout.ConfigureAwait(false);
            if (process.ExitCode == 0 && length < output.Length && ReadSession(output.AsMemory(0, length)) is { } session)
            {
                return (Success, session);
            }

            return (UnlockFailed, null);
        }
        finally
        {
            CredentialTool.Stop(process);
            CryptographicOperations.ZeroMemory(output);
            CryptographicOperations.ZeroMemory(errors);
        }
    }

    private static async Task<int> CaptureSessionAsync(ChildProcess process, Memory<byte> output, CancellationToken token)
    {
        var length = await process.StandardOutput.BaseStream.ReadAtLeastAsync(output, output.Length,
            throwOnEndOfStream: false, token).ConfigureAwait(false);
        if (length == output.Length)
        {
            CredentialTool.Stop(process);
        }

        return length;
    }

    // --code exposes the token on the process command line. Instead answer only
    // the CLI's two known English code prompts, on its redirected stdin. Never
    // answer an API key, method chooser, master password or unknown prompt.
    private static async Task<CredentialDiscoveryStatus?> AnswerPromptAsync(ChildProcess process, Memory<byte> errors,
        SecretMaterial? code, Func<CancellationToken, Task<SecretMaterial?>>? requestCode, CancellationToken token)
    {
        var used = 0;
        var answered = false;
        while (used < errors.Length)
        {
            var read = await process.StandardError.BaseStream.ReadAsync(errors[used..], token).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            used += read;
            if (!answered && IsCodePrompt(errors.Span[..used]))
            {
                var error = await SubmitCodeAsync(process, code, requestCode, token).ConfigureAwait(false);
                if (error is not null)
                {
                    return error;
                }

                answered = true;
            }
            else if (errors.Span[..used].IndexOf("Two-step login method:"u8) >= 0
                || errors.Span[..used].IndexOf("client_secret:"u8) >= 0)
            {
                CredentialTool.Stop(process);
                return Unavailable;
            }
        }

        CredentialTool.Stop(process);
        return UnlockFailed;
    }

    private static async Task<CredentialDiscoveryStatus?> SubmitCodeAsync(ChildProcess process,
        SecretMaterial? code, Func<CancellationToken, Task<SecretMaterial?>>? requestCode, CancellationToken token)
    {
        // Keep this login alive while the user reads their email. A second login
        // can cause the provider to invalidate the first challenge.
        var sent = false;
        byte[] input = [];
        try
        {
            using var answer = code is null && requestCode is not null
                ? await RequestCodeAsync(requestCode, token).ConfigureAwait(false)
                : null;
            token.ThrowIfCancellationRequested();
            var value = code ?? answer;
            if (value is null)
            {
                return requestCode is null ? CodeRequired : UnlockFailed;
            }

            if (value.Length is < 6 or > 8)
            {
                return UnlockFailed;
            }

            input = new byte[value.Length + 1];
            value.CopyTo(input);
            if (input.AsSpan(0, value.Length).ContainsAnyExceptInRange((byte)'0', (byte)'9'))
            {
                return UnlockFailed;
            }

            input[^1] = (byte)'\n';
            await process.StandardInput.BaseStream.WriteAsync(input, token).ConfigureAwait(false);
            await process.StandardInput.DisposeAsync().ConfigureAwait(false);
            sent = true;
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
            if (!sent)
            {
                CredentialTool.Stop(process);
            }
        }
    }

    private static async Task<SecretMaterial?> RequestCodeAsync(
        Func<CancellationToken, Task<SecretMaterial?>> requestCode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var pending = requestCode(token);
        try
        {
            return await pending.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            _ = DisposeLateAnswerAsync(pending);
            throw;
        }
    }

    private static async Task DisposeLateAnswerAsync(Task<SecretMaterial?> pending)
    {
        await ((Task)pending).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (pending.IsCompletedSuccessfully)
        {
            (await pending.ConfigureAwait(false))?.Dispose();
        }
    }

    private static bool IsCodePrompt(ReadOnlySpan<byte> errors) =>
        errors.IndexOf("Two-step login code:"u8) >= 0 || errors.IndexOf("Enter OTP sent to login email:"u8) >= 0;

    private static SecretMaterial? ReadSession(ReadOnlyMemory<byte> output)
    {
        var value = output.Span;
        if (value.EndsWith("\n"u8))
        {
            value = value.EndsWith("\r\n"u8) ? value[..^2] : value[..^1];
        }

        return IsSession(value) ? SecretMaterial.CopyFrom(value) : null;
    }

    private static bool IsSession(ReadOnlySpan<byte> value)
    {
        // bw login/unlock --raw emits one base64-encoded 64-byte session key.
        Span<byte> decoded = stackalloc byte[64];
        try
        {
            return value.Length == 88
                && Base64.DecodeFromUtf8(value, decoded, out _, out var written) == OperationStatus.Done
                && written == decoded.Length;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(decoded);
        }
    }
}
