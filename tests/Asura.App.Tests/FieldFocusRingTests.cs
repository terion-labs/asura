using Asura.App.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

/// <summary>
/// A focused field's band is drawn inside its own edge, two points in all
/// counting the border. It was drawn outside, and whatever clipped at the
/// field's edge cut it: the text box itself at first, then the labeled field
/// around it, which left a workspace's Name with a band along the top only.
/// Inside the field there is nothing for a parent to cut.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class FieldFocusRingTests
{
    [Theory]
    [InlineData("TextBox")]
    [InlineData("SearchField")]
    [InlineData("NumericUpDown")]
    [InlineData("LabeledField")]
    [InlineData("PathField")]
    public Task A_focused_field_draws_its_band_inside_its_own_edge(string kind) =>
        RunAsync(() =>
        {
            Control field = kind switch
            {
                "TextBox" => new TextBox { Text = "Value", Width = 200 },
                "SearchField" => new SearchField { PlaceholderText = "Filter models", Width = 200 },
                "NumericUpDown" => new NumericUpDown { Value = 3, Width = 200 },
                "LabeledField" => new LabeledField { Label = "Name", Content = new TextBox { Text = "Data" }, Width = 200 },
                _ => new PathField { Path = "/srv/data", Width = 280 },
            };
            var window = Show(field);
            try
            {
                var input = field as TextBox ?? field.GetVisualDescendants().OfType<TextBox>().First();
                Assert.True(input.Focus(NavigationMethod.Pointer));
                window.UpdateLayout();

                var band = Assert.IsType<BoxShadows>(window.FindResource("ShellFieldFocusRingShadow"));
                Assert.Equal(1, band.Count);
                Assert.True(band[0].IsInset);
                Assert.Equal(App.FieldFocusRingWidth, band[0].Spread);
                Assert.Equal(0, band[0].Blur);
                Assert.Contains(field.GetVisualDescendants().OfType<Border>(), part => part.BoxShadow == band);

                // Nothing in the field stands outside its edge.
                foreach (var part in field.GetVisualDescendants().OfType<Border>())
                {
                    for (var index = 0; index < part.BoxShadow.Count; index++)
                    {
                        var shadow = part.BoxShadow[index];
                        Assert.True(
                            shadow.IsInset || (shadow.Spread == 0 && shadow.Blur == 0),
                            $"{part.Name} draws a shadow outside the {kind}.");
                    }
                }
            }
            finally
            {
                window.Close();
            }
        });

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
