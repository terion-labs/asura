using Asura.Core.Vocabulary;

namespace Asura.Application.Previews;

/// <summary>
/// What kind of file a name says it is, in the words Finder uses: "ZIP
/// archive", "Markdown document", "Dynamic library". Used where the host has
/// no description of its own to give (every platform but macOS, and remote
/// files whose type the system has never seen), and by the binary preview,
/// which names the format rather than spelling its extension in capitals.
/// </summary>
public static class FileKinds
{
    /// <summary>A file kind and the symbol that stands for it.</summary>
    public sealed record FileKind(string Name, string Symbol);

    public const string DocumentSymbol = "DocumentOnePage";

    private static readonly Dictionary<string, FileKind> Known = Build();

    /// <summary>
    /// The kind for a file name, or null when the extension is not one this
    /// table knows. Callers word the fallback themselves.
    /// </summary>
    public static FileKind? Find(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var extension = PreviewText.Extension(fileName);
        if (fileName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
        {
            extension = "tgz";
        }

        return Known.GetValueOrDefault(extension);
    }

    /// <summary>
    /// The kind for a file name, always: a known kind, else "PNG file"-style
    /// naming for an unknown extension, else "Document" when there is none.
    /// </summary>
    public static string Describe(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (Find(fileName) is { } kind)
        {
            return kind.Name;
        }

        var extension = PreviewText.Extension(fileName);
        return extension.Length == 0
            ? FilesText.FileKindDocument
            : FilesText.FileKindByExtension(extension.ToUpperInvariant());
    }

    private static Dictionary<string, FileKind> Build()
    {
        var table = new Dictionary<string, FileKind>(StringComparer.Ordinal);

        void Add(string name, string symbol, params string[] extensions)
        {
            foreach (var extension in extensions)
            {
                table[extension] = new FileKind(name, symbol);
            }
        }

        // Text and data.
        Add(FilesText.FileKindPlainTextDocument, DocumentSymbol, "txt", "text", "log");
        Add(FilesText.FileKindMarkdownDocument, DocumentSymbol, "md", "markdown", "mdown", "mkd");
        Add(FilesText.FileKindCsvDocument, "DocumentTable", "csv");
        Add(FilesText.FileKindTsvDocument, "DocumentTable", "tsv");
        Add(FilesText.FileKindJsonDocument, "DocumentData", "json", "jsonc", "webmanifest");
        Add(FilesText.FileKindXmlDocument, "DocumentData", "xml", "xsd", "xsl", "xslt", "plist", "resx");
        Add(FilesText.FileKindYamlDocument, "DocumentData", "yaml", "yml");
        Add(FilesText.FileKindTomlDocument, "DocumentData", "toml");
        Add(FilesText.FileKindHtmlDocument, "Globe", "html", "htm", "xhtml");
        Add(FilesText.FileKindPdfDocument, DocumentSymbol, "pdf");
        Add(FilesText.FileKindRichTextDocument, DocumentSymbol, "rtf");

        // Source code.
        Add(FilesText.FileKindCSharpSource, "CodeBlock", "cs");
        Add(FilesText.FileKindCSource, "CodeBlock", "c", "h");
        Add(FilesText.FileKindCppSource, "CodeBlock", "cpp", "cc", "cxx", "hpp");
        Add(FilesText.FileKindSwiftSource, "CodeBlock", "swift");
        Add(FilesText.FileKindObjectiveCSource, "CodeBlock", "m", "mm");
        Add(FilesText.FileKindPythonScript, "CodeBlock", "py");
        Add(FilesText.FileKindJavaScript, "CodeBlock", "js", "mjs", "cjs");
        Add(FilesText.FileKindTypeScript, "CodeBlock", "ts", "tsx");
        Add(FilesText.FileKindShellScript, "CodeBlock", "sh", "bash", "zsh");
        Add(FilesText.FileKindGoSource, "CodeBlock", "go");
        Add(FilesText.FileKindRustSource, "CodeBlock", "rs");
        Add(FilesText.FileKindJavaSource, "CodeBlock", "java");
        Add(FilesText.FileKindSqlFile, "CodeBlock", "sql");
        Add(FilesText.FileKindCssStyleSheet, "CodeBlock", "css");
        Add(FilesText.FileKindMSBuildProject, "CodeBlock", "csproj", "props", "targets");

        // Pictures.
        Add(FilesText.FileKindPngImage, "Image", "png");
        Add(FilesText.FileKindJpegImage, "Image", "jpg", "jpeg");
        Add(FilesText.FileKindGifImage, "Image", "gif");
        Add(FilesText.FileKindWebPImage, "Image", "webp");
        Add(FilesText.FileKindHeicImage, "Image", "heic", "heif");
        Add(FilesText.FileKindTiffImage, "Image", "tif", "tiff");
        Add(FilesText.FileKindBmpImage, "Image", "bmp");
        Add(FilesText.FileKindSvgImage, "Image", "svg");
        Add(FilesText.FileKindIcon, "Image", "ico", "icns");
        Add(FilesText.FileKindPhotoshopDocument, "Image", "psd");
        Add(FilesText.FileKindIllustratorDocument, "Image", "ai");
        Add(FilesText.FileKindSketchDocument, "Image", "sketch");
        Add(FilesText.FileKindFigmaDocument, "Image", "fig");
        Add(FilesText.FileKindGimpImage, "Image", "xcf");

        // Archives and disk images.
        Add(FilesText.FileKindZipArchive, "FolderZip", "zip");
        Add(FilesText.FileKindTarArchive, "FolderZip", "tar");
        Add(FilesText.FileKindGzipArchive, "FolderZip", "gz");
        Add(FilesText.FileKindGzippedTarArchive, "FolderZip", "tgz");
        Add(FilesText.FileKindBzip2Archive, "FolderZip", "bz2");
        Add(FilesText.FileKindXzArchive, "FolderZip", "xz");
        Add(FilesText.FileKindSevenZipArchive, "FolderZip", "7z");
        Add(FilesText.FileKindRarArchive, "FolderZip", "rar");
        Add(FilesText.FileKindJavaArchive, "FolderZip", "jar");
        Add(FilesText.FileKindDiskImage, "Box", "dmg", "iso", "img", "vhd", "vmdk");

        // Audio and video.
        Add(FilesText.FileKindMp3Audio, "MusicNote1", "mp3");
        Add(FilesText.FileKindWavAudio, "MusicNote1", "wav");
        Add(FilesText.FileKindFlacAudio, "MusicNote1", "flac");
        Add(FilesText.FileKindAacAudio, "MusicNote1", "aac", "m4a");
        Add(FilesText.FileKindOggAudio, "MusicNote1", "ogg", "opus");
        Add(FilesText.FileKindAiffAudio, "MusicNote1", "aiff");
        Add(FilesText.FileKindMpeg4Movie, "Video", "mp4", "m4v");
        Add(FilesText.FileKindQuickTimeMovie, "Video", "mov");
        Add(FilesText.FileKindMatroskaVideo, "Video", "mkv");
        Add(FilesText.FileKindAviVideo, "Video", "avi");
        Add(FilesText.FileKindWebMVideo, "Video", "webm");
        Add(FilesText.FileKindWindowsMediaVideo, "Video", "wmv");

        // Fonts.
        Add(FilesText.FileKindTrueTypeFont, "TextFont", "ttf");
        Add(FilesText.FileKindOpenTypeFont, "TextFont", "otf");
        Add(FilesText.FileKindWebFont, "TextFont", "woff", "woff2", "eot");

        // Compiled code. A library is a library whatever system built it.
        Add(FilesText.FileKindDynamicLibrary, DocumentSymbol, "dylib", "so", "dll");
        Add(FilesText.FileKindStaticLibrary, DocumentSymbol, "a", "lib");
        Add(FilesText.FileKindObjectFile, DocumentSymbol, "o", "obj");
        Add(FilesText.FileKindExecutable, DocumentSymbol, "exe");
        Add(FilesText.FileKindWebAssemblyModule, DocumentSymbol, "wasm");
        Add(FilesText.FileKindBinaryData, DocumentSymbol, "bin", "dat");

        // Databases.
        Add(FilesText.FileKindSQLiteDatabase, "Database", "sqlite", "sqlite3", "db");
        Add(FilesText.FileKindGitPack, "Database", "pack", "idx");

        // Office documents.
        Add(FilesText.FileKindWordDocument, "DocumentBulletList", "doc", "docx");
        Add(FilesText.FileKindExcelSpreadsheet, "DocumentBulletList", "xls", "xlsx");
        Add(FilesText.FileKindPowerPointPresentation, "DocumentBulletList", "ppt", "pptx");
        Add(FilesText.FileKindOpenDocumentText, "DocumentBulletList", "odt");
        Add(FilesText.FileKindOpenDocumentSpreadsheet, "DocumentBulletList", "ods");
        return table;
    }
}
