using Tmds.DBus.Protocol;

namespace Asura.Desktop;

internal interface ILinuxPortalNotificationClient : IDisposable
{
    ValueTask<IDisposable> WatchActionInvokedAsync(
        Action<Exception?, LinuxPortalNotificationAction> handler);

    Task AddNotificationAsync(
        string id,
        Dictionary<string, VariantValue> notification);
}

internal readonly record struct LinuxPortalNotificationAction(
    string Id,
    string Action,
    VariantValue[] Parameters);

internal sealed class LinuxPortalNotificationClient : ILinuxPortalNotificationClient
{
    private const string ServiceName = "org.freedesktop.portal.Desktop";
    private const string ObjectPath = "/org/freedesktop/portal/desktop";

    private readonly Portals.Notification _proxy = new(
        DBusConnection.Session,
        ServiceName,
        ObjectPath);

    public ValueTask<IDisposable> WatchActionInvokedAsync(
        Action<Exception?, LinuxPortalNotificationAction> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return _proxy.WatchActionInvokedAsync(
            notification =>
            {
                if (notification.IsCompletion)
                {
                    handler(notification.CompletionReason, default);
                    return;
                }

                var action = notification.Value;
                handler(null, new LinuxPortalNotificationAction(action.Id, action.Action, action.Parameter));
            },
            ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed | ObserverFlags.EmitOnReaderFailed,
            emitOnCapturedContext: false);
    }

    public Task AddNotificationAsync(
        string id,
        Dictionary<string, VariantValue> notification)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(notification);
        return _proxy.AddNotificationAsync(id, notification);
    }

    public void Dispose()
    {
        // DBusConnection.Session is shared. This client owns only its signal match.
    }
}
