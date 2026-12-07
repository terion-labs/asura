using System.Reflection;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.Application;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using SkiaSharp;

namespace Asura.App.Tests;

/// <summary>
/// A focused field's ring is drawn just outside its edge. A text box and its
/// validation frame clipped to their bounds, which cut the ring down to the
/// four slivers between the rounded field and its box, and Fluent's
/// two-point focus border drew a second band inside it: a rough, notched
/// outline around every text input.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class FieldFocusRingTests
{
    [Theory]
    [InlineData("TextBox")]
    [InlineData("SearchField")]
    [InlineData("NumericUpDown")]
    [InlineData("ComboBox")]
    [InlineData("PathField")]
    public Task Nothing_in_a_focused_field_cuts_its_ring_to_the_fields_box(string kind) =>
        RunAsync(() =>
        {
            Control field = kind switch
            {
                "TextBox" => new TextBox { Text = "Value", Width = 200 },
                "SearchField" => new SearchField { PlaceholderText = "Filter models", Width = 200 },
                "ComboBox" => new ComboBox { Width = 200 },
                "PathField" => new PathField { Width = 200 },
                _ => new NumericUpDown { Value = 3, Width = 200 },
            };
            var labeledField = new LabeledField { Label = "Value", Content = field };
            var window = Show(labeledField);
            try
            {
                var input = field is TextBox or ComboBox
                    ? field
                    : field.GetVisualDescendants().OfType<TextBox>().First();
                Assert.True(input.Focus(NavigationMethod.Tab));
                window.UpdateLayout();

                var ring = Assert.IsType<BoxShadows>(window.FindResource("ShellFocusRingShadow"));
                var shape = field.GetVisualDescendants().OfType<Border>().First(part => part.BoxShadow == ring);
                foreach (var clip in shape.GetVisualAncestors().OfType<Control>().TakeWhile(ancestor => !ReferenceEquals(ancestor, window.Content)))
                {
                    Assert.False(clip.ClipToBounds, $"{clip.GetType().Name} {clip.Name} cuts the {kind} ring to the field's box.");
                }
            }
            finally
            {
                window.Close();
            }
        });

    [Theory]
    [InlineData(NavigationMethod.Pointer)]
    [InlineData(NavigationMethod.Tab)]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    public async Task The_connection_name_renders_a_complete_focus_ring(NavigationMethod method)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var session = HeadlessSessions.StartNew(typeof(AgentAttachmentHeadlessApplication));
        Assert.True(await session.Dispatch(() =>
        {
            var runtime = DispatchProxy.Create<IConnectionRuntime, ConnectionManagementHeadlessTests.UnusedRuntimeProxy>();
            var editor = new UnifiedConnectionEditorViewModel(new ConnectionEditorViewModel(runtime), null, null);
            var dialog = new ConnectionEditorDialog(editor) { RequestedThemeVariant = ThemeVariant.Dark };
            try
            {
                dialog.Show();
                dialog.UpdateLayout();
                var name = Assert.Single(dialog.GetVisualDescendants().OfType<TextBox>(),
                    field => string.Equals(AutomationProperties.GetName(field), "Connection name", StringComparison.Ordinal));
                Assert.True(name.Focus(method));
                dialog.UpdateLayout();

                var frame = Frame(name);
                var origin = frame.TranslatePoint(default, dialog)!.Value;
                var bounds = new Rect(origin, frame.Bounds.Size);
                var ring = Assert.IsType<BoxShadows>(dialog.FindResource("ShellFocusRingShadow"))[0].Color;
                var expected = new SKColor(ring.R, ring.G, ring.B, ring.A);
                using var rendered = new RenderTargetBitmap(
                    new PixelSize((int)dialog.Bounds.Width * 2, (int)dialog.Bounds.Height * 2),
                    new Vector(192, 192));
                rendered.Render(dialog);
                using var encoded = new MemoryStream();
                rendered.Save(encoded);
                using var pixels = SKBitmap.Decode(encoded.ToArray());

                Assert.Equal(expected, Pixel(new Point(bounds.Center.X, bounds.Top - 1)));
                Assert.Equal(expected, Pixel(new Point(bounds.Center.X, bounds.Bottom + 1)));
                Assert.Equal(expected, Pixel(new Point(bounds.Left - 1, bounds.Center.Y)));
                Assert.Equal(expected, Pixel(new Point(bounds.Right + 1, bounds.Center.Y)));

                // Sample opposite arcs halfway around the corner and halfway across the band.
                var radius = frame.CornerRadius.TopLeft;
                var diagonalInset = radius - ((radius + (App.FocusRingWidth / 2)) / Math.Sqrt(2));
                Assert.Equal(expected, Pixel(bounds.TopLeft + new Vector(diagonalInset, diagonalInset)));
                Assert.Equal(expected, Pixel(bounds.BottomRight - new Vector(diagonalInset, diagonalInset)));
                return true;

                SKColor Pixel(Point point) => pixels.GetPixel((int)(point.X * 2), (int)(point.Y * 2));
            }
            finally
            {
                dialog.Close();
            }
        }, timeout.Token));
    }

    [Fact]
    public Task A_focused_text_box_keeps_its_own_border_width_under_the_ring() =>
        RunAsync(() =>
        {
            var field = new TextBox { Text = "Value", Width = 200 };
            var window = Show(field);
            try
            {
                Assert.True(field.Focus(NavigationMethod.Pointer));
                window.UpdateLayout();

                Assert.Equal(field.BorderThickness, Frame(field).BorderThickness);
            }
            finally
            {
                window.Close();
            }
        });

    /// <summary>
    /// An embedded text box is part of a surface that draws the frame, as the
    /// chat composer's prompt is, and draws no ring inside it.
    /// </summary>
    [Fact]
    public Task An_embedded_text_box_draws_no_ring_of_its_own() =>
        RunAsync(() =>
        {
            var field = new TextBox { Text = "Composer", Width = 200, Classes = { "Embedded" } };
            var window = Show(field);
            try
            {
                Assert.True(field.Focus(NavigationMethod.Pointer));
                window.UpdateLayout();

                var frame = Frame(field);
                Assert.Equal(default, field.BorderThickness);
                for (var index = 0; index < frame.BoxShadow.Count; index++)
                {
                    Assert.Equal(0, frame.BoxShadow[index].Spread);
                }
            }
            finally
            {
                window.Close();
            }
        });

    private static Border Frame(TextBox field) =>
        field.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PART_BorderElement");

    private static Window Show(Control content)
    {
        var window = new Window
        {
            Width = 360,
            Height = 140,
            Content = new Border { ClipToBounds = true, Padding = new Thickness(8), Child = content },
        };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static async Task RunAsync(Action assertion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using var session = HeadlessSessions.StartNew(typeof(SqlEditorHeadlessApplication));
        Assert.True(await session.Dispatch(
            () =>
            {
                assertion();
                return true;
            },
            timeout.Token));
    }
}
