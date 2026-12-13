using Asura.App.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

/// <summary>
/// A text block clips to its width and leaves room above and below its line
/// box. It used to clip to the box itself, which cut the top of "Ễ", the
/// upper marks of Thai, and anything a fallback face draws taller than the
/// interface font.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class TextInkRoomHeadlessTests
{
    [Fact]
    public Task A_text_block_clips_sideways_and_leaves_room_above_and_below() =>
        RunHeadlessAsync(() =>
        {
            var label = new TextBlock { FontSize = 20, Text = "Ễ ที่ Åg" };
            var button = new Button { Content = "Áp dụng" };
            var window = Show(label, button);

            var clip = Assert.IsAssignableFrom<Geometry>(label.Clip).Bounds;
            var room = Math.Ceiling(20 * TextInkRoom.RoomPerFontSize);
            Assert.False(label.ClipToBounds);
            Assert.Equal(0, clip.Left);
            Assert.Equal(label.Bounds.Width, clip.Width);
            Assert.Equal(-room, clip.Top);
            Assert.Equal(label.Bounds.Height + room, clip.Bottom);

            // A button's title is a text block of the template's making.
            var title = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>());
            Assert.False(title.ClipToBounds);
            Assert.NotNull(title.Clip);

            // The clip follows the block when its column narrows, so text too
            // long for the column is still cut at the column's edge.
            label.Width = 40;
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(40, label.Clip!.Bounds.Width);
        });

    private static Window Show(params Control[] children)
    {
        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.AddRange(children);
        var window = new Window { Width = 400, Height = 200, Content = panel };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static async Task RunHeadlessAsync(Action assertion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var session = HeadlessSessions.StartNew(typeof(SqlEditorHeadlessApplication));
        try
        {
            var completed = await session.Dispatch(
                () =>
                {
                    assertion();
                    return true;
                },
                timeout.Token);
            Assert.True(completed);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }
}
