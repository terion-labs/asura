using System.Globalization;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>
/// Converters that put a bound name into a Database or Redis vocabulary
/// message, for accessibility names such as "Open orders" or "Redis key user:1".
/// </summary>
internal static class DataTextConverters
{
    public static IValueConverter OpenObject { get; } = new NameConverter(DatabaseText.OpenObjectName);

    public static IValueConverter EditField { get; } = new NameConverter(DatabaseText.InspectorEditFieldName);

    public static IValueConverter ApplyField { get; } = new NameConverter(DatabaseText.InspectorApplyFieldName);

    public static IValueConverter RevertField { get; } = new NameConverter(DatabaseText.InspectorRevertFieldName);

    public static IValueConverter DraftValue { get; } = new NameConverter(DatabaseText.InspectorDraftValueName);

    public static IValueConverter RedisKey { get; } = new NameConverter(RedisText.KeyRowName);

    public static IValueConverter SavePasswordIn { get; } = new NameConverter(DatabaseText.PasswordPromptSavePasswordName);

    private sealed class NameConverter(Func<string, string> format) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            _ = targetType;
            _ = parameter;
            _ = culture;
            return value is null ? null : format(System.Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty);
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
