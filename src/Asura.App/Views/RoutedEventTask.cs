namespace Asura.App.Views;

/// <summary>
/// Avalonia dispatches routed events synchronously. Start work in the handler
/// so it can mark the event handled before routing continues, then surface
/// any failure on the UI synchronization context, like a CLR event handler.
/// </summary>
internal static class RoutedEventTask
{
    public static async void Run(Task operation) => await operation;
}
