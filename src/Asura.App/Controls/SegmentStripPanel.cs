using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Asura.App.Controls;

/// <summary>
/// Lays the segments of a <see cref="SegmentedControl"/> out in one row.
///
/// Segments share the width equally whenever the strip has room for that, so
/// the strip is as stable as the views it switches between. A uniform grid
/// kept splitting the width equally when it had less room than that, and two
/// labels of unequal length — "Use App Default" beside "Custom for This
/// Workspace" in a 300-point settings column — clipped the longer one while
/// the shorter one sat in empty space. Short of room, the strip gives every
/// segment its own width first and shares only what is left over, evening the
/// narrow segments up towards the wide ones. Short even of that, the segments
/// give up their side padding before any label is cut: five tabs in a narrow
/// inspector fitted in English and lost the ends of all five in Greek, with
/// more padding between them than the letters they were missing. Where the
/// labels alone are wider than the strip, they end in an ellipsis, or in a
/// form (<see cref="StacksWhenShort"/>) the segments stand one under another.
/// </summary>
internal sealed class SegmentStripPanel : Panel
{
    /// <summary>
    /// Whether the segments stand one under another when a row cannot hold
    /// their labels even without the padding. A form has the height for that
    /// and a toolbar does not, so it is the form that asks for it.
    /// </summary>
    public static readonly StyledProperty<bool> StacksWhenShortProperty =
        AvaloniaProperty.Register<SegmentStripPanel, bool>(nameof(StacksWhenShort));

    private bool _stacked;

    static SegmentStripPanel()
    {
        AffectsMeasure<SegmentStripPanel>(StacksWhenShortProperty);
    }

    public bool StacksWhenShort
    {
        get => GetValue(StacksWhenShortProperty);
        set => SetValue(StacksWhenShortProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = 0;
        double widest = 0;
        double natural = 0;
        double firm = 0;
        double tallest = 0;
        double height = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            count++;
            widest = Math.Max(widest, child.DesiredSize.Width);
            natural += child.DesiredSize.Width;
            firm += child.DesiredSize.Width - Slack(child);
            tallest = Math.Max(tallest, child.DesiredSize.Height);
            height += child.DesiredSize.Height;
        }

        _stacked = StacksWhenShort && count > 1 && firm > availableSize.Width;
        if (_stacked)
        {
            return new Size(Math.Min(widest, availableSize.Width), height);
        }

        var uniform = widest * count;
        var width = uniform <= availableSize.Width
            ? uniform
            : Math.Max(availableSize.Width, natural);
        return new Size(width, tallest);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        List<Control> segments = [.. Children.Where(child => child.IsVisible)];
        if (segments.Count == 0)
        {
            return finalSize;
        }

        if (_stacked)
        {
            double y = 0;
            foreach (var segment in segments)
            {
                segment.Arrange(new Rect(0, y, finalSize.Width, segment.DesiredSize.Height));
                y += segment.DesiredSize.Height;
            }

            return finalSize;
        }

        var widths = SegmentWidths(
            [.. segments.Select(segment => segment.DesiredSize.Width)],
            finalSize.Width,
            [.. segments.Select(Slack)]);
        double x = 0;
        for (var index = 0; index < segments.Count; index++)
        {
            segments[index].Arrange(new Rect(x, 0, widths[index], finalSize.Height));
            x += widths[index];
        }

        return finalSize;
    }

    private static double Slack(Control segment) =>
        segment is TemplatedControl templated ? YieldingInset.Slack(templated.Padding) : 0;

    /// <summary>
    /// Equal shares when the widest segment fits in one; otherwise each
    /// segment keeps its own width and the rest is poured into the narrowest
    /// first; and when even the natural widths do not fit, every segment
    /// gives up the same share of its <paramref name="slack"/>, the padding it
    /// can do without, and past that the same proportion of what is left.
    /// </summary>
    internal static IReadOnlyList<double> SegmentWidths(
        IReadOnlyList<double> desired,
        double available,
        IReadOnlyList<double>? slack = null)
    {
        var count = desired.Count;
        var widest = desired.Max();
        if (widest * count <= available)
        {
            return [.. Enumerable.Repeat(available / count, count)];
        }

        var natural = desired.Sum();
        if (natural >= available)
        {
            var missing = natural - available;
            var give = slack?.Sum() ?? 0;
            if (slack is not null && give >= missing && give > 0)
            {
                return [.. desired.Select((width, index) => width - (slack[index] * missing / give))];
            }

            var firm = natural - give;
            var scale = firm > 0 ? available / firm : 0;
            return [.. desired.Select((width, index) => (width - (slack?[index] ?? 0)) * scale)];
        }

        // The widest segments keep their own widths while they are wider than
        // an even share of what is left; the rest are raised to that share.
        var level = 0d;
        var remaining = available;
        List<double> descending = [.. desired.OrderDescending()];
        for (var index = 0; index < count; index++)
        {
            var share = remaining / (count - index);
            if (descending[index] <= share)
            {
                level = share;
                break;
            }

            remaining -= descending[index];
        }

        return [.. desired.Select(width => Math.Max(width, level))];
    }
}
