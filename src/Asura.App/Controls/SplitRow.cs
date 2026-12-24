using Avalonia;
using Avalonia.Controls;

namespace Asura.App.Controls;

/// <summary>
/// A row with one thing at its leading end, which takes the room, and one at
/// its trailing end: a section's leading and its links, a picker and the
/// switch beside it. When the two are wider than the row, which a narrow
/// panel, a translation or a large text size each make it sooner, the
/// trailing one takes the next line, from the leading edge, and wraps there
/// if it can. A two-column grid kept both on one line and either drew one
/// over the other or cut the first short.
/// The first child leads and the second trails.
/// </summary>
internal sealed class SplitRow : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<SplitRow, double>(nameof(Spacing));

    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<SplitRow, double>(nameof(LineSpacing));

    public static readonly StyledProperty<double> LeadingRoomProperty =
        AvaloniaProperty.Register<SplitRow, double>(nameof(LeadingRoom), double.PositiveInfinity);

    private bool _fits = true;

    static SplitRow()
    {
        AffectsMeasure<SplitRow>(SpacingProperty, LineSpacingProperty, LeadingRoomProperty);
    }

    /// <summary>The room between the two on one line.</summary>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>The room between the two lines when the trailing one is under the other.</summary>
    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    /// <summary>
    /// The width at which the leading one still reads well wrapped. While it can
    /// have that much, the trailing one stays beside it. Without a value the
    /// leading one never wraps to keep the two on one line.
    /// </summary>
    public double LeadingRoom
    {
        get => GetValue(LeadingRoomProperty);
        set => SetValue(LeadingRoomProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (leading, trailing) = Parts();
        if (leading is null)
        {
            return default;
        }

        var line = new Size(availableSize.Width, double.PositiveInfinity);
        leading.Measure(line);
        if (trailing is null)
        {
            _fits = true;
            return leading.DesiredSize;
        }

        // Measured at the whole width, what trails says how wide it is on one
        // line when it has one, and how tall it is wrapped when it has not.
        trailing.Measure(line);
        var width = leading.DesiredSize.Width + Spacing + trailing.DesiredSize.Width;
        _fits = width <= availableSize.Width;
        var rest = availableSize.Width - Spacing - trailing.DesiredSize.Width;
        if (!_fits && rest >= LeadingRoom)
        {
            _fits = true;
            leading.Measure(line.WithWidth(rest));
            width = availableSize.Width;
        }

        return _fits
            ? new Size(width, Math.Max(leading.DesiredSize.Height, trailing.DesiredSize.Height))
            : new Size(
                Math.Max(leading.DesiredSize.Width, trailing.DesiredSize.Width),
                leading.DesiredSize.Height + LineSpacing + trailing.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (leading, trailing) = Parts();
        if (leading is null)
        {
            return finalSize;
        }

        if (trailing is null)
        {
            leading.Arrange(new Rect(finalSize));
            return finalSize;
        }

        if (_fits)
        {
            var trailingWidth = trailing.DesiredSize.Width;
            leading.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - trailingWidth - Spacing), finalSize.Height));
            trailing.Arrange(new Rect(finalSize.Width - trailingWidth, 0, trailingWidth, finalSize.Height));
            return finalSize;
        }

        leading.Arrange(new Rect(0, 0, finalSize.Width, leading.DesiredSize.Height));
        trailing.Arrange(new Rect(
            0,
            leading.DesiredSize.Height + LineSpacing,
            Math.Min(finalSize.Width, trailing.DesiredSize.Width),
            trailing.DesiredSize.Height));
        return finalSize;
    }

    private (Control? Leading, Control? Trailing) Parts()
    {
        Control? leading = null;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            if (leading is null)
            {
                leading = child;
            }
            else
            {
                return (leading, child);
            }
        }

        return (leading, null);
    }
}
