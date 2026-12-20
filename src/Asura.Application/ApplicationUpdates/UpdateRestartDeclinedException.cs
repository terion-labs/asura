namespace Asura.Application.ApplicationUpdates;

/// <summary>Preparation stopped before any window closed. The download remains ready.</summary>
public sealed class UpdateRestartDeclinedException : OperationCanceledException;
