using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using Asura.Application;
using Asura.Processes;

namespace Asura.Infrastructure;

internal static class CredentialTool
{
    private const int MaximumFieldLength = 16 * 1024;

    // Never search PATH, the current directory or a workspace for a password manager.
    public static string? Find(CredentialFieldProvider provider)
    {
        if (provider == CredentialFieldProvider.Bitwarden)
        {
            return BitwardenTool.Find();
        }

        foreach (var path in InstallPaths(provider))
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists)
                {
                    continue;
                }

                if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    if (!OperatingSystem.IsMacOS() || provider != CredentialFieldProvider.OnePassword
                        || file.ResolveLinkTarget(true) is not FileInfo target
                        || !IsHomebrewOp(target))
                    {
                        continue;
                    }

                    file = target;
                }

                if (IsTrusted(file) && (provider != CredentialFieldProvider.KeePassBrowser
                    || KeePassBrowserSodium.Instance is not null))
                {
                    return file.FullName;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Missing or inaccessible tools are not available to this host.
            }
        }

        return null;
    }

    private static bool IsHomebrewOp(FileInfo file) =>
        string.Equals(file.Name, "op", StringComparison.Ordinal)
        && file.Directory?.Parent?.FullName is "/opt/homebrew/Caskroom/1password-cli" or "/usr/local/Caskroom/1password-cli";

    internal static bool IsTrusted(FileInfo file, bool executable = true)
    {
        if (!OperatingSystem.IsWindows()
            && ((file.UnixFileMode & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0
                || executable && (file.UnixFileMode & UnixFileMode.UserExecute) == 0))
        {
            return false;
        }

        for (var directory = file.Directory; directory is not null; directory = directory.Parent)
        {
            if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint)
                || (!OperatingSystem.IsWindows() && directory.UnixFileMode.HasFlag(UnixFileMode.OtherWrite)))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> InstallPaths(CredentialFieldProvider provider)
    {
        if (provider is not (CredentialFieldProvider.OnePassword or CredentialFieldProvider.KeePassXc
            or CredentialFieldProvider.KeePassBrowser))
        {
            yield break;
        }

        var onePassword = provider == CredentialFieldProvider.OnePassword;
        var keePass = provider == CredentialFieldProvider.KeePassBrowser ? "keepassxc-proxy" : "keepassxc-cli";
        if (OperatingSystem.IsWindows())
        {
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (Path.IsPathFullyQualified(programs))
            {
                yield return onePassword
                    ? Path.Combine(programs, "1Password CLI", "op.exe")
                    : Path.Combine(programs, "KeePassXC", keePass + ".exe");
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (onePassword)
            {
                yield return "/usr/local/bin/op";
                yield return "/opt/homebrew/bin/op";
            }
            else
            {
                yield return "/Applications/KeePassXC.app/Contents/MacOS/" + keePass;
            }

            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (Path.IsPathFullyQualified(profile))
            {
                var tools = Path.Combine(profile, "Library", "Application Support", "Asura", "Tools");
                yield return onePassword
                    ? Path.Combine(tools, "op")
                    : Path.Combine(tools, "KeePassXC.app", "Contents", "MacOS", keePass);
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            yield return onePassword ? "/usr/bin/op" : "/usr/bin/" + keePass;
            yield return onePassword ? "/usr/local/bin/op" : "/usr/local/bin/" + keePass;
        }
    }

    public static Task<SecretMaterial?> ReadAsync(
        ProcessStartInfo start,
        CredentialFieldRequest request,
        ReadOnlyMemory<byte> input,
        TimeSpan timeout,
        CancellationToken cancellationToken) =>
        ExecuteAsync(start, input, timeout, MaximumFieldLength + 2, // Allow a trailing CRLF.
            output => ReadField(request, output.Span), cancellationToken);

    // The decoder must consume the supplied memory synchronously. The process
    // buffers are cleared on every exit, including parse failure and cancellation.
    internal static async Task<TResult?> ExecuteAsync<TResult>(
        ProcessStartInfo start,
        ReadOnlyMemory<byte> input,
        TimeSpan timeout,
        int maxOutputLength,
        Func<ReadOnlyMemory<byte>, TResult?> decode,
        CancellationToken cancellationToken) where TResult : class
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxOutputLength);
        var output = new byte[checked(maxOutputLength + 1)]; // Overflow sentinel.
        var errors = new byte[4096];
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var token = deadline.Token;
        token.ThrowIfCancellationRequested();
        using var process = ChildProcess.Start(start);
        // Closing the other ends also releases pipe reads on platforms where an
        // outstanding OS read cannot itself be interrupted with a token.
        void StopOnFailure() => Stop(process);
        using var registration = token.Register(StopOnFailure);
        try
        {
            var stdout = CaptureAsync(process.StandardOutput.BaseStream, output, StopOnFailure, token);
            var stderr = CaptureAsync(process.StandardError.BaseStream, errors, StopOnFailure, token);
            await Task.WhenAll(
                stdout,
                stderr,
                SendAsync(process.StandardInput, input, token),
                process.WaitForExitAsync(token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var length = await stdout.ConfigureAwait(false);
            if (process.ExitCode != 0 || length > maxOutputLength || await stderr.ConfigureAwait(false) == errors.Length)
            {
                return null;
            }

            return decode(output.AsMemory(0, length));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(output);
            CryptographicOperations.ZeroMemory(errors);
            Stop(process);
        }
    }

    private static async Task SendAsync(StreamWriter writer, ReadOnlyMemory<byte> input, CancellationToken cancellationToken)
    {
        if (!input.IsEmpty)
        {
            await writer.BaseStream.WriteAsync(input, cancellationToken).ConfigureAwait(false);
        }

        await writer.DisposeAsync().ConfigureAwait(false);
    }

    private static async Task<int> CaptureAsync(Stream stream, Memory<byte> buffer, Action stop, CancellationToken cancellationToken)
    {
        var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        if (length == buffer.Length)
        {
            stop();
        }

        return length;
    }

    internal static SecretMaterial? ReadField(CredentialFieldRequest request, ReadOnlySpan<byte> output)
    {
        // KeePassXC writes exactly one line per requested attribute. The 1Password
        // password command uses --no-newline. Never trim password whitespace.
        var endsLine = output.EndsWith("\n"u8);
        if (request.Provider == CredentialFieldProvider.KeePassXc && !endsLine)
        {
            return null;
        }

        if (endsLine && (request.Provider == CredentialFieldProvider.KeePassXc || request.Field == CredentialFieldKind.OneTimeCode))
        {
            output = output.EndsWith("\r\n"u8) ? output[..^2] : output[..^1];
        }

        if (output.Length > MaximumFieldLength || !CredentialFieldReader.IsSingleLine(output))
        {
            return null;
        }

        if (request.Field == CredentialFieldKind.OneTimeCode
            && (output.Length is < 6 or > 8 || output.ContainsAnyExceptInRange((byte)'0', (byte)'9')))
        {
            return null;
        }

        return SecretMaterial.CopyFrom(output);
    }

    internal static void Stop(ChildProcess process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            // The CLI may have exited after the cancellation request.
        }
    }
}
