using System.Globalization;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Converters that put a bound value into a Workspaces sentence, in place of a
/// <c>StringFormat</c> with words, so the whole sentence is one vocabulary message.
/// The value is written as <c>StringFormat</c> wrote it.
/// </summary>
internal static class WorkspacesTextConverters
{
    public static IValueConverter MissingReferences { get; } = new CountConverter(WorkspacesText.EditorMissingReferences);

    public static IValueConverter StartupCommands { get; } = new MessageConverter(WorkspacesText.EditorStartupCommandsAccessibleName);

    public static IValueConverter DeliveryFailure { get; } = new MessageConverter(WorkspacesText.EditorDeliveryFailureAccessibleName);

    public static IValueConverter CredentialsDescription { get; } = new MessageConverter(WorkspacesText.EditorCredentialsDescription);

    public static IValueConverter OfferRoute { get; } = new MessageConverter(WorkspacesText.EditorOfferRouteAccessibleName);

    public static IValueConverter EditRoute { get; } = new MessageConverter(WorkspacesText.EditorEditRouteAccessibleName);

    public static IValueConverter ScreenEditorStatus { get; } = new MessageConverter(WorkspacesText.ScreenEditorStatusAccessibleName);

    public static IValueConverter ScreenMissingDefinitions { get; } = new CountConverter(WorkspacesText.ScreenEditorMissingDefinitions);

    public static IValueConverter ScreenMissingDefinitionsName { get; } = new CountConverter(WorkspacesText.ScreenEditorMissingDefinitionsAccessibleName);

    public static IValueConverter ScreenPanelType { get; } = new MessageConverter(WorkspacesText.ScreenEditorPanelTypeAccessibleName);

    public static IValueConverter ScreenPanelTitle { get; } = new MessageConverter(WorkspacesText.ScreenEditorPanelTitleAccessibleName);

    public static IValueConverter ScreenConnection { get; } = new MessageConverter(WorkspacesText.ScreenEditorConnectionAccessibleName);

    public static IValueConverter ScreenFileProvider { get; } = new MessageConverter(WorkspacesText.ScreenEditorFileProviderAccessibleName);

    public static IValueConverter ScreenStartupLocation { get; } = new MessageConverter(WorkspacesText.ScreenEditorStartupLocationAccessibleName);

    public static IValueConverter ScreenStartupCommands { get; } = new MessageConverter(WorkspacesText.ScreenEditorStartupCommandsAccessibleName);

    public static IValueConverter ScreenDeliveryFailure { get; } = new MessageConverter(WorkspacesText.ScreenEditorDeliveryFailureAccessibleName);

    public static IValueConverter TabOrderStatus { get; } = new MessageConverter(WorkspacesText.ViewTabOrderStatusAccessibleName);

    public static IValueConverter TransferStatus { get; } = new MessageConverter(WorkspacesText.ViewTransferStatusAccessibleName);

    public static IValueConverter SplitLeftRight { get; } = new MessageConverter(WorkspacesText.DesignerSplitLeftRightAccessibleName);

    public static IValueConverter SplitTopBottom { get; } = new MessageConverter(WorkspacesText.DesignerSplitTopBottomAccessibleName);

    public static IValueConverter RemovePanel { get; } = new MessageConverter(WorkspacesText.DesignerRemovePanelAccessibleName);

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
