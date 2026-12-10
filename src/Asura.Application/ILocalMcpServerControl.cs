namespace Asura.Application;

/// <param name="Error">What failed, in English, for logs and tests.</param>
/// <param name="ErrorCode">What failed, for the sentence Settings shows in the app's language.</param>
public sealed record LocalMcpServerState(
    bool Enabled = false,
    int Port = 18765,
    bool IsRunning = false,
    string? Error = null,
    LocalMcpServerErrorCode? ErrorCode = null);

public enum LocalMcpServerErrorCode
{
    /// <summary>The saved settings could not be read at startup.</summary>
    StartFailed,

    /// <summary>New settings could not be saved or applied.</summary>
    SettingsNotApplied,

    /// <summary>The token could not be replaced.</summary>
    TokenNotReplaced,

    /// <summary>The listener could not start: the port is taken or the token unreadable.</summary>
    ListenFailed,
}

/// <summary>The application-wide MCP listener and its saved user preferences.</summary>
public interface ILocalMcpServerControl
{
    LocalMcpServerState State { get; }

    event EventHandler? Changed;

    Task ConfigureAsync(bool enabled, int port);

    Task<string> ReadTokenAsync();

    Task RotateTokenAsync();
}
