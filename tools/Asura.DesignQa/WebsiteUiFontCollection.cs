using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace Asura.DesignQa;

/// <summary>
/// SF Pro faces for headless layout checks and website artwork.
/// </summary>
/// <remarks>
/// Headless Skia defaults to Helvetica on macOS. Layout checks load the
/// system UI font directly from macOS. Website exports use the separate
/// SF Pro Text files installed for artwork. Neither source is bundled.
/// </remarks>
internal sealed class WebsiteUiFontCollection : FontCollectionBase
{
    private const string FamilyName = "SF Pro Text";
    private const string SystemFamily = "System Font";

    public static readonly Uri CollectionKey =
        new("fonts:AsuraWebsiteUi", UriKind.Absolute);

    private const string FilePattern = "SF-Pro-Text-*.otf";

    /// <summary>
    /// Loads the faces at once. The font manager is already up when
    /// <c>ConfigureFonts</c> runs, which is the only place this is created.
    /// </summary>
    public WebsiteUiFontCollection(bool systemFont)
    {
        var family = systemFont ? SystemFamily : FamilyName;
        string[] files = systemFont
            ? ["/System/Library/Fonts/SFNS.ttf", "/System/Library/Fonts/SFNSItalic.ttf"]
            : FindFontFiles();
        foreach (var file in files)
        {
            using var stream = File.OpenRead(file);
            if (!TryAddGlyphTypeface(stream, out _))
            {
                throw new InvalidOperationException(
                    $"Design QA could not load the interface font file {file}.");
            }
        }

        if (!((IFontCollection)this).TryGetGlyphTypeface(
                family, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, out var regular))
        {
            throw new InvalidOperationException($"The loaded fonts do not contain {family}.");
        }

        Console.WriteLine(
            $"FONT {regular.FamilyName}: {files.Length} faces from {Path.GetDirectoryName(files[0])}");
    }

    public override Uri Key => CollectionKey;

    public static string FamilyReference(bool systemFont) =>
        $"fonts:AsuraWebsiteUi#{(systemFont ? SystemFamily : FamilyName)}";

    private static string[] FindFontFiles()
    {
        var candidates = new List<string>();
        if (Environment.GetEnvironmentVariable("ASURA_WEBSITE_FONT_DIR") is { Length: > 0 } configured)
        {
            candidates.Add(configured);
        }

        if (FindRepositoryRoot() is { } repositoryRoot)
        {
            candidates.Add(repositoryRoot);
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        candidates.Add(Path.Combine(home, "Library", "Fonts"));
        candidates.Add("/Library/Fonts");

        foreach (var directory in candidates.Where(Directory.Exists))
        {
            var files = Directory.GetFiles(directory, FilePattern);
            if (files.Length > 0)
            {
                Array.Sort(files, StringComparer.Ordinal);
                return files;
            }
        }

        throw new InvalidOperationException(
            $"Website export needs {FamilyName} ({FilePattern}). Download Apple's SF Pro "
            + "(developer.apple.com/fonts), then install it with Font Book, copy the files "
            + "to the repository root, or point ASURA_WEBSITE_FONT_DIR at them. Searched: "
            + string.Join(", ", candidates));
    }

    /// <summary>The nearest ancestor of the working directory that holds <c>global.json</c>.</summary>
    private static string? FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "global.json")))
            {
                return directory.FullName;
            }
        }

        return null;
    }
}
