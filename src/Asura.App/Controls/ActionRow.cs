using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace Asura.App.Controls;

/// <summary>How an <see cref="ActionRow"/> shares its width among its buttons while they stand side by side.</summary>
internal enum ActionRowFill
{
    /// <summary>Each button at its own width, the row against the trailing edge.</summary>
    None,

    /// <summary>The buttons share the row equally.</summary>
    Equal,

    /// <summary>The last button takes what the others leave.</summary>
    Last,
}

/// <summary>
/// The buttons that close a card, a sheet or an editor, on one row with the
/// default action last. When the row is too narrow for their titles, which a
/// translation or a large text size makes it sooner than English does, they
/// stack at its full width with the default action first, as a narrow alert
/// lays out its buttons. A grid of fixed shares cut the longer title instead.
/// While stacked the row has the <c>:stacked</c> pseudo-class, which the theme
/// uses to stretch the buttons and let a title take a second line.
/// </summary>
[PseudoClasses(":stacked")]
internal sealed class ActionRow : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<ActionRow, double>(nameof(Spacing));

    public static readonly StyledProperty<ActionRowFill> FillProperty =
        AvaloniaProperty.Register<ActionRow, ActionRowFill>(nameof(Fill));

    private bool _fits = true;

    static ActionRow()
    {
        AffectsMeasure<ActionRow>(SpacingProperty, FillProperty);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public ActionRowFill Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var shown = Shown();
        if (shown.Count == 0)
        {
            return default;
        }

        var gaps = Spacing * (shown.Count - 1);
        var widest = 0.0;
        var width = gaps;
        var rowHeight = 0.0;
        foreach (var child in shown)
        {
            child.Measure(Size.Infinity);
            widest = Math.Max(widest, child.DesiredSize.Width);
            width += child.DesiredSize.Width;
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        if (Fill == ActionRowFill.Equal)
        {
            width = gaps + (widest * shown.Count);
        }

        _fits = width <= availableSize.Width;
        PseudoClasses.Set(":stacked", !_fits);
        if (_fits)
        {
            return new Size(width, rowHeight);
        }

        // Stacked, a button is as wide as the row, and a title longer than
        // that takes a second line: its height is the one at that width.
        var stackHeight = gaps;
        foreach (var child in shown)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            stackHeight += child.DesiredSize.Height;
        }

        return new Size(availableSize.Width, stackHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var shown = Shown();
        if (shown.Count == 0)
        {
            return finalSize;
        }

        if (!_fits)
        {
            var y = 0.0;
            for (var index = shown.Count - 1; index >= 0; index--)
            {
                shown[index].Arrange(new Rect(0, y, finalSize.Width, shown[index].DesiredSize.Height));
                y += shown[index].DesiredSize.Height + Spacing;
            }

            return finalSize;
        }

        var gaps = Spacing * (shown.Count - 1);
        var natural = shown.Sum(child => child.DesiredSize.Width);
        var x = Fill == ActionRowFill.None ? Math.Max(0, finalSize.Width - natural - gaps) : 0;
        for (var index = 0; index < shown.Count; index++)
        {
            var child = shown[index];
            var width = Fill switch
            {
                ActionRowFill.Equal => (finalSize.Width - gaps) / shown.Count,
                ActionRowFill.Last when index == shown.Count - 1 => Math.Max(child.DesiredSize.Width, finalSize.Width - x),
                _ => child.DesiredSize.Width,
            };
            child.Arrange(new Rect(x, 0, width, finalSize.Height));
            x += width + Spacing;
        }

        return finalSize;
    }

    private List<Control> Shown() => [.. Children.Where(child => child.IsVisible)];
}
