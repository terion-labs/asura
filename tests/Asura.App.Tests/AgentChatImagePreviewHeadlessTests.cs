using System.Diagnostics;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.App.Views.Components;
using Asura.Application;
using Asura.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SkiaSharp;

namespace Asura.App.Tests;

public sealed partial class AgentChatViewModelTests
{
    [Theory]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    [InlineData(false)]
    [InlineData(true)]
    public Task Streaming_updates_keep_committed_message_controls_and_scroll_position(bool withImage) =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0);
            var image = withImage ? ChatImage("stable.png", 1200, 600) : null;
            using var runtime = new StubGovernedRuntime
            {
                Snapshot = Snapshot(state: GovernedAgentState.StreamingProvider, providerId: provider.Id,
                    messages: [.. Enumerable.Range(0, 24).Select(index => new AgentChatMessage(
                        AgentChatMessageRole.User, $"Committed message {index}.\n\nKeep this row stable.",
                        Images: index == 20 && image is not null ? [image] : null,
                        ChatMessageId: $"stable-{index}"))]),
            };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Content = view, Width = 700, Height = 900 };
            try
            {
                window.Show();
                await Task.Delay(150);
                window.UpdateLayout();
                var transcript = view.FindControl<ScrollViewer>("AgentChatTranscript")!;
                var rows = view.FindControl<ItemsControl>("AgentChatMessages")!;
                var message = model.Messages[20];
                var row = rows.ContainerFromIndex(20);
                var thumbnail = withImage ? row!.GetVisualDescendants().OfType<Image>()
                    .First(control => control.Name == "Thumbnail") : null;
                if (thumbnail is not null)
                {
                    await WaitUntilAsync(() => thumbnail.Source is not null);
                }
                var bitmap = thumbnail?.Source;
                // Scroll away only once the first layout has settled at the
                // end: a scroll that lands while rows are still being measured
                // carries an extent change, doesn't count as the reader
                // scrolling up, and the next update follows the end again (the
                // v0.1.88 release run's slower runner).
                await WaitForSettledTranscriptEndAsync(window, transcript);
                transcript.Offset = new Vector(0, Math.Max(80, transcript.Offset.Y - 100));
                await Task.Delay(80);
                window.UpdateLayout();
                var offset = transcript.Offset.Y;
                var minimumOffset = offset;
                transcript.ScrollChanged += (_, _) => minimumOffset = Math.Min(minimumOffset, transcript.Offset.Y);
                for (var index = 0; index < 5; index++)
                {
                    runtime.Snapshot = runtime.Snapshot with
                    {
                        Messages = [.. runtime.Snapshot.Messages.Select(item => item with
                        {
                            Images = item.Images?.Select(current => current with
                            {
                                Attachment = current.Attachment is { } attachment
                                    ? new AgentImageAttachment(attachment.FileName, attachment.MediaType, attachment.Content)
                                    : null,
                            }).ToArray(),
                            HiddenReferences = item.HiddenReferences?.ToArray(),
                            Files = item.Files?.ToArray(),
                        })],
                        ProvisionalAssistantText = $"Streaming update {index}.",
                    };
                    runtime.RaiseChanged();
                    await Task.Delay(50);
                    window.UpdateLayout();
                    Assert.Same(message, model.Messages[20]);
                    Assert.Same(row, rows.ContainerFromIndex(20));
                    Assert.Same(bitmap, thumbnail?.Source);
                }
                Assert.InRange(minimumOffset, offset - 1, offset + 1);
                Assert.InRange(transcript.Offset.Y, offset - 1, offset + 1);
                runtime.Snapshot = runtime.Snapshot with
                {
                    Messages = [.. runtime.Snapshot.Messages.Select((item, index) => index == 23
                        ? item with { Content = "The committed content really changed." } : item)],
                };
                runtime.RaiseChanged();
                await Task.Delay(80);
                window.UpdateLayout();
                Assert.Equal("The committed content really changed.", model.Messages[23].Content);
                Assert.Same(row, rows.ContainerFromIndex(20));
            }
            finally { window.Close(); }
        }, typeof(AgentAttachmentHeadlessApplication));

    /// <summary>Clicks the centre of <paramref name="target"/> with the pointer, re-aiming after each layout, until <paramref name="landed"/> holds.</summary>
    private static async Task ClickUntilAsync(Window window, Control target, Func<bool> landed)
    {
        for (var attempt = 0; attempt < 20 && !landed(); attempt++)
        {
            window.UpdateLayout();
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            await Task.Delay(50);
        }

        Assert.True(landed(), "The pointer click never landed on the target.");
    }

    private static async Task WaitForSettledTranscriptEndAsync(Window window, ScrollViewer transcript)
    {
        var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 10;
        while (true)
        {
            window.UpdateLayout();
            var extent = transcript.Extent.Height;
            await Task.Delay(50);
            window.UpdateLayout();
            var atEnd = transcript.Offset.Y
                >= transcript.Extent.Height - transcript.Viewport.Height - 1;
            if (atEnd && transcript.Extent.Height == extent)
            {
                return;
            }

            Assert.True(Stopwatch.GetTimestamp() < deadline, "The transcript never settled at its end.");
        }
    }

    [Fact]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    public Task Chat_images_preserve_aspect_ratio_and_open_a_zoomable_preview() =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0);
            var landscape = ChatImage("landscape.png", 1200, 600);
            var portrait = ChatImage("portrait.png", 200, 400);
            using var runtime = new StubGovernedRuntime
            {
                Snapshot = Snapshot(providerId: provider.Id, messages:
                    [new(AgentChatMessageRole.User, "See these images", Images: [landscape, portrait])]),
            };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Content = view, Width = 700, Height = 900 };
            try
            {
                window.Show();
                window.UpdateLayout();
                var previews = view.GetVisualDescendants().OfType<AgentChatImagePreview>().ToArray();
                Assert.Equal(2, previews.Length);
                foreach (var preview in previews)
                {
                    var thumbnail = preview.FindControl<Image>("Thumbnail")!;
                    await WaitUntilAsync(() => thumbnail.Source is not null);
                    window.UpdateLayout();
                    var source = Assert.IsAssignableFrom<Bitmap>(thumbnail.Source);
                    var original = ReferenceEquals(preview.Attachment, landscape) ? new Avalonia.Size(1200, 600) : new Avalonia.Size(200, 400);
                    Assert.InRange(source.PixelSize.Width, 1, 540);
                    Assert.InRange(thumbnail.Bounds.Width, 1, 270);
                    Assert.InRange(thumbnail.Bounds.Height, 1, 160);
                    Assert.Equal(original.Width / original.Height, thumbnail.Bounds.Width / thumbnail.Bounds.Height, precision: 2);
                }
                var first = previews[0];
                var open = first.FindControl<Button>("OpenPreview")!;
                var popup = first.FindControl<Avalonia.Controls.Primitives.Popup>("PreviewPopup")!;
                // The button turns on once its image loads, and the transcript
                // keeps scrolling to its end on later dispatcher turns as the
                // images arrive, so on a slow runner the button can move between
                // aiming and the click (v0.1.97 release run): aim again until the
                // click lands and opens the preview.
                await WaitUntilAsync(() => open.IsEffectivelyEnabled);
                await ClickUntilAsync(window, open, () => popup.IsOpen);
                var enlarged = first.FindControl<ZoomableImageView>("EnlargedImage")!;
                await WaitUntilAsync(() => enlarged.Source is not null);
                Assert.Equal(1200, enlarged.Source!.PixelSize.Width);
                var scale = enlarged.Scale;
                enlarged.ZoomIn();
                Assert.True(enlarged.Scale > scale);
                first.FindControl<Button>("ClosePreview")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(popup.IsOpen);
                Assert.Null(enlarged.Source);
                open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(popup.IsOpen);
                await WaitUntilAsync(() => enlarged.Source is not null);
                view.IsVisible = false;
                Assert.Null(enlarged.Source);
                Assert.Null(first.FindControl<Image>("Thumbnail")!.Source);
                view.IsVisible = true;
                window.UpdateLayout();
                await WaitUntilAsync(() => first.FindControl<Image>("Thumbnail")!.Source is not null);
                window.Content = null;
                Assert.All(previews, preview => Assert.Null(preview.FindControl<Image>("Thumbnail")!.Source));
            }
            finally { window.Close(); }
        }, typeof(AgentAttachmentHeadlessApplication));

    [Theory]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    [InlineData(false)]
    [InlineData(true)]
    public Task Unavailable_or_invalid_chat_images_have_a_readable_fallback(bool invalid) =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var attachment = invalid ? new AgentImageAttachment("broken.png", "image/png",
                [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]) : null;
            var preview = new AgentChatImagePreview { Attachment = new("broken.png", "image/png", 8, attachment) };
            var window = new Window { Content = preview, Width = 400, Height = 400 };
            try
            {
                window.Show();
                window.UpdateLayout();
                await WaitUntilAsync(() => preview.FindControl<TextBlock>("Fallback")!.Text?.Contains("unavailable", StringComparison.Ordinal) == true);
                Assert.False(preview.FindControl<Button>("OpenPreview")!.IsEnabled);
                Assert.Null(preview.FindControl<Image>("Thumbnail")!.Source);
            }
            finally { window.Close(); }
        }, typeof(AgentAttachmentHeadlessApplication));

    [Fact]
    public void Chat_preview_payload_is_omitted_from_serialized_presentation_metadata()
    {
        var image = ChatImage("image.png", 20, 10);
        var json = System.Text.Json.JsonSerializer.Serialize(image);
        Assert.DoesNotContain("Attachment", json, StringComparison.Ordinal);
        Assert.DoesNotContain(Convert.ToBase64String(image.Attachment!.Content), json, StringComparison.Ordinal);
    }

    private static AgentChatImage ChatImage(string name, int width, int height)
    {
        using var source = new SKBitmap(width, height);
        source.Erase(SKColors.CornflowerBlue);
        using var encoded = source.Encode(SKEncodedImageFormat.Png, 100);
        var attachment = new AgentImageAttachment(name, "image/png", encoded.ToArray());
        return new(name, "image/png", attachment.Content.Length, attachment);
    }
}
