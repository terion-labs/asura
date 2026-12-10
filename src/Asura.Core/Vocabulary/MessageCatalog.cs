using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Resources;

namespace Asura.Core.Vocabulary;

/// <summary>
/// The messages of one vocabulary file, read through
/// <see cref="ResourceManager"/> in <see cref="CultureInfo.CurrentUICulture"/>.
/// The generated <c>…Text</c> classes are the only intended callers.
///
/// English is the neutral resource and the fallback: a message missing from a
/// translation, or one that does not parse or uses a placeholder the English
/// message does not have, is shown in English. A key missing from English is
/// a programming error and throws. Each key is parsed once per UI culture;
/// the culture is fixed for the life of the process, so in practice once.
/// </summary>
public sealed class MessageCatalog
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private readonly ResourceManager _resources;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public MessageCatalog(string baseName, Assembly assembly)
    {
        ArgumentException.ThrowIfNullOrEmpty(baseName);
        ArgumentNullException.ThrowIfNull(assembly);
        BaseName = baseName;
        _resources = new ResourceManager(baseName, assembly);
    }

    public string BaseName { get; }

    /// <summary>A message that takes no arguments.</summary>
    public string Get(string key)
    {
        var entry = Resolve(key);
        return entry.Text ?? throw new InvalidOperationException(
            $"The message '{key}' in {BaseName} takes {entry.ArgumentCount} arguments; use Format.");
    }

    /// <summary>A message with arguments in the order the English message first uses them.</summary>
    public string Format(string key, params ReadOnlySpan<MessageArgument> arguments)
    {
        var entry = Resolve(key);
        if (arguments.Length != entry.ArgumentCount)
        {
            throw new ArgumentException(
                $"The message '{key}' in {BaseName} takes {entry.ArgumentCount} arguments; {arguments.Length} were given.",
                nameof(arguments));
        }

        return MessageFormatter.Format(entry.Pattern, entry.Slots, arguments, entry.Plural, entry.Pseudo);
    }

    private Entry Resolve(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var culture = CultureInfo.CurrentUICulture;
        if (_entries.TryGetValue(key, out var entry) && entry.IsFor(culture))
        {
            return entry;
        }

        entry = Create(key, culture);
        _entries[key] = entry;
        return entry;
    }

    private Entry Create(string key, CultureInfo culture)
    {
        var englishSource = _resources.GetString(key, CultureInfo.InvariantCulture)
            ?? throw new InvalidOperationException($"{BaseName} has no message '{key}'.");
        MessagePattern english;
        try
        {
            english = MessagePattern.Parse(englishSource);
        }
        catch (MessageFormatException exception)
        {
            throw new InvalidOperationException($"The message '{key}' in {BaseName} is malformed: {exception.Message}", exception);
        }

        var pseudo = PseudoLocalization.IsPseudo(culture);
        var englishSlots = Enumerable.Range(0, english.Placeholders.Count).ToArray();
        if (!pseudo)
        {
            var localizedSource = _resources.GetString(key, culture);
            if (localizedSource is not null
                && !string.Equals(localizedSource, englishSource, StringComparison.Ordinal)
                && TryTranslation(localizedSource, english) is { } translation)
            {
                return new Entry(culture, translation.Pattern, translation.Slots, english.Placeholders.Count, PluralRules.For(culture), pseudo: false);
            }
        }

        return new Entry(culture, english, englishSlots, english.Placeholders.Count, PluralRules.For(English), pseudo);
    }

    /// <summary>A translation, or null when it should not be shown; the architecture tests report why.</summary>
    private static (MessagePattern Pattern, int[] Slots)? TryTranslation(string source, MessagePattern english)
    {
        MessagePattern pattern;
        try
        {
            pattern = MessagePattern.Parse(source);
        }
        catch (MessageFormatException)
        {
            return null;
        }

        var slots = new int[pattern.Placeholders.Count];
        for (var index = 0; index < slots.Length; index++)
        {
            var placeholder = pattern.Placeholders[index];
            var slot = -1;
            for (var candidate = 0; candidate < english.Placeholders.Count; candidate++)
            {
                var englishPlaceholder = english.Placeholders[candidate];
                if (string.Equals(englishPlaceholder.Name, placeholder.Name, StringComparison.Ordinal)
                    && englishPlaceholder.TakesNumber == placeholder.TakesNumber)
                {
                    slot = candidate;
                    break;
                }
            }

            if (slot < 0)
            {
                return null;
            }

            slots[index] = slot;
        }

        return (pattern, slots);
    }

    private sealed class Entry
    {
        private readonly CultureInfo _culture;

        public Entry(CultureInfo culture, MessagePattern pattern, int[] slots, int argumentCount, Func<long, PluralCategory> plural, bool pseudo)
        {
            _culture = culture;
            Pattern = pattern;
            Slots = slots;
            ArgumentCount = argumentCount;
            Plural = plural;
            Pseudo = pseudo;
            Text = argumentCount == 0 ? MessageFormatter.Format(pattern, slots, [], plural, pseudo) : null;
        }

        public MessagePattern Pattern { get; }

        public int[] Slots { get; }

        /// <summary>The number of arguments the English message takes.</summary>
        public int ArgumentCount { get; }

        public Func<long, PluralCategory> Plural { get; }

        public bool Pseudo { get; }

        /// <summary>The finished text of a message without arguments.</summary>
        public string? Text { get; }

        public bool IsFor(CultureInfo culture) =>
            ReferenceEquals(culture, _culture) || string.Equals(culture.Name, _culture.Name, StringComparison.Ordinal);
    }
}
