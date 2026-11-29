using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.Application;
using Asura.Core;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

public sealed partial class AgentChatViewModelTests
{
    [Fact]
    public void Pasted_image_output_capacity_is_bounded_for_irregular_encoder_writes()
    {
        using var output = new AgentAttachmentImport.PastedImageBuffer();
        output.Write(new byte[3 * AgentImageAttachment.MaximumBytes / 4]);
        output.Write(new byte[AgentImageAttachment.MaximumBytes / 8]);
        Assert.False(output.ExceededLimit);
        Assert.Equal(7L * AgentImageAttachment.MaximumBytes / 8, output.Length);
        Assert.InRange(output.Capacity, (int)output.Length, AgentImageAttachment.MaximumBytes);
    }

    [Fact]
    public void Pasted_image_output_stops_at_the_existing_attachment_byte_limit()
    {
        using var output = new AgentAttachmentImport.PastedImageBuffer();
        var chunk = new byte[64 * 1024];
        for (var index = 0; index < AgentImageAttachment.MaximumBytes / chunk.Length; index++)
        {
            output.Write(chunk);
        }
        Assert.False(output.ExceededLimit);
        output.WriteByte(1);
        output.Write(chunk, 0, chunk.Length);
        Assert.True(output.ExceededLimit);
        Assert.Equal(AgentImageAttachment.MaximumBytes, output.Length);
        Assert.Equal(AgentImageAttachment.MaximumBytes, output.Capacity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task File_draft_is_restored_only_when_the_failed_send_did_not_commit(bool committed)
    {
        var provider = Provider("provider", "Provider", 0);
        using var runtime = new StubGovernedRuntime
        {
            SendResult = new(false, "agent_provider_failed", "Provider unavailable.", InitialPromptCommitted: committed),
        };
        using var profiles = new StubProfileRuntime { Profiles = [provider] };
        using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance) { Prompt = "Read it" };
        var file = new AgentFileAttachment(Guid.NewGuid().ToString("N"), "notes.txt", 12);
        model.AddPendingFiles([file]);
        await model.SendAsync(Target(), Policy(provider), CancellationToken.None);
        if (committed) { Assert.Empty(model.PendingFiles); }
        else { Assert.Equal(file, Assert.Single(model.PendingFiles)); }
    }

    [Theory]
    [InlineData(false, "notes.txt")]
    [InlineData(true, "archive.zip")]
    [InlineData(true, "document.pdf")]
    [InlineData(false, "unknown.format")]
    public Task Composer_attaches_arbitrary_files_by_picker_import_and_clipboard(bool clipboard, string name) =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0, supportsImageInput: false);
            using var runtime = new StubGovernedRuntime { Snapshot = Snapshot(providerId: provider.Id), SupportsFileAttachments = true };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Width = 420, Height = 700, Content = view };
            var directory = Directory.CreateTempSubdirectory("asura-composer-files-");
            try
            {
                window.Show();
                var path = System.IO.Path.Combine(directory.FullName, name);
                byte[] bytes = [0, 255, 128, 23];
                await File.WriteAllBytesAsync(path, bytes);
                using var file = await window.StorageProvider.TryGetFileFromPathAsync(path);
                Assert.NotNull(file);
                if (clipboard)
                {
                    await window.Clipboard!.SetFilesAsync([file]);
                    view.FindControl<TextBox>("AgentChatPromptInput")!.Paste();
                    await WaitUntilAsync(() => model.HasPendingFiles);
                }
                else
                {
                    FilePickerOpenOptions? options = null;
                    await AgentAttachmentImport.PickAsync(request =>
                    {
                        options = request;
                        return Task.FromResult<IReadOnlyList<IStorageFile>>([file]);
                    }, model, CancellationToken.None);
                    Assert.NotNull(options);
                    Assert.Equal("Attach Files", options.Title);
                    Assert.True(options.AllowMultiple);
                    Assert.Same(FilePickerFileTypes.All, Assert.Single(options.FileTypeFilter!));
                }
                var attached = Assert.Single(model.PendingFiles);
                Assert.Equal(bytes, runtime.ImportedFiles[attached.Id]);
                Assert.True(model.CanSend);
                window.UpdateLayout();
                Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == name);
                var remove = view.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Tag, attached));
                remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Empty(model.PendingFiles);
                await AgentAttachmentImport.AddFilesAsync(model, [file], CancellationToken.None);
                File.Delete(path);
                await model.SendAsync(Target(), Policy(provider), CancellationToken.None);
                Assert.Equal(name, Assert.Single(runtime.LastRequest!.Files).FileName);
                Assert.Empty(model.PendingFiles);
            }
            finally { window.Close(); directory.Delete(recursive: true); }
        });

    [Fact]
    public Task Composer_refuses_files_that_together_exceed_the_prompt_total() =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0, supportsImageInput: false);
            using var runtime = new StubGovernedRuntime { Snapshot = Snapshot(providerId: provider.Id), SupportsFileAttachments = true };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            model.AddPendingFiles(Enumerable.Range(0, 4).Select(index =>
                new AgentFileAttachment(Guid.NewGuid().ToString("N"), $"large-{index}.bin", AgentFileAttachment.MaximumBytes)));
            var window = new Window { Width = 420, Height = 700 };
            var directory = Directory.CreateTempSubdirectory("asura-composer-total-");
            try
            {
                window.Show();
                var path = System.IO.Path.Combine(directory.FullName, "notes.txt");
                await File.WriteAllBytesAsync(path, [1, 2, 3]);
                using var file = await window.StorageProvider.TryGetFileFromPathAsync(path);
                Assert.NotNull(file);

                var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => AgentAttachmentImport.AddFilesAsync(model, [file], CancellationToken.None));

                Assert.Equal(
                    "Attachments together can’t be larger than 200 MiB. Remove some, then try again.",
                    AgentAttachmentImport.FailureText(refusal));
                Assert.Equal(4, model.PendingFiles.Count);
            }
            finally { window.Close(); directory.Delete(recursive: true); }
        });

    [Fact]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    public Task Composer_pastes_a_bitmap_as_a_png_attachment() =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0, supportsImageInput: true);
            using var runtime = new StubGovernedRuntime { Snapshot = Snapshot(providerId: provider.Id) };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Width = 420, Height = 700, Content = view };
            try
            {
                window.Show();
                using var bitmap = new WriteableBitmap(new PixelSize(2, 2), new Vector(96, 96));
                await window.Clipboard!.SetBitmapAsync(bitmap);
                Assert.IsType<TextBox>(view.FindControl<TextBox>("AgentChatPromptInput")).Paste();
                await WaitUntilAsync(() => model.HasPendingImages || model.HasAttachmentError);
                Assert.Empty(model.AttachmentError);
                var image = Assert.Single(model.PendingImages);
                Assert.Equal("image/png", image.MediaType);
                using var content = new MemoryStream(image.Content.ToArray());
                using var decoded = new Bitmap(content);
                Assert.Equal(new PixelSize(2, 2), decoded.PixelSize);
            }
            finally
            {
                window.Close();
            }
        }, typeof(AgentAttachmentHeadlessApplication));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Composer_image_file_import_is_visible_removable_and_sent(bool clipboard) =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0, supportsImageInput: true);
            using var runtime = new StubGovernedRuntime { Snapshot = Snapshot(providerId: provider.Id) };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance);
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Width = 420, Height = 700, Content = view };
            var directory = Directory.CreateTempSubdirectory("asura-composer-");
            try
            {
                window.Show();
                await File.WriteAllBytesAsync(System.IO.Path.Combine(directory.FullName, "test.png"), [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
                using var file = await window.StorageProvider.TryGetFileFromPathAsync(System.IO.Path.Combine(directory.FullName, "test.png"));
                Assert.NotNull(file);
                var prompt = Assert.IsType<TextBox>(view.FindControl<TextBox>("AgentChatPromptInput"));
                if (clipboard)
                {
                    await window.Clipboard!.SetFilesAsync([file]);
                    prompt.Paste();
                    await WaitUntilAsync(() => model.HasPendingImages);
                }
                else
                {
                    await AgentAttachmentImport.AddFilesAsync(model, [file], CancellationToken.None);
                }
                window.UpdateLayout();
                Assert.True(Assert.IsType<ItemsControl>(view.FindControl<ItemsControl>("AgentPendingImages")).IsEffectivelyVisible);
                Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == "test.png");
                Assert.True(model.CanSend);
                var remove = Assert.Single(view.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Remove attached image test.png");
                remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Empty(model.PendingImages);
                await AgentAttachmentImport.AddFilesAsync(model, [file], CancellationToken.None);
                await model.SendAsync(Target(), Policy(provider), CancellationToken.None);
                Assert.Equal("test.png", Assert.Single(Assert.IsType<GovernedAgentPrompt>(runtime.LastRequest).Images).FileName);
                Assert.Empty(model.PendingImages);
            }
            finally
            {
                window.Close();
                directory.Delete(recursive: true);
            }
        });

    [Fact]
    public Task Composer_pastes_text_and_reports_invalid_files_without_losing_draft_images() =>
        RunAgentComposerHeadlessAsync(async () =>
        {
            var provider = Provider("provider", "Provider", 0, supportsImageInput: true);
            using var runtime = new StubGovernedRuntime { Snapshot = Snapshot(providerId: provider.Id) };
            using var profiles = new StubProfileRuntime { Profiles = [provider] };
            using var model = new AgentChatViewModel(runtime, profiles, ImmediateUiThreadDispatcher.Instance) { Prompt = "replace me" };
            var view = new AgentWorkspaceView { DataContext = new AgentComposerHost(model) };
            var window = new Window { Width = 420, Height = 700, Content = view };
            var directory = Directory.CreateTempSubdirectory("asura-composer-");
            try
            {
                window.Show();
                var prompt = Assert.IsType<TextBox>(view.FindControl<TextBox>("AgentChatPromptInput"));
                prompt.SelectAll();
                await window.Clipboard!.SetTextAsync("pasted text\nsecond line");
                prompt.Paste();
                await WaitUntilAsync(() => model.Prompt == "pasted text\nsecond line");
                await File.WriteAllBytesAsync(System.IO.Path.Combine(directory.FullName, "keep.png"), [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
                using var valid = await window.StorageProvider.TryGetFileFromPathAsync(System.IO.Path.Combine(directory.FullName, "keep.png"));
                Assert.NotNull(valid);
                await AgentAttachmentImport.AddFilesAsync(model, [valid], CancellationToken.None);
                await File.WriteAllBytesAsync(System.IO.Path.Combine(directory.FullName, "invalid.png"), [1, 2, 3]);
                using var invalid = await window.StorageProvider.TryGetFileFromPathAsync(System.IO.Path.Combine(directory.FullName, "invalid.png"));
                Assert.NotNull(invalid);
                await window.Clipboard!.SetFilesAsync([invalid]);
                prompt.Paste();
                await WaitUntilAsync(() => model.HasAttachmentError);
                Assert.Equal("keep.png", Assert.Single(model.PendingImages).FileName);
                window.UpdateLayout();
                Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == model.AttachmentError);
                Assert.Equal("pasted text\nsecond line", model.Prompt);
            }
            finally
            {
                window.Close();
                directory.Delete(recursive: true);
            }
        });

}

/// <summary>
/// The headless application that draws with Skia, for tests that need real
/// bitmaps: the headless renderer decodes every image to a 1×1 stub.
///
/// It cannot share a test process with the headless-drawing applications.
/// Avalonia's <c>GlyphRun</c> keeps, in a static field, the render interface of
/// the first session in the process that shapes text, so a Skia session after a
/// headless one shapes headless glyph runs that its Skia frames cannot draw:
/// every frame throws, the compositor's readback never moves, and pointer input
/// is hit-tested against a scene from before the images loaded (v0.1.97 and
/// v0.1.110 release runs). The other way round, a headless session after a
/// Skia one fails to lay out text. Every test that starts this application
/// carries <c>[Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]</c>, and the
/// repository's runners give those tests a process of their own.
/// </summary>
public static class AgentAttachmentHeadlessApplication
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Asura.App.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>The trait that sends a test to the Skia test process.</summary>
public static class SkiaHeadless
{
    public const string Trait = "Rendering";
    public const string Skia = "Skia";
}
