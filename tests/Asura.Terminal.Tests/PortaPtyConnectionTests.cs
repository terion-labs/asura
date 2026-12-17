using Asura.Application;
using Asura.Terminal;
using Porta.Pty;

namespace Asura.Terminal.Tests;

public sealed class PortaPtyConnectionTests
{
    [Fact]
    public void Only_the_linked_Claude_version_is_identified_by_its_command()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Directory.CreateTempSubdirectory();
        try
        {
            var versions = root.CreateSubdirectory("share/claude/versions");
            var binary = Path.Combine(versions.FullName, "2.1.337");
            File.WriteAllText(binary, string.Empty);
            Assert.Equal("2.1.337", TerminalForegroundProgram.ExecutableName(binary));
            File.CreateSymbolicLink(Path.Combine(root.CreateSubdirectory("bin").FullName, "claude"), binary);
            Assert.Equal("claude", TerminalForegroundProgram.ExecutableName(binary));
            Assert.Equal("2.1.336", TerminalForegroundProgram.ExecutableName(Path.Combine(versions.FullName, "2.1.336")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Disposing_real_terminal_with_unread_output_reaps_child_on_first_attempt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var connection = await new PortaPtyFactory().SpawnAsync(
            new TerminalLaunchRequest(Environment.CurrentDirectory, "/bin/sh",
                ["-c", "printf READY; while :; do printf 'unread terminal output\\n'; done"]),
            80, 24, deadline.Token);
        var marker = new byte[5];
        await connection.Reader.ReadExactlyAsync(marker, deadline.Token);
        Assert.Equal("READY"u8.ToArray(), marker);

        connection.Dispose();

        await connection.WaitForExitAsync(deadline.Token);
        Assert.True(connection.TryGetExitCode(out _));
    }

    [Fact]
    public async Task The_foreground_program_is_the_job_an_interactive_shell_runs()
    {
        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux())
        {
            return;
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var connection = await new PortaPtyFactory().SpawnAsync(
            new TerminalLaunchRequest(Environment.CurrentDirectory, "/bin/sh", ["-i"]),
            80, 24, deadline.Token);
        _ = DrainAsync(connection.Reader, deadline.Token);
        var shell = await WaitForForegroundAsync(connection, name => name is not null, deadline.Token);
        Assert.False(string.Equals("sleep", shell, StringComparison.Ordinal));

        await connection.Writer.WriteAsync("sleep 30\n"u8.ToArray(), deadline.Token);
        await connection.Writer.FlushAsync(deadline.Token);

        Assert.Equal(
            "sleep",
            await WaitForForegroundAsync(
                connection,
                name => string.Equals(name, "sleep", StringComparison.Ordinal),
                deadline.Token));
    }

    private static async Task<string?> WaitForForegroundAsync(
        IPortablePtyConnection connection,
        Func<string?, bool> found,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var name = connection.ForegroundProgram();
            if (found(name))
            {
                return name;
            }

            await Task.Delay(20, cancellationToken);
        }
    }

    private static async Task DrainAsync(Stream reader, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        try
        {
            while (await reader.ReadAsync(buffer, cancellationToken) > 0)
            {
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
        }
    }

    [Fact]
    public async Task Exit_before_subscription_is_observed_without_waiting_for_another_event()
    {
        using var connection = new PortaPtyConnection(new AlreadyExitedPty());

        var completion = connection.WaitForExitAsync(CancellationToken.None);

        Assert.True(completion.IsCompletedSuccessfully);
        await completion;
        Assert.True(connection.TryGetExitCode(out var exitCode));
        Assert.Equal(0, exitCode);
    }

    private sealed class AlreadyExitedPty : IPtyConnection
    {
        public event EventHandler<PtyExitedEventArgs>? ProcessExited
        {
            add { }
            remove { }
        }

        public Stream ReaderStream => Stream.Null;
        public Stream WriterStream => Stream.Null;
        public int Pid => 1;
        public int ExitCode => 0;
        public bool WaitForExit(int milliseconds) => true;
        public void Kill() { }
        public void Resize(int cols, int rows) { }
        public void Dispose() { }
    }
}
