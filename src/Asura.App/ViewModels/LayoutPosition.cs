using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// Where a panel sits in a layout, in the words a person would use: "Left",
/// "Top right", "Whole screen". Layouts store each panel against a slot
/// identifier such as "slot-a", which means nothing on screen; the position
/// is read from the slot's place in the grid instead.
/// </summary>
internal static class LayoutPosition
{
    private enum Third
    {
        Before,
        Middle,
        After,
    }

    public static string Describe(LayoutGrid grid, LayoutGridBounds bounds)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(bounds);

        var across = ThirdOf(bounds.Column, bounds.ColumnSpan, grid.Columns);
        var down = ThirdOf(bounds.Row, bounds.RowSpan, grid.Rows);
        return (down, across) switch
        {
            (null, null) => WorkspacesText.LayoutPositionWholeScreen,
            (null, Third.Before) => WorkspacesText.LayoutPositionLeft,
            (null, Third.Middle) => WorkspacesText.LayoutPositionMiddleColumn,
            (null, _) => WorkspacesText.LayoutPositionRight,
            (Third.Before, null) => WorkspacesText.LayoutPositionTop,
            (Third.Middle, null) => WorkspacesText.LayoutPositionMiddleRow,
            (_, null) => WorkspacesText.LayoutPositionBottom,
            (Third.Before, Third.Before) => WorkspacesText.LayoutPositionTopLeft,
            (Third.Before, Third.Middle) => WorkspacesText.LayoutPositionTopMiddle,
            (Third.Before, _) => WorkspacesText.LayoutPositionTopRight,
            (Third.Middle, Third.Before) => WorkspacesText.LayoutPositionMiddleLeft,
            (Third.Middle, Third.Middle) => WorkspacesText.LayoutPositionCenter,
            (Third.Middle, _) => WorkspacesText.LayoutPositionMiddleRight,
            (_, Third.Before) => WorkspacesText.LayoutPositionBottomLeft,
            (_, Third.Middle) => WorkspacesText.LayoutPositionBottomMiddle,
            _ => WorkspacesText.LayoutPositionBottomRight,
        };
    }

    /// <summary>
    /// Where a span sits along one axis: against the leading or trailing
    /// edge, or — touching neither — by which third its middle falls in.
    /// Null when the span covers the whole axis and so says nothing.
    /// </summary>
    private static Third? ThirdOf(int start, int span, int length)
    {
        var touchesStart = start <= 0;
        var touchesEnd = start + span >= length;
        if (length <= 0 || (touchesStart && touchesEnd))
        {
            return null;
        }

        if (touchesStart || touchesEnd)
        {
            return touchesStart ? Third.Before : Third.After;
        }

        // Compare in sixths to stay in integers: the middle of the span is
        // (start + span / 2) / length, so 6 × that is (2 × start + span) × 3 / length.
        var middle = (2 * start + span) * 3;
        if (middle < 2 * length)
        {
            return Third.Before;
        }

        return middle > 4 * length ? Third.After : Third.Middle;
    }
}
