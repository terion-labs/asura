using Asura.Application;
using Asura.Application.ApplicationUpdates;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Asura.Desktop;

internal sealed class DesktopUpdateShutdown
{
    private readonly object _gate = new();
    private readonly Action<Func<Task>> _schedule;
    private IClassicDesktopStyleApplicationLifetime? _lifetime;
    private Func<CancellationToken, Task>? _quiesce;
    private Func<bool>? _recoverCommittedRestart;
    private bool _requestActive;

    public DesktopUpdateShutdown()
        : this(work => Dispatcher.UIThread.Post(() => _ = work()))
    {
    }

    internal DesktopUpdateShutdown(Action<Func<Task>> schedule)
    {
        _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    }

    public void Attach(
        IClassicDesktopStyleApplicationLifetime lifetime,
        Func<CancellationToken, Task> quiesce,
        Func<bool>? recoverCommittedRestart = null)
    {
        ArgumentNullException.ThrowIfNull(lifetime);
        ArgumentNullException.ThrowIfNull(quiesce);
        lock (_gate)
        {
            _lifetime = lifetime;
            _quiesce = quiesce;
            _recoverCommittedRestart = recoverCommittedRestart;
        }
    }

    public void Detach()
    {
        lock (_gate)
        {
            _lifetime = null;
            _quiesce = null;
            _recoverCommittedRestart = null;
        }
    }

    public void Request() => _ = BeginRequest(beforeShutdown: null);

    public void RequestRestart(Action restart)
    {
        ArgumentNullException.ThrowIfNull(restart);
        _ = BeginRequest(beforeShutdown: null, restart);
    }

    public Task RequestAsync(Action beforeShutdown)
    {
        ArgumentNullException.ThrowIfNull(beforeShutdown);
        return BeginRequest(beforeShutdown);
    }

    private Task BeginRequest(Action? beforeShutdown, Action? restart = null)
    {
        IClassicDesktopStyleApplicationLifetime lifetime;
        Func<CancellationToken, Task> quiesce;
        lock (_gate)
        {
            lifetime = _lifetime
                ?? throw new InvalidOperationException(
                    "The desktop lifetime is not ready for an update restart.");
            quiesce = _quiesce
                ?? throw new InvalidOperationException(
                    "The desktop shutdown preflight is not ready for an update restart.");
            if (_requestActive)
            {
                return beforeShutdown is null
                    ? Task.CompletedTask
                    : Task.FromException(new InvalidOperationException(
                        "A desktop restart is already in progress."));
            }

            _requestActive = true;
        }

        var completion = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _schedule(async () =>
            {
                try
                {
                    await QuiesceAndShutdownAsync(lifetime, quiesce, beforeShutdown, restart);
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            });
        }
        catch
        {
            lock (_gate)
            {
                _requestActive = false;
            }

            throw;
        }

        return completion.Task;
    }

    private async Task QuiesceAndShutdownAsync(
        IClassicDesktopStyleApplicationLifetime lifetime,
        Func<CancellationToken, Task> quiesce,
        Action? beforeShutdown,
        Action? restart)
    {
        var shutdownStarted = false;
        try
        {
            try
            {
                await quiesce(CancellationToken.None);
            }
            catch (Exception exception) when (beforeShutdown is null && restart is null
                && exception is not (OutOfMemoryException or UpdateRestartDeclinedException))
            {
                SecretSafeDiagnosticProjection.WriteStandardError(
                    "desktop.update-restart-quiesce.failed",
                    exception);
            }

            lock (_gate)
            {
                if (!ReferenceEquals(_lifetime, lifetime))
                {
                    if (beforeShutdown is not null)
                    {
                        throw new InvalidOperationException(
                            "The desktop lifetime ended before the update restart.");
                    }

                    return;
                }
            }

            // Set relaunch arguments only after permission and preparation.
            // A declined restart must not leave them armed for a later Quit.
            beforeShutdown?.Invoke();
            restart?.Invoke();
            shutdownStarted = true;
            lifetime.Shutdown();
        }
        catch (UpdateRestartDeclinedException) when (beforeShutdown is null)
        {
            // No updater is waiting for a result. Keep the desktop usable.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            if (!shutdownStarted && ReferenceEquals(_lifetime, lifetime)
                && _recoverCommittedRestart?.Invoke() == true)
            {
                // The old UI has been disposed. End this lifetime and let
                // Program relaunch this version after releasing the profile.
                lifetime.Shutdown();
            }

            if (beforeShutdown is not null)
            {
                throw;
            }

            SecretSafeDiagnosticProjection.WriteStandardError(
                "desktop.update-restart-shutdown.failed",
                exception);
        }
        finally
        {
            lock (_gate)
            {
                _requestActive = false;
            }
        }
    }
}
