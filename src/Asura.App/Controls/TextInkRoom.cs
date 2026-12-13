using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Asura.App.Controls;

/// <summary>
/// Lets a text block's ink run a little above and below its line box.
///
/// Avalonia clips a text block to its bounds, and its line box is the font's
/// ascent and descent, or the line height where a style sets one. A capital
/// with a mark over it reaches the top of that box, and a Vietnamese capital
/// with two marks, a Thai vowel over a tone mark, or any letter drawn in a
/// fallback face reaches past it, so the block cut a pixel or two off them:
/// "Ễ" lost the top of its tilde and Thai lost its upper marks wherever the
/// theme sets a line height. The host draws that ink over the leading.
///
/// Sideways the block still clips to its own width, so text too long for its
/// column is cut at the column's edge and does not run over what is beside it.
/// </summary>
internal static class TextInkRoom
{
    /// <summary>
    /// The room on each side as a share of the font size. Two stacked marks
    /// over a capital stand about a tenth of the size above the ascent; this
    /// leaves that three times over for the faces a fallback brings.
    /// </summary>
    internal const double RoomPerFontSize = 0.3;

    private static bool s_installed;

    public static void Install()
    {
        if (s_installed)
        {
            return;
        }

        s_installed = true;
        Visual.BoundsProperty.Changed.AddClassHandler<TextBlock, Rect>((text, change) =>
        {
            if (change.OldValue.GetValueOrDefault().Size != change.NewValue.GetValueOrDefault().Size
                || text.Clip is null)
            {
                Apply(text);
            }
        });
    }

    private static void Apply(TextBlock text)
    {
        var room = Math.Ceiling(text.FontSize * RoomPerFontSize);
        var size = text.Bounds.Size;
        text.SetCurrentValue(Visual.ClipToBoundsProperty, false);
        text.SetCurrentValue(
            Visual.ClipProperty,
            new RectangleGeometry(new Rect(0, -room, size.Width, size.Height + (2 * room))));
    }
}
