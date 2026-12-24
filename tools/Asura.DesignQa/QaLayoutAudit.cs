using System.Text.Json;
using Asura.App.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace Asura.DesignQa;

/// <summary>
/// Records, for every capture, the places where the layout did not have room:
/// text shown with an ellipsis, text wider than its box, a word broken across
/// two lines, glyphs cut by what clips them, and controls laid out beyond
/// their parent. A run writes them to
/// <c>layout.json</c> beside its captures.
/// </summary>
/// <remarks>
/// English has such places too: a long file name is meant to end in an
/// ellipsis. A language is therefore judged against the English run of the
/// same build, and only what is new in the language is a finding;
/// <c>scripts/check-design-qa-locales.py</c> does that comparison. An element
/// is the same one in both runs when it has the same path from the capture's
/// root, which holds because a language changes the text and not the tree.
/// Text a control draws itself (the terminal, charts) is not seen.
/// </remarks>
internal static class QaLayoutAudit
{
    /// <summary>Layout rounds to whole pixels, so anything under one is not a miss.</summary>
    private const double Tolerance = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly List<Finding> Findings = [];

    public const string FileName = "layout.json";

    /// <summary>Walks what a capture is about to render.</summary>
    public static void Record(string capture, Visual root) =>
        Walk(capture, root, root, root.GetType().Name, view: root.GetType().Name);

    public static void Write(string directory)
    {
        File.WriteAllText(
            Path.Combine(directory, FileName),
            JsonSerializer.Serialize(Findings, JsonOptions) + Environment.NewLine);
        Console.WriteLine($"LAYOUT {Findings.Count} places without room -> {Path.Combine(directory, FileName)}");
    }

