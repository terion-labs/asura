using System.Xml.Linq;

namespace Asura.Testing;

internal sealed class ApplicationViewCatalog
{
    // Root-only tests do not need to parse XAML. The two source indexes
    // are shared read-only snapshots for the lifetime of the test process.
    private static readonly ApplicationViewCatalog Shared = new();
    private readonly Lazy<ApplicationViewDocument[]> _views;
    private readonly Lazy<(string Path, string Source)[]> _sources;

    private ApplicationViewCatalog()
    {
        RepositoryRoot = FindRepositoryRoot();
        var viewsRoot = Path.Combine(
            RepositoryRoot,
            "src",
            "Asura.App",
            "Views");
        _views = new(() =>
        {
            var documents = Directory
                .EnumerateFiles(viewsRoot, "*.axaml", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(path => new ApplicationViewDocument(
                    path,
                    XamlVocabulary.Load(path, LoadOptions.SetLineInfo)))
                .ToArray();
            Assert.NotEmpty(documents);
            return documents;
        });
        _sources = new(() => [.. Directory
            .EnumerateFiles(viewsRoot, "*.cs", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => (Path: path, Source: File.ReadAllText(path)))]);
    }

    public string RepositoryRoot { get; }

    public static ApplicationViewCatalog Load() => Shared;

    public OwnedApplicationViewElement FindUniqueNamedElement(string name)
    {
        var matches = _views.Value
            .SelectMany(document => Elements(document)
                .Where(element => string.Equals(
                    AttributeValue(element, "Name"),
                    name,
                    StringComparison.Ordinal))
                .Select(element => new OwnedApplicationViewElement(
                    document,
                    element)))
            .ToArray();

        Assert.True(
            matches.Length == 1,
            DescribeMatchCount(
                $"named element '{name}'",
                matches.Select(match => match.Owner.Path)));
        return matches[0];
    }

    public ApplicationViewDocument FindUniqueOwnerDocument(
        string description,
        Func<XElement, bool> predicate)
    {
        var matches = _views.Value
            .Where(document => Elements(document).Any(predicate))
            .ToArray();

        Assert.True(
            matches.Length == 1,
            DescribeMatchCount(
                description,
                matches.Select(match => match.Path)));
        return matches[0];
    }

    public string FindUniqueCodeBehindSourceContaining(string text)
    {
        var matches = _sources.Value
            .Where(document => document.Source.Contains(
                text,
                StringComparison.Ordinal))
            .ToArray();

        Assert.True(
            matches.Length == 1,
            DescribeMatchCount(
                $"code-behind text '{text}'",
                matches.Select(match => match.Path)));
        return matches[0].Source;
    }

    public string FindPartialClassSources(string typeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
        var filePrefix = $"{typeName}.";
        var declaration = $"partial class {typeName}";
        var matches = _sources.Value
            .Where(document =>
                Path.GetFileName(document.Path).StartsWith(
                    filePrefix,
                    StringComparison.Ordinal)
                && document.Source.Contains(
                    declaration,
                    StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(matches);
        return string.Join(
            Environment.NewLine,
            matches.Select(document =>
                $"// {Path.GetRelativePath(RepositoryRoot, document.Path)}"
                + Environment.NewLine
                + document.Source));
    }

    private static IEnumerable<XElement> Elements(
        ApplicationViewDocument document) =>
        document.Document.Root?.DescendantsAndSelf() ?? [];

    private static string? AttributeValue(XElement element, string name) =>
        element.Attributes()
            .FirstOrDefault(attribute => string.Equals(attribute.Name.LocalName, name, StringComparison.Ordinal))
            ?.Value;

    private string DescribeMatchCount(
        string description,
        IEnumerable<string> paths)
    {
        var relativePaths = paths
            .Select(path => Path.GetRelativePath(RepositoryRoot, path))
            .ToArray();
        return $"Expected exactly one application view to own {description}, "
            + $"but found {relativePaths.Length}: "
            + string.Join(", ", relativePaths);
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

        throw new DirectoryNotFoundException(
            "Could not locate the Asura repository root.");
    }
}

internal sealed record ApplicationViewDocument(
    string Path,
    XDocument Document);

internal sealed record OwnedApplicationViewElement(
    ApplicationViewDocument Owner,
    XElement Element);
