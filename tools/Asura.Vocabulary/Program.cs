using Asura.Vocabulary;

var check = args switch
{
    [] => false,
    ["--check"] => true,
    _ => (bool?)null,
};
if (check is null)
{
    Console.Error.WriteLine("Usage: Asura.Vocabulary [--check]");
    Console.Error.WriteLine("Writes <Area>Text.g.cs beside every neutral .resx in " + VocabularyGenerator.RelativeDirectory + ".");
    return 2;
}

var root = FindRepositoryRoot(Directory.GetCurrentDirectory()) ?? FindRepositoryRoot(AppContext.BaseDirectory);
if (root is null)
{
    Console.Error.WriteLine("Run this from inside the Asura repository: Asura.slnx was not found.");
    return 2;
}

var directory = Path.Combine(root, VocabularyGenerator.RelativeDirectory);
var result = VocabularyGenerator.Generate(directory);
if (result.Errors.Count > 0)
{
    foreach (var error in result.Errors)
    {
        Console.Error.WriteLine(error);
    }

    Console.Error.WriteLine($"Vocabulary has {result.Errors.Count} errors; nothing was written.");
    return 1;
}

if (check.Value)
{
    var differences = VocabularyGenerator.Compare(directory, result.Files);
    if (differences.Count > 0)
    {
        foreach (var difference in differences)
        {
            Console.Error.WriteLine(difference);
        }

        Console.Error.WriteLine($"Generated vocabulary is out of date. Run: {VocabularyGenerator.RegenerateCommand}");
        return 1;
    }

    Console.WriteLine(UpToDate(result.Files));
    return 0;
}

foreach (var change in VocabularyGenerator.Write(directory, result.Files))
{
    Console.WriteLine(change);
}

Console.WriteLine(UpToDate(result.Files));
return 0;

static string UpToDate(IReadOnlyList<GeneratedFile> files) =>
    $"Generated vocabulary is up to date: {string.Join(", ", files.Select(file => file.FileName))}.";

static string? FindRepositoryRoot(string start)
{
    for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Asura.slnx")))
        {
            return directory.FullName;
        }
    }

    return null;
}
