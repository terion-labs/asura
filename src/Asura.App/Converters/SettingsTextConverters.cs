using System.Globalization;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Converters that put a bound value into a Settings sentence, in place of a
/// <c>StringFormat</c> with words, so the whole sentence is one vocabulary message.
/// The value is written as <c>StringFormat</c> wrote it.
/// </summary>
internal static class SettingsTextConverters
{
    public static IValueConverter UsePalette { get; } = new MessageConverter(SettingsText.AppearanceUsePaletteAccessibleName);

    public static IValueConverter AppearanceMode { get; } = new MessageConverter(SettingsText.AppearanceModeSummary);

    public static IValueConverter AppearancePlatform { get; } = new MessageConverter(SettingsText.AppearancePlatformSummary);

    public static IValueConverter AppearanceTextSize { get; } = new MessageConverter(SettingsText.AppearanceTextSizeSummary);

    public static IValueConverter IconCount { get; } = new CountConverter(SettingsText.IconPickerIconCount);

    public static IValueConverter IsolatedWorkspace { get; } = new MessageConverter(SettingsText.WorkspacesIsolatedWorkspaceAccessibleName);

    public static IValueConverter OwnNetworkWorkspace { get; } = new MessageConverter(SettingsText.WorkspacesOwnNetworkAccessibleName);

    public static IValueConverter OwnAiWorkspace { get; } = new MessageConverter(SettingsText.WorkspacesOwnAiAccessibleName);

    public static IValueConverter EditWorkspace { get; } = new MessageConverter(SettingsText.WorkspacesEditWorkspaceAccessibleName);

    public static IValueConverter EditScreen { get; } = new MessageConverter(SettingsText.WorkspacesEditScreenAccessibleName);

    public static IValueConverter EditLayout { get; } = new MessageConverter(SettingsText.WorkspacesEditLayoutAccessibleName);

    public static IValueConverter EditConnection { get; } = new MessageConverter(SettingsText.ConnectionsEditConnectionAccessibleName);

    public static IValueConverter ConnectionCredentialsStayIn { get; } = new MessageConverter(SettingsText.ConnectionsCredentialsStayIn);

    public static IValueConverter ActiveApplicationProfile { get; } = new MessageConverter(SettingsText.ShortcutsActiveApplicationProfile);

    public static IValueConverter RecordShortcutFor { get; } = new MessageConverter(SettingsText.ShortcutsRecordForCommandAccessibleName);

    public static IValueConverter EnableBrowserProfile { get; } = new MessageConverter(SettingsText.BrowserEnableProfileAccessibleName);

    public static IValueConverter BrowserHttpAuthentication { get; } = new MessageConverter(SettingsText.BrowserHttpAuthenticationDescription);

    public static IValueConverter CredentialLastUsed { get; } = new MessageConverter(SettingsText.SecurityCredentialLastUsed);

    public static IValueConverter EditCredential { get; } = new MessageConverter(SettingsText.SecurityEditCredentialAccessibleName);

    public static IValueConverter CapabilityPermission { get; } = new MessageConverter(SettingsText.AiCapabilityPermissionAccessibleName);

    public static IValueConverter ProviderDefaultModel { get; } = new MessageConverter(SettingsText.AiProviderDefaultModel);

    public static IValueConverter ProviderOrder { get; } = new MessageConverter(SettingsText.AiProviderOrder);

    public static IValueConverter EditAiProvider { get; } = new MessageConverter(SettingsText.AiEditProviderAccessibleName);

    public static IValueConverter ProviderApiKey { get; } = new MessageConverter(SettingsText.AiProviderApiKeyDescription);

    public static IValueConverter McpServer { get; } = new MessageConverter(SettingsText.AiMcpServerAccessibleName);

    public static IValueConverter McpServerStatus { get; } = new MessageConverter(SettingsText.AiMcpServerStatusAccessibleName);

    public static IValueConverter TestMcpServer { get; } = new MessageConverter(SettingsText.AiTestMcpServerAccessibleName);

    public static IValueConverter EditMcpServer { get; } = new MessageConverter(SettingsText.AiEditMcpServerAccessibleName);

    public static IValueConverter McpCredential { get; } = new MessageConverter(SettingsText.AiMcpCredentialDescription);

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

    private sealed class CountConverter(Func<long, string> format) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            _ = targetType;
            _ = parameter;
            _ = culture;
            return value is null ? null : format(System.Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
