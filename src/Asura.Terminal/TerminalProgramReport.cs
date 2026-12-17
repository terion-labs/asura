namespace Asura.Terminal;

internal sealed record TerminalProgramReport(
    string Id,
    string State,
    string? Kind,
    int? Progress,
    string? App,
    string? Title,
    string? Message);