    private static void Walk(string capture, Visual root, Visual visual, string path, string view)
    {
        if (!visual.IsVisible || visual.Opacity <= 0 || visual.Bounds.Width <= 0 || visual.Bounds.Height <= 0)
        {
            return;
        }

        if (visual is Control control)
        {
            if (IsProductView(control))
            {
                view = control.GetType().Name;
            }

            if (control is TextBlock text)
            {
                AuditText(capture, root, text, path, view);
            }

            AuditPlacement(capture, control, path, view);
        }

        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var child in visual.GetVisualChildren())
        {
            // A name the view gave an element says more than its position does.
            var name = Describe(child);
            var index = seen.GetValueOrDefault(name);
            seen[name] = index + 1;
            Walk(capture, root, child, $"{path}/{name}[{index}]", view);
        }
    }

    /// <summary>A view or window of the product, which is where a finding is fixed.</summary>
    private static bool IsProductView(Control control) =>
        control is UserControl or Window
        && control.GetType().Namespace?.StartsWith("Asura", StringComparison.Ordinal) == true;

    private static void AuditText(string capture, Visual root, TextBlock text, string path, string view)
    {
        var content = text.Text ?? text.Inlines?.Text;
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var lines = text.TextLayout.TextLines;
        if (lines.Any(line => line.HasCollapsed))
        {
            Add(capture, "trimmed", path, view, content);
        }
        else if (lines.Any(line => line.HasOverflowed))
        {
            Add(capture, "overflow", path, view, content);
        }

        if (BreaksAWord(content, lines))
        {
            Add(capture, "broken", path, view, content);
        }

        // Ink above the first line's box or below the last is lost when the
        // block or something around it clips there: a capital with a mark over
        // it, a stacked Vietnamese or Thai mark, a line there is no height for.
        var top = text.Padding.Top;
        var inkTop = double.PositiveInfinity;
        var inkBottom = double.NegativeInfinity;
        foreach (var line in lines)
        {
            foreach (var run in line.TextRuns.OfType<ShapedTextRun>())
            {
                if (run.GlyphRun.GlyphInfos.Count == 0)
                {
                    continue;
                }

                var ink = run.GlyphRun.InkBounds;
                var baseline = top + line.Baseline - run.GlyphRun.BaselineOrigin.Y;
                inkTop = Math.Min(inkTop, baseline + ink.Top);
                inkBottom = Math.Max(inkBottom, baseline + ink.Bottom);
            }

            top += line.Height;
        }

        if (inkTop > inkBottom || text.TransformToVisual(root) is not { } toRoot)
        {
            return;
        }

        var inkInRoot = new Rect(0, inkTop, text.Bounds.Width, inkBottom - inkTop).TransformToAABB(toRoot);

        // The nearest element that cuts more than a pixel off the ink, from
        // the block outwards, is the one to give room.
        foreach (var (owner, clip) in ClipsAround(root, text))
        {
            var lost = Math.Max(clip.Top - inkInRoot.Top, inkInRoot.Bottom - clip.Bottom);
            if (lost > Tolerance)
            {
                Add(capture, "cut", path, view, content, lost, Describe(owner));
                return;
            }
        }
    }

    /// <summary>
    /// Whether a line ends inside a word: wrapping found no space in a word
    /// wider than the block and went on to the next line mid-word
    /// ("Benachrichtigunge" / "n"). Only scripts that put spaces between
    /// words are judged; Japanese, Chinese and Thai break between any two
    /// characters by rule.
    /// </summary>
    private static bool BreaksAWord(string content, IReadOnlyList<TextLine> lines)
    {
        for (var index = 0; index < lines.Count - 1; index++)
        {
            var next = lines[index].FirstTextSourceIndex + lines[index].Length;
            if (next > 0
                && next < content.Length
                && IsSpacedLetter(content[next - 1])
                && IsSpacedLetter(content[next]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A Latin, Greek or Cyrillic letter, Vietnamese's included.</summary>
    private static bool IsSpacedLetter(char character) =>
        char.IsLetter(character) && (character < '\u0530' || character is >= '\u1E00' and <= '\u1FFF');

    /// <summary>
    /// What clips an element, in the root's coordinates and from the element
    /// outwards: itself and the ancestors that clip to their bounds or to a
    /// shape, up to the nearest scrolling viewport. A viewport cuts whatever
    /// is scrolled out of it, and so does everything above it, which is not a
    /// fault of the text.
    /// </summary>
    private static IEnumerable<(Visual Owner, Rect Clip)> ClipsAround(Visual root, Visual element)
    {
        for (Visual? visual = element; visual is not null and not ScrollContentPresenter; visual = visual.GetVisualParent())
        {
            if (visual.TransformToVisual(root) is { } toRoot)
            {
                if (visual.ClipToBounds)
                {
                    yield return (visual, new Rect(visual.Bounds.Size).TransformToAABB(toRoot));
                }

                if (visual.Clip is { } shape)
                {
                    yield return (visual, shape.Bounds.TransformToAABB(toRoot));
                }
            }

            if (ReferenceEquals(visual, root))
            {
                break;
            }
        }
    }

    private static string Describe(Visual visual) =>
        visual is StyledElement { Name: { Length: > 0 } name }
            ? $"{visual.GetType().Name}#{name}"
            : visual.GetType().Name;

    /// <summary>
    /// A control given a place that reaches past its parent is drawn over a
    /// neighbor or clipped by an ancestor. Content that scrolls is larger than
    /// its viewport by design, and a canvas places children anywhere.
    /// </summary>
    private static void AuditPlacement(string capture, Control control, string path, string view)
    {
        if (control.GetVisualParent() is not Layoutable parent
            || parent is ScrollContentPresenter or Canvas or Viewbox or LayoutTransformControl
            // A popup draws nothing in place, and these two overhang by design:
            // the badge on the Workspaces button, and a rail tile's actions,
            // which keep their full width while the tile clips them.
            || control is Popup
            || control is ActivityIndicator { Name: "WorkspacesMenuBadge", Parent: Panel { Parent: Button { Name: "WorkspacesMenuButton" } } }
            || control is { Name: "PART_Actions", TemplatedParent: WorkspaceRailTile })
        {
            return;
        }

        var bounds = control.Bounds;
        var beyond = Math.Max(
            Math.Max(-bounds.Left, -bounds.Top),
            Math.Max(bounds.Right - parent.Bounds.Width, bounds.Bottom - parent.Bounds.Height));
        if (beyond > Tolerance)
        {
            Add(capture, "outside", path, view, text: null, beyond);
        }
    }

    private static void Add(string capture, string kind, string path, string view, string? text, double? by = null, string? clip = null) =>
        Findings.Add(new Finding(capture, kind, view, path, text, by is { } pixels ? Math.Round(pixels, 1) : null, clip));

    /// <param name="By">How many pixels are cut or lie outside, where that is known.</param>
    /// <param name="Clip">The element that cuts the ink.</param>
    private sealed record Finding(string Capture, string Kind, string View, string Path, string? Text, double? By, string? Clip);
}
