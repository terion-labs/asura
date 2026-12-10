using System.Collections.Concurrent;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Asura.Testing;

/// <summary>
/// Reads a view's XAML with every vocabulary reference replaced by its English
/// text, so a contract test keeps reading <c>Content="Follow System"</c> where
/// the source now says <c>Content="{x:Static v:SettingsText.AccentFollowSystem}"</c>.
/// The text comes from the neutral <c>.resx</c> files in
/// <c>src/Asura.Core/Vocabulary</c>. A test that checks the reference itself
/// reads the file directly instead.
/// </summary>
internal static partial class XamlVocabulary
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Areas =
        new(StringComparer.Ordinal);

    private static readonly Lazy<string> VocabularyDirectory = new(FindVocabularyDirectory);

    public static XDocument Load(string path, LoadOptions options = LoadOptions.None) =>
        XDocument.Parse(ReadAllText(path), options);

    public static string ReadAllText(string path) => Resolve(File.ReadAllText(path));

    public static string Resolve(string xaml)
    {
        ArgumentNullException.ThrowIfNull(xaml);
        return Reference().Replace(xaml, match =>
        {
            var area = match.Groups["area"].Value;
            var key = match.Groups["key"].Value;
            var messages = Areas.GetOrAdd(area, ReadArea);
            return messages.TryGetValue(key, out var text)
                ? EscapeAttribute(Unquote(text))
                : throw new InvalidOperationException($"{area}.resx has no entry named {key}.");
        });
    }

    private static IReadOnlyDictionary<string, string> ReadArea(string area)
    {
        var document = XDocument.Load(Path.Combine(VocabularyDirectory.Value, $"{area}.resx"));
        return document.Root!.Elements("data").ToDictionary(
            data => data.Attribute("name")!.Value,
            data => data.Element("value")?.Value ?? string.Empty,
            StringComparer.Ordinal);
    }

    // A message without placeholders is its own text, except for ICU quoting:
    // '' is one apostrophe and '{' or '}' in quotes is a literal brace.
    private static string Unquote(string message)
    {
        if (!message.Contains('\'', StringComparison.Ordinal))
        {
            return message;
        }

        var text = new StringBuilder(message.Length);
        var quoted = false;
        for (var index = 0; index < message.Length; index++)
        {
            var current = message[index];
            var next = index + 1 < message.Length ? message[index + 1] : '\0';
            if (current != '\'')
            {
                text.Append(current);
            }
            else if (next == '\'')
            {
                text.Append('\'');
                index++;
            }
            else if (quoted)
            {
                quoted = false;
            }
            else if (next is '{' or '}')
            {
                quoted = true;
            }
            else
            {
                text.Append('\'');
            }
        }

        return text.ToString();
    }

    private static string EscapeAttribute(string text) =>
        SecurityElement.Escape(text)
            .Replace("&apos;", "'", StringComparison.Ordinal)
            .Replace("\n", "&#10;", StringComparison.Ordinal);

    private static string FindVocabularyDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Asura.slnx")))
            {
                return Path.Combine(directory.FullName, "src", "Asura.Core", "Vocabulary");
            }
        }

        throw new InvalidOperationException("Could not locate the Asura repository root.");
    }

    [GeneratedRegex(@"\{x:Static\s+v:(?<area>\w+)Text\.(?<key>\w+)\}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Reference();
}
