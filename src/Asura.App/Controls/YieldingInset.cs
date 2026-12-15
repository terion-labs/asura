using Avalonia;
using Avalonia.Controls;

namespace Asura.App.Controls;

/// <summary>
/// Padding that gives way before what it surrounds does. Given less width
/// than its child and its padding want, it narrows the padding on both sides,
/// down to <see cref="MinimumHorizontal"/>, and only then the child. A border's
/// own padding is fixed, so a squeezed segment cut its label while it still
/// had twelve points of air on either side of it.
/// </summary>
internal sealed class YieldingInset : Decorator
{
    /// <summary>The least padding left on either side.</summary>
    internal const double MinimumHorizontal = 4;

    /// <summary>How much of <paramref name="padding"/> can be given up.</summary>
    internal static double Slack(Thickness padding) =>
        Math.Max(0, padding.Left - MinimumHorizontal) + Math.Max(0, padding.Right - MinimumHorizontal);

    protected override Size MeasureOverride(Size availableSize)
    {
        var padding = Padding;
        var child = Child;
        if (child is null)
        {
            return new Size(padding.Left + padding.Right, padding.Top + padding.Bottom);
        }

        child.Measure(availableSize.Deflate(padding));
        return child.DesiredSize.Inflate(padding);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var child = Child;
        if (child is null)
        {
            return finalSize;
        }

        var padding = Padding;
        var missing = child.DesiredSize.Width + padding.Left + padding.Right - finalSize.Width;
        var slack = Slack(padding);
        if (missing > 0 && slack > 0)
        {
            var given = Math.Min(missing, slack) / slack;
            padding = new Thickness(
                padding.Left - (Math.Max(0, padding.Left - MinimumHorizontal) * given),
                padding.Top,
                padding.Right - (Math.Max(0, padding.Right - MinimumHorizontal) * given),
                padding.Bottom);
        }

        child.Arrange(new Rect(finalSize).Deflate(padding));
        return finalSize;
    }
}
