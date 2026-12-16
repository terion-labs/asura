using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class MainWindow
{
    private async void OnToggleCliAgentsClick(object? sender, RoutedEventArgs e) =>
        await ExecuteCommandAsync(BuiltInCommands.ToggleCliAgents);

    internal async Task InterruptCliTerminalAsync(EnsureTerminalSessionRequest expected)
    {
        if (FindActiveTerminalHost() is not { IsLive: true } host
            || host.SessionRequest?.SessionId != expected.SessionId
            || host.SessionRequest.Owner != expected.Owner)
        {
            FocusActivePanel();
            return;
        }

        // The presentation uses the active input lease and normal terminal
        // key dispatch. Never acquire a lease or type into a background job.
        var result = await host.ExecuteCommandAsync(BuiltInCommands.SendInterrupt, _lifetime.Token);
        if (result.Status != TerminalCommandDispatchResult.Outcome.Executed)
        {
            ViewModel.SetError(ShellText.CommandUnavailable);
        }
    }
}
