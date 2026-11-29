using System.Reflection;
using Avalonia.Controls;
using Avalonia.Media;

namespace Asura.App.Tests;

/// <summary>
/// Keeps the Skia-drawn headless tests in a test process of their own; see
/// <see cref="AgentAttachmentHeadlessApplication"/> for why they cannot share one.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class SkiaHeadlessIsolationTests
{
    private static readonly string TestSourceDirectory = FindTestSourceDirectory();

    [Fact]
    public void Every_test_that_draws_with_Skia_carries_the_Skia_trait()
    {
        var application = $"typeof({nameof(AgentAttachmentHeadlessApplication)})";
        var untagged = new List<string>();
        foreach (var file in Directory.EnumerateFiles(TestSourceDirectory, "*.cs"))
        {
            var lines = File.ReadAllLines(file);
            for (var line = 0; line < lines.Length; line++)
            {
                if (!lines[line].Contains(application, StringComparison.Ordinal))
                {
                    continue;
                }

                var attribute = line;
                while (attribute > 0 && !IsTestAttribute(lines[attribute]))
                {
                    attribute--;
                }

                var declaration = lines.Skip(attribute).Take(line - attribute + 1);
                if (!declaration.Any(text => text.Contains(
                        "[Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]",
                        StringComparison.Ordinal)))
                {
                    untagged.Add($"{Path.GetFileName(file)}:{line + 1}");
                }
            }
        }

        Assert.Empty(untagged);
    }

    [Fact]
    [Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]
    public async Task This_process_shapes_text_for_Skia()
    {
        await using var session = HeadlessSessions.StartNew(typeof(AgentAttachmentHeadlessApplication));
        var glyphRunRenderer = await session.Dispatch(
            () =>
            {
                var window = new Window { Content = new TextBlock { Text = "Shaped" } };
                window.Show();
                window.UpdateLayout();
                window.Close();
                return GlyphRunRenderInterface();
            },
            CancellationToken.None);

        Assert.True(
            glyphRunRenderer.StartsWith("Avalonia.Skia.", StringComparison.Ordinal),
            $"This process shapes glyph runs with {glyphRunRenderer}, so its Skia frames cannot draw text. "
            + "A headless-drawing test ran in it first: run the Skia tests on their own with "
            + $"--filter \"{SkiaHeadless.Trait}={SkiaHeadless.Skia}\" and the rest with "
            + $"--filter \"{SkiaHeadless.Trait}!={SkiaHeadless.Skia}\", as ./scripts/check.sh does.");
    }

    private static string GlyphRunRenderInterface()
    {
        var field = typeof(GlyphRun).GetField("s_renderInterface", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(nameof(GlyphRun), "s_renderInterface");
        return field.GetValue(null)?.GetType().FullName ?? "nothing";
    }

    private static string FindTestSourceDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Asura.slnx")))
            {
                return Path.Combine(directory.FullName, "tests", "Asura.App.Tests");
            }
        }

        throw new DirectoryNotFoundException("Unable to locate the Asura repository root.");
    }

    private static bool IsTestAttribute(string line)
    {
        var text = line.TrimStart();
        return text.StartsWith("[Fact]", StringComparison.Ordinal)
            || text.StartsWith("[Fact(", StringComparison.Ordinal)
            || text.StartsWith("[Theory]", StringComparison.Ordinal)
            || text.StartsWith("[Theory(", StringComparison.Ordinal);
    }
}
