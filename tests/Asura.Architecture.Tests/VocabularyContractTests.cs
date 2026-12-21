using System.Globalization;
using System.Xml.Linq;
using Asura.Application.Localization;
using Asura.Core.Vocabulary;
using Asura.Vocabulary;

namespace Asura.Architecture.Tests;

public sealed class VocabularyContractTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly string VocabularyDirectory = Path.Combine(RepositoryRoot, VocabularyGenerator.RelativeDirectory);

    [Fact]
    public void Generated_vocabulary_classes_match_their_vocabulary_files()
    {
        var result = VocabularyGenerator.Generate(VocabularyDirectory);
        Assert.True(result.Errors.Count == 0, string.Join('\n', result.Errors));

        var differences = VocabularyGenerator.Compare(VocabularyDirectory, result.Files);
        Assert.True(
            differences.Count == 0,
            $"The generated vocabulary classes are out of date ({string.Join("; ", differences)}). "
            + $"Regenerate them with: {VocabularyGenerator.RegenerateCommand}");
    }

    [Fact]
    public void Every_vocabulary_message_parses_and_translations_follow_the_english_file()
    {
        var files = Directory.EnumerateFiles(VocabularyDirectory, "*.resx").ToArray();
        Assert.Contains(files, path => string.Equals(Path.GetFileName(path), "Common.resx", StringComparison.Ordinal));

        var errors = new List<string>();
        foreach (var path in files)
        {
            foreach (var entry in VocabularyGenerator.ReadEntries(path, errors))
            {
                try
                {
                    MessagePattern.Parse(entry.Value);
                }
                catch (MessageFormatException exception)
                {
                    errors.Add($"{Path.GetFileName(path)}:{entry.Line}: {entry.Key}: {exception.Message}");
                }
            }
        }

        // Keys, placeholder names, and translations against English.
        errors.AddRange(VocabularyGenerator.Generate(VocabularyDirectory).Errors);
        Assert.True(errors.Count == 0, string.Join('\n', errors.Distinct(StringComparer.Ordinal)));
    }

    [Fact]
    public void Every_shipped_language_has_an_explicit_cldr_plural_rule()
    {
        foreach (var language in LocaleResolution.ShippedLanguages(productionBuild: true))
        {
            var culture = CultureInfo.GetCultureInfo(language);
            Assert.True(
                PluralRules.HasRule(culture),
                $"Shipped language '{language}' has no CLDR plural rule registered in PluralRules.");
        }
    }

    [Fact]
    public void Every_shipped_language_is_declared_to_macos_and_to_linux_desktops()
    {
        var shipped = LocaleResolution.ShippedLanguages(productionBuild: true);

        // macOS lists these under Language & Region and draws its own panels in the one in use.
        var infoPlist = XDocument.Load(Path.Combine(RepositoryRoot, "tools", "Asura.Packaging", "MacOS", "Info.plist.template"));
        var localizations = infoPlist.Descendants("key")
            .Single(key => string.Equals(key.Value, "CFBundleLocalizations", StringComparison.Ordinal))
            .ElementsAfterSelf()
            .First()
            .Elements("string")
            .Select(element => element.Value);
        Assert.Equal(shipped.Order(StringComparer.Ordinal), localizations.Order(StringComparer.Ordinal));

        // A desktop entry and AppStream name a language as gettext does. European
        // Portuguese is plain "pt" there, as it is the one every other region falls back to.
        var desktopEntry = File.ReadAllLines(Path.Combine(RepositoryRoot, "assets", "linux", "sh.asura.Asura.desktop"));
        var metainfo = XDocument.Load(Path.Combine(RepositoryRoot, "assets", "linux", "sh.asura.Asura.metainfo.xml"));
        var summaries = metainfo.Root!.Elements("summary")
            .Select(summary => summary.Attribute(XNamespace.Xml + "lang")?.Value)
            .ToArray();
        foreach (var language in shipped.Where(language => !string.Equals(language, "en", StringComparison.Ordinal)))
        {
            var locale = language switch
            {
                "pt-PT" => "pt",
                "zh-Hans" => "zh_CN",
                "zh-Hant" => "zh_TW",
                _ => language.Replace('-', '_'),
            };
            Assert.Contains(desktopEntry, line => line.StartsWith($"GenericName[{locale}]=", StringComparison.Ordinal));
            Assert.Contains(desktopEntry, line => line.StartsWith($"Comment[{locale}]=", StringComparison.Ordinal));
            Assert.Contains(locale, summaries, StringComparer.Ordinal);
        }
    }

    [Fact]
    public void A_translation_may_use_only_the_keys_and_placeholders_english_has()
    {
        using var directory = new TemporaryVocabulary();
        directory.Write("Common.resx", ("Files", "{count, plural, one {# file in {folder}} other {# files in {folder}}}"), ("Title", "Files"));
        directory.Write(
            "Common.de.resx",
            ("Files", "{folder}: {count, plural, other {# Dateien}}"),
            ("Title", "Dateien {user}"),
            ("Missing", "Fehlt"));
        directory.Write("Common.fr.resx", ("Files", "{count} fichiers"), ("Title", "Fichiers {"));
        directory.Write("Other.uk.resx", ("Title", "Файли"));

        var errors = VocabularyGenerator.Generate(directory.Path).Errors;

        Assert.Equal(5, errors.Count);
        Assert.Contains(errors, error => error.StartsWith("Common.de.resx:", StringComparison.Ordinal) && error.Contains("Title: the English message has no placeholder 'user'", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Common.de.resx:", StringComparison.Ordinal) && error.Contains("Missing: Common.resx has no such key", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Common.fr.resx:", StringComparison.Ordinal) && error.Contains("Files: the placeholder 'count' takes a number in English", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Common.fr.resx:", StringComparison.Ordinal) && error.Contains("Title: Expected a placeholder name", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Other.uk.resx: there is no Other.resx", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("stashTitle", "Stash", "the key must be a PascalCase identifier")]
    [InlineData("Stash_Title", "Stash", "the key must be a PascalCase identifier")]
    [InlineData("Catalog", "Catalog", "the key is reserved")]
    [InlineData("CommonText", "Common", "the key is reserved")]
    [InlineData("RowCount", "{Count, number}", "the placeholder 'Count' must be a camelCase identifier")]
    [InlineData("RowCount", "{event}", "the placeholder 'event' must be a camelCase identifier that is not a C# keyword")]
    [InlineData("RowCount", "{count} {count, number}", "is used as a number here and as plain text earlier")]
    [InlineData("RowCount", "{count, plural, one {# row}}", "needs an 'other' branch")]
    public void The_generator_names_the_file_and_key_of_an_invalid_entry(string key, string value, string reason)
    {
        using var directory = new TemporaryVocabulary();
        directory.Write("Common.resx", ("Fine", "Fine"), (key, value));

        var result = VocabularyGenerator.Generate(directory.Path);

        var error = Assert.Single(result.Errors);
        Assert.StartsWith($"Common.resx:", error, StringComparison.Ordinal);
        Assert.Contains($": {key}: ", error, StringComparison.Ordinal);
        Assert.Contains(reason, error, StringComparison.Ordinal);
        Assert.Empty(result.Files);
    }

    [Fact]
    public void The_generator_rejects_duplicate_keys()
    {
        using var directory = new TemporaryVocabulary();
        directory.Write("Common.resx", ("Cancel", "Cancel"), ("Cancel", "Dismiss"));

        var error = Assert.Single(VocabularyGenerator.Generate(directory.Path).Errors);

        Assert.Contains("Cancel: the key appears more than once", error, StringComparison.Ordinal);
    }

    [Fact]
    public void The_generator_writes_typed_members_sorted_by_key_and_reports_stale_missing_and_orphaned_files()
    {
        using var directory = new TemporaryVocabulary();
        directory.Write(
            "Git.resx",
            ("StashTitle", "Stash Changes"),
            ("RowCount", "{count, plural, =0 {No rows} one {# row} other {# rows}} in <{table}> & {kind, select, view {a view} other {a table}}"));

        var result = VocabularyGenerator.Generate(directory.Path);
        var file = Assert.Single(result.Files);
        Assert.Equal("GitText.g.cs", file.FileName);
        Assert.StartsWith("// <auto-generated/>\n", file.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", file.Content, StringComparison.Ordinal);
        Assert.Contains(
            "    /// <summary>{count, plural, =0 {No rows} one {# row} other {# rows}} in &lt;{table}&gt; &amp; {kind, select, view {a view} other {a table}}</summary>\n"
            + "    public static string RowCount(long count, string table, string kind) => Catalog.Format(nameof(RowCount), MessageArgument.Of(count), MessageArgument.Of(table), MessageArgument.Of(kind));\n",
            file.Content,
            StringComparison.Ordinal);
        Assert.Contains("    public static string StashTitle => Catalog.Get(nameof(StashTitle));\n", file.Content, StringComparison.Ordinal);
        Assert.True(
            file.Content.IndexOf("RowCount(", StringComparison.Ordinal) < file.Content.IndexOf("StashTitle =>", StringComparison.Ordinal),
            "Members are sorted by key.");
        Assert.Equal(file.Content, VocabularyGenerator.Generate(directory.Path).Files[0].Content);

        Assert.Equal(["GitText.g.cs: missing"], VocabularyGenerator.Compare(directory.Path, result.Files));
        File.WriteAllText(System.IO.Path.Combine(directory.Path, "GitText.g.cs"), "stale");
        File.WriteAllText(System.IO.Path.Combine(directory.Path, "FilesText.g.cs"), "orphan");
        Assert.Equal(
            ["GitText.g.cs: stale", "FilesText.g.cs: orphaned, its vocabulary file is gone"],
            VocabularyGenerator.Compare(directory.Path, result.Files));

        VocabularyGenerator.Write(directory.Path, result.Files);
        Assert.Empty(VocabularyGenerator.Compare(directory.Path, result.Files));
        Assert.False(File.Exists(System.IO.Path.Combine(directory.Path, "FilesText.g.cs")));
    }

    /// <summary>
    /// The tool compiles Core's parser from source: if it referenced Core, a
    /// stale generated file that breaks Core's build would also stop the tool
    /// that regenerates it.
    /// </summary>
    [Fact]
    public void The_vocabulary_tool_links_the_parser_instead_of_referencing_core()
    {
        var project = XDocument.Load(Path.Combine(RepositoryRoot, "tools/Asura.Vocabulary/Asura.Vocabulary.csproj"));

        Assert.Empty(project.Descendants("ProjectReference"));
        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Contains(
            project.Descendants("Compile"),
            element => string.Equals(
                (string?)element.Attribute("Include"),
                "../../src/Asura.Core/Vocabulary/MessagePattern.cs",
                StringComparison.Ordinal));
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Asura.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Unable to locate the Asura repository root.");
    }

    private sealed class TemporaryVocabulary : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("asura-vocabulary-").FullName;

        public void Write(string fileName, params (string Key, string Value)[] entries)
        {
            var root = new XElement(
                "root",
                entries.Select(entry => new XElement(
                    "data",
                    new XAttribute("name", entry.Key),
                    new XAttribute(XNamespace.Xml + "space", "preserve"),
                    new XElement("value", entry.Value))));
            new XDocument(root).Save(System.IO.Path.Combine(Path, fileName));
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
