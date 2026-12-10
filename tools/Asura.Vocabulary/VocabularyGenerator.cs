using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Asura.Core.Vocabulary;

namespace Asura.Vocabulary;

/// <summary>One message in a vocabulary file.</summary>
internal sealed record VocabularyEntry(string Key, string Value, int Line);

/// <summary>A generated source file and its exact content.</summary>
internal sealed record GeneratedFile(string FileName, string Content);

/// <summary>The generated files, or the reasons they could not be generated.</summary>
internal sealed record VocabularyResult(IReadOnlyList<GeneratedFile> Files, IReadOnlyList<string> Errors);

/// <summary>
/// Reads the vocabulary files in <c>src/Asura.Core/Vocabulary</c> and writes
/// one typed class per neutral (English) file. The architecture tests compile
/// this file too, so the check and the tool cannot disagree.
/// </summary>
internal static class VocabularyGenerator
{
    public const string RelativeDirectory = "src/Asura.Core/Vocabulary";

    public const string RegenerateCommand = "./.dotnet/dotnet run --project tools/Asura.Vocabulary";

    private const string GeneratedSuffix = "Text.g.cs";

    /// <summary>The generated field every member reads through; a key may not take its name.</summary>
    private const string CatalogField = "Catalog";

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
        "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    };

    /// <summary>An ASCII identifier such as <c>StashTitle</c>.</summary>
    private static bool IsPascalCase(string name) =>
        name.Length > 0 && char.IsAsciiLetterUpper(name[0]) && name.All(char.IsAsciiLetterOrDigit);

    /// <summary>An ASCII identifier such as <c>count</c> or <c>fileName</c>.</summary>
    private static bool IsCamelCase(string name) =>
        name.Length > 0 && char.IsAsciiLetterLower(name[0]) && name.All(char.IsAsciiLetterOrDigit);

