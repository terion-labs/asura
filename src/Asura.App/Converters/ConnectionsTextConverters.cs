using System.Globalization;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Converters that put a bound value into a connection, route or credential
/// sentence, in place of a <c>StringFormat</c> with words, so the whole sentence
/// is one vocabulary message. The value is written as <c>StringFormat</c> wrote it.
/// </summary>
internal static class ConnectionsTextConverters
{
    public static IValueConverter DatabaseConnectionStringHint { get; } = new MessageConverter(ConnectionsText.DatabaseConnectionStringHint);

    public static IValueConverter StorePasswordInSecretStore { get; } = new MessageConverter(ConnectionsText.StorePasswordInSecretStore);

    public static IValueConverter RouteEditorSubtitle { get; } = new MessageConverter(ConnectionsText.RouteEditorSubtitle);

    public static IValueConverter OpenVpnConfigurationHint { get; } = new MessageConverter(ConnectionsText.OpenVpnConfigurationHint);

    public static IValueConverter CredentialDraftDescription { get; } = new MessageConverter(ConnectionsText.CredentialDraftDescription);

    public static IValueConverter NetworkingRoutesDescription { get; } = new MessageConverter(ConnectionsText.NetworkingRoutesDescription);

    public static IValueConverter SecretEditorSubtitle { get; } = new MessageConverter(ConnectionsText.SecretEditorSubtitle);

    public static IValueConverter EditNamedItem { get; } = new MessageConverter(ConnectionsText.EditNamedItemName);

    public static IValueConverter PanelConnectionSelector { get; } = new MessageConverter(ConnectionsText.PanelConnectionSelectorName);

    public static IValueConverter UseConnection { get; } = new MessageConverter(ConnectionsText.UseConnectionName);

    public static IValueConverter AddNewCredential { get; } = new MessageConverter(ConnectionsText.AddNewCredentialName);

    public static IValueConverter ConnectionActions { get; } = new MessageConverter(ConnectionsText.ConnectionActionsName);

    private sealed class MessageConverter(Func<string, string> format) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            _ = targetType;
            _ = parameter;
            return format(string.Format(culture, "{0}", value));
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
