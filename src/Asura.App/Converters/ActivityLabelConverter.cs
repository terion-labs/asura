using System.Globalization;
using Asura.App.ViewModels;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

public sealed class ActivityLabelConverter : IMultiValueConverter
{
    public static ActivityLabelConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [string name, ActivitySummary activity] ? activity.Describe(name) : null;
}