    /// <summary>
    /// Validates every vocabulary file in <paramref name="directory"/>,
    /// neutral and translated, and generates the classes for the neutral ones.
    /// </summary>
    public static VocabularyResult Generate(string directory)
    {
        var errors = new List<string>();
        var files = new List<GeneratedFile>();
        var neutral = new Dictionary<string, Dictionary<string, MessagePattern>>(StringComparer.Ordinal);
        var resources = Directory.EnumerateFiles(directory, "*.resx", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Order(StringComparer.Ordinal)
            .ToArray();

        foreach (var fileName in resources.Where(name => CultureOf(name) is null))
        {
            var area = Path.GetFileNameWithoutExtension(fileName);
            if (!IsPascalCase(area))
            {
                errors.Add($"{fileName}: the file name must be a PascalCase identifier, such as Git.resx.");
                continue;
            }

            var patterns = new Dictionary<string, MessagePattern>(StringComparer.Ordinal);
            var className = area + "Text";
            foreach (var entry in ReadEntries(Path.Combine(directory, fileName), errors))
            {
                var where = $"{fileName}:{entry.Line}: {entry.Key}";
                if (!IsPascalCase(entry.Key))
                {
                    errors.Add($"{where}: the key must be a PascalCase identifier, such as StashTitle.");
                    continue;
                }

                if (string.Equals(entry.Key, CatalogField, StringComparison.Ordinal)
                    || string.Equals(entry.Key, className, StringComparison.Ordinal))
                {
                    errors.Add($"{where}: the key is reserved for the generated class; choose another.");
                    continue;
                }

                if (patterns.ContainsKey(entry.Key))
                {
                    errors.Add($"{where}: the key appears more than once.");
                    continue;
                }

                var pattern = TryParse(entry, where, errors);
                if (pattern is null)
                {
                    continue;
                }

                foreach (var placeholder in pattern.Placeholders)
                {
                    if (!IsCamelCase(placeholder.Name) || Keywords.Contains(placeholder.Name))
                    {
                        errors.Add($"{where}: the placeholder '{placeholder.Name}' must be a camelCase identifier that is not a C# keyword, such as count or name.");
                    }
                }

                patterns.Add(entry.Key, pattern);
            }

            neutral.Add(area, patterns);
            files.Add(new GeneratedFile(className + ".g.cs", Render(area, fileName, patterns)));
        }

        foreach (var fileName in resources.Where(name => CultureOf(name) is not null))
        {
            ValidateTranslation(directory, fileName, neutral, errors);
        }

        return new VocabularyResult(errors.Count == 0 ? files : [], errors);
    }

    /// <summary>The generated files on disk that differ from <paramref name="files"/>, are missing, or have no vocabulary file.</summary>
    public static IReadOnlyList<string> Compare(string directory, IReadOnlyList<GeneratedFile> files)
    {
        var differences = new List<string>();
        foreach (var file in files)
        {
            var path = Path.Combine(directory, file.FileName);
            if (!File.Exists(path))
            {
                differences.Add($"{file.FileName}: missing");
            }
            else if (!string.Equals(File.ReadAllText(path), file.Content, StringComparison.Ordinal))
            {
                differences.Add($"{file.FileName}: stale");
            }
        }

        differences.AddRange(Orphans(directory, files).Select(name => $"{name}: orphaned, its vocabulary file is gone"));
        return differences;
    }

    /// <summary>Writes the files that changed and deletes orphaned ones; returns what it did.</summary>
    public static IReadOnlyList<string> Write(string directory, IReadOnlyList<GeneratedFile> files)
    {
        var changes = new List<string>();
        foreach (var file in files)
        {
            var path = Path.Combine(directory, file.FileName);
            if (File.Exists(path) && string.Equals(File.ReadAllText(path), file.Content, StringComparison.Ordinal))
            {
                continue;
            }

            File.WriteAllText(path, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            changes.Add($"Wrote {file.FileName}");
        }

        foreach (var orphan in Orphans(directory, files))
        {
            File.Delete(Path.Combine(directory, orphan));
            changes.Add($"Deleted {orphan}");
        }

        return changes;
    }

    /// <summary>The string entries of a .resx file, in file order, adding a reason to <paramref name="errors"/> for each it rejects.</summary>
    public static IReadOnlyList<VocabularyEntry> ReadEntries(string path, List<string> errors)
    {
        var fileName = Path.GetFileName(path);
        XDocument document;
        try
        {
            document = XDocument.Load(path, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            errors.Add($"{fileName}: not valid XML: {exception.Message}");
            return [];
        }

        var entries = new List<VocabularyEntry>();
        foreach (var data in document.Root?.Elements("data") ?? [])
        {
            var line = ((IXmlLineInfo)data).LineNumber;
            var key = (string?)data.Attribute("name");
            if (string.IsNullOrEmpty(key))
            {
                errors.Add($"{fileName}:{line}: a <data> element has no name.");
                continue;
            }

            if (data.Attribute("type") is not null || data.Attribute("mimetype") is not null)
            {
                errors.Add($"{fileName}:{line}: {key}: only plain text messages are allowed.");
                continue;
            }

            var value = data.Element("value")?.Value;
            if (value is null)
            {
                errors.Add($"{fileName}:{line}: {key}: the entry has no <value>.");
                continue;
            }

            entries.Add(new VocabularyEntry(key, value, line));
        }

        return entries;
    }

    /// <summary>The culture of a translated file such as <c>Git.ru.resx</c>, or null for a neutral file.</summary>
    public static string? CultureOf(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var dot = stem.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? null : stem[(dot + 1)..];
    }

    private static void ValidateTranslation(
        string directory,
        string fileName,
        Dictionary<string, Dictionary<string, MessagePattern>> neutral,
        List<string> errors)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var area = stem[..stem.IndexOf('.', StringComparison.Ordinal)];
        var culture = CultureOf(fileName)!;
        if (!neutral.TryGetValue(area, out var english))
        {
            errors.Add($"{fileName}: there is no {area}.resx for it to translate.");
            return;
        }

        if (!IsKnownCulture(culture))
        {
            errors.Add($"{fileName}: '{culture}' is not a culture name, such as ru or pt-BR.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in ReadEntries(Path.Combine(directory, fileName), errors))
        {
            var where = $"{fileName}:{entry.Line}: {entry.Key}";
            if (!seen.Add(entry.Key))
            {
                errors.Add($"{where}: the key appears more than once.");
                continue;
            }

            if (!english.TryGetValue(entry.Key, out var source))
            {
                errors.Add($"{where}: {area}.resx has no such key.");
                continue;
            }

            var pattern = TryParse(entry, where, errors);
            if (pattern is null)
            {
                continue;
            }

            foreach (var placeholder in pattern.Placeholders)
            {
                var match = source.Placeholders.FirstOrDefault(candidate =>
                    string.Equals(candidate.Name, placeholder.Name, StringComparison.Ordinal));
                if (match is null)
                {
                    errors.Add($"{where}: the English message has no placeholder '{placeholder.Name}'.");
                }
                else if (match.TakesNumber != placeholder.TakesNumber)
                {
                    errors.Add($"{where}: the placeholder '{placeholder.Name}' takes {(match.TakesNumber ? "a number" : "text")} in English.");
                }
            }
        }
    }

    private static bool IsKnownCulture(string name)
    {
        try
        {
            return !string.IsNullOrEmpty(CultureInfo.GetCultureInfo(name, predefinedOnly: true).Name);
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static MessagePattern? TryParse(VocabularyEntry entry, string where, List<string> errors)
    {
        try
        {
            return MessagePattern.Parse(entry.Value);
        }
        catch (MessageFormatException exception)
        {
            errors.Add($"{where}: {exception.Message}");
            return null;
        }
    }

    private static IEnumerable<string> Orphans(string directory, IReadOnlyList<GeneratedFile> files)
    {
        var expected = files.Select(file => file.FileName).ToHashSet(StringComparer.Ordinal);
        return Directory.EnumerateFiles(directory, "*" + GeneratedSuffix, SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Where(name => !expected.Contains(name))
            .Order(StringComparer.Ordinal);
    }

    private static string Render(string area, string fileName, Dictionary<string, MessagePattern> patterns)
    {
        var className = area + "Text";
        var builder = new StringBuilder();
        Line(builder, "// <auto-generated/>");
        Line(builder, $"// Generated from {fileName} by tools/Asura.Vocabulary. Do not edit; after changing");
        Line(builder, $"// {fileName}, run: {RegenerateCommand}");
        Line(builder, "#nullable enable");
        Line(builder, string.Empty);
        Line(builder, "namespace Asura.Core.Vocabulary;");
        Line(builder, string.Empty);
        Line(builder, $"/// <summary>The messages in <c>{fileName}</c>.</summary>");
        Line(builder, $"public static partial class {className}");
        Line(builder, "{");
        Line(builder, $"    private static readonly MessageCatalog {CatalogField} = new(\"Asura.Core.Vocabulary.{area}\", typeof({className}).Assembly);");
        foreach (var (key, pattern) in patterns.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            Line(builder, string.Empty);
            Summary(builder, pattern.Source);
            if (pattern.Placeholders.Count == 0)
            {
                Line(builder, $"    public static string {key} => {CatalogField}.Get(nameof({key}));");
                continue;
            }

            var parameters = string.Join(", ", pattern.Placeholders.Select(placeholder =>
                $"{(placeholder.TakesNumber ? "long" : "string")} {placeholder.Name}"));
            var arguments = string.Join(", ", pattern.Placeholders.Select(placeholder => $"MessageArgument.Of({placeholder.Name})"));
            Line(builder, $"    public static string {key}({parameters}) => {CatalogField}.Format(nameof({key}), {arguments});");
        }

        Line(builder, "}");
        return builder.ToString();
    }

    private static void Summary(StringBuilder builder, string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        if (lines.Length == 1)
        {
            Line(builder, $"    /// <summary>{Escape(text)}</summary>");
            return;
        }

        Line(builder, "    /// <summary>");
        foreach (var line in lines)
        {
            Line(builder, line.Length == 0 ? "    /// <br/>" : $"    /// {Escape(line)}<br/>");
        }

        Line(builder, "    /// </summary>");
    }

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);

    private static void Line(StringBuilder builder, string text) => builder.Append(text).Append('\n');
}
