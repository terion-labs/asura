// The one parser for vocabulary messages. tools/Asura.Vocabulary compiles this
// file as a linked source, so it depends on the base class library alone.
using System.Globalization;
using System.Text;

namespace Asura.Core.Vocabulary;

/// <summary>The six CLDR plural categories.</summary>
public enum PluralCategory
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other,
}

/// <summary>How a placeholder is written, which decides the generated argument type.</summary>
public enum PlaceholderKind
{
    /// <summary><c>{name}</c>: a string inserted as is.</summary>
    Text,

    /// <summary><c>{count, number}</c>: an integer with grouping.</summary>
    Number,

    /// <summary><c>{count, plural, …}</c>: an integer that picks a branch.</summary>
    Plural,

    /// <summary><c>{kind, select, …}</c>: a string that picks a branch.</summary>
    Select,
}

/// <summary>A named value a message takes, in order of first appearance.</summary>
public sealed record MessagePlaceholder(string Name, PlaceholderKind Kind)
{
    /// <summary>Plural and number placeholders take an integer; the others a string.</summary>
    public bool TakesNumber => Kind is PlaceholderKind.Number or PlaceholderKind.Plural;
}

/// <summary>One piece of a parsed message.</summary>
public abstract class MessagePart
{
    private protected MessagePart()
    {
    }
}

/// <summary>Text shown as written, with quoting already removed.</summary>
public sealed class LiteralPart(string text) : MessagePart
{
    public string Text { get; } = text;
}

/// <summary><c>{name}</c>. <see cref="Placeholder"/> indexes <see cref="MessagePattern.Placeholders"/>.</summary>
public sealed class TextArgumentPart(int placeholder) : MessagePart
{
    public int Placeholder { get; } = placeholder;
}

/// <summary><c>{count, number}</c>.</summary>
public sealed class NumberArgumentPart(int placeholder) : MessagePart
{
    public int Placeholder { get; } = placeholder;
}

/// <summary><c>#</c> inside a plural branch: the plural's count, formatted like a number.</summary>
public sealed class PluralCountPart(int placeholder) : MessagePart
{
    public int Placeholder { get; } = placeholder;
}

/// <summary><c>=N {…}</c> in a plural.</summary>
public sealed record PluralExactBranch(long Value, IReadOnlyList<MessagePart> Parts);

/// <summary><c>one {…}</c> in a plural.</summary>
public sealed record PluralCategoryBranch(PluralCategory Category, IReadOnlyList<MessagePart> Parts);

/// <summary><c>file {…}</c> in a select.</summary>
public sealed record SelectBranch(string Key, IReadOnlyList<MessagePart> Parts);

/// <summary><c>{count, plural, …}</c>. Exact matches win over categories; <see cref="Other"/> is the fallback.</summary>
public sealed class PluralPart(
    int placeholder,
    IReadOnlyList<PluralExactBranch> exact,
    IReadOnlyList<PluralCategoryBranch> categories,
    IReadOnlyList<MessagePart> other) : MessagePart
{
    public int Placeholder { get; } = placeholder;

    public IReadOnlyList<PluralExactBranch> Exact { get; } = exact;

    /// <summary>The category branches other than <c>other</c>.</summary>
    public IReadOnlyList<PluralCategoryBranch> Categories { get; } = categories;

    public IReadOnlyList<MessagePart> Other { get; } = other;
}

/// <summary><c>{kind, select, …}</c>. <see cref="Other"/> is the fallback.</summary>
public sealed class SelectPart(
    int placeholder,
    IReadOnlyList<SelectBranch> branches,
    IReadOnlyList<MessagePart> other) : MessagePart
{
    public int Placeholder { get; } = placeholder;

    /// <summary>The branches other than <c>other</c>.</summary>
    public IReadOnlyList<SelectBranch> Branches { get; } = branches;

    public IReadOnlyList<MessagePart> Other { get; } = other;
}

/// <summary>A message that does not follow the supported MessageFormat subset.</summary>
public sealed class MessageFormatException : FormatException
{
    public MessageFormatException()
    {
    }

    public MessageFormatException(string message)
        : base(message)
    {
        Reason = message;
    }

    public MessageFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
        Reason = message;
    }

    public MessageFormatException(string reason, int position)
        : base(string.Create(CultureInfo.InvariantCulture, $"{reason} (at character {position + 1})"))
    {
        Reason = reason;
        Position = position;
    }

    /// <summary>The zero-based index in the message where the problem is.</summary>
    public int Position { get; }

    /// <summary>The problem, without the position.</summary>
    public string Reason { get; } = string.Empty;
}

/// <summary>
/// A message in the ICU MessageFormat subset the vocabulary uses:
/// <c>{name}</c>, <c>{count, number}</c>,
/// <c>{count, plural, =0 {…} one {…} other {…}}</c> with <c>#</c> for the count,
/// <c>{kind, select, a {…} other {…}}</c>, nesting inside branches, and ICU
/// apostrophe quoting: <c>''</c> is an apostrophe, and an apostrophe directly
/// before <c>{</c> or <c>}</c> (or <c>#</c> directly inside a plural branch)
/// quotes text up to the next single apostrophe. Any other apostrophe is
/// plain text, so "didn't" needs no escaping.
/// </summary>
public sealed class MessagePattern
{
    private MessagePattern(string source, IReadOnlyList<MessagePart> parts, IReadOnlyList<MessagePlaceholder> placeholders)
    {
        Source = source;
        Parts = parts;
        Placeholders = placeholders;
    }

    public string Source { get; }

    public IReadOnlyList<MessagePart> Parts { get; }

    /// <summary>Every placeholder, outer before inner, in order of first appearance.</summary>
    public IReadOnlyList<MessagePlaceholder> Placeholders { get; }

    /// <exception cref="MessageFormatException">The message is malformed.</exception>
    public static MessagePattern Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var parser = new Parser(source);
        var parts = parser.ParseMessage(pluralPlaceholder: -1, branchStart: -1);
        return new MessagePattern(source, parts, [.. parser.Placeholders]);
    }

    private sealed class Parser(string source)
    {
        private int _position;

        public List<MessagePlaceholder> Placeholders { get; } = [];

        /// <summary>
        /// Parses text up to the end of the message, or up to the <c>}</c>
        /// that closes the branch opened at <paramref name="branchStart"/>,
        /// leaving that brace unconsumed.
        /// </summary>
        public MessagePart[] ParseMessage(int pluralPlaceholder, int branchStart)
        {
            var parts = new List<MessagePart>();
            var literal = new StringBuilder();
            while (_position < source.Length)
            {
                var current = source[_position];
                switch (current)
                {
                    case '\'':
                        ReadApostrophe(literal, pluralPlaceholder >= 0);
                        break;
                    case '{':
                        Flush(parts, literal);
                        parts.Add(ParsePlaceholder());
                        break;
                    case '}':
                        if (branchStart < 0)
                        {
                            throw new MessageFormatException(
                                "A '}' has no matching '{'. Write '}' between apostrophes to show a brace.",
                                _position);
                        }

                        Flush(parts, literal);
                        return [.. parts];
                    case '#' when pluralPlaceholder >= 0:
                        Flush(parts, literal);
                        parts.Add(new PluralCountPart(pluralPlaceholder));
                        _position++;
                        break;
                    default:
                        literal.Append(current);
                        _position++;
                        break;
                }
            }

            if (branchStart >= 0)
            {
                throw new MessageFormatException("The branch that starts here has no closing '}'.", branchStart);
            }

            Flush(parts, literal);
            return [.. parts];
        }

        private static void Flush(List<MessagePart> parts, StringBuilder literal)
        {
            if (literal.Length > 0)
            {
                parts.Add(new LiteralPart(literal.ToString()));
                literal.Clear();
            }
        }

        private void ReadApostrophe(StringBuilder literal, bool inPluralBranch)
        {
            var start = _position;
            var next = start + 1 < source.Length ? source[start + 1] : '\0';
            if (next == '\'')
            {
                literal.Append('\'');
                _position += 2;
                return;
            }

            if (next is not ('{' or '}') && !(next == '#' && inPluralBranch))
            {
                literal.Append('\'');
                _position++;
                return;
            }

            _position++;
            while (_position < source.Length)
            {
                var current = source[_position];
                if (current == '\'')
                {
                    if (_position + 1 < source.Length && source[_position + 1] == '\'')
                    {
                        literal.Append('\'');
                        _position += 2;
                        continue;
                    }

                    _position++;
                    return;
                }

                literal.Append(current);
                _position++;
            }

            throw new MessageFormatException("The quoted text that starts here has no closing apostrophe.", start);
        }

        private MessagePart ParsePlaceholder()
        {
            var open = _position;
            _position++;
            SkipWhiteSpace();
            var nameStart = _position;
            var name = ReadIdentifier()
                ?? throw new MessageFormatException(
                    "Expected a placeholder name after '{'. Write '{' between apostrophes to show a brace.",
                    nameStart);

            SkipWhiteSpace();
            if (TryRead('}'))
            {
                return new TextArgumentPart(Register(name, PlaceholderKind.Text, nameStart));
            }

            if (!TryRead(','))
            {
                throw new MessageFormatException($"Expected ',' or '}}' after the placeholder name '{name}'.", _position);
            }

            SkipWhiteSpace();
            var typeStart = _position;
            var type = ReadIdentifier();
            switch (type)
            {
                case "number":
                    {
                        var index = Register(name, PlaceholderKind.Number, nameStart);
                        SkipWhiteSpace();
                        if (!TryRead('}'))
                        {
                            throw new MessageFormatException(
                                $"Expected '}}' after '{{{name}, number'. Number styles are not supported.",
                                _position);
                        }

                        return new NumberArgumentPart(index);
                    }

                case "plural":
                    {
                        var index = Register(name, PlaceholderKind.Plural, nameStart);
                        ExpectBranchesComma(name, type);
                        return ParsePluralBranches(name, index, open);
                    }

                case "select":
                    {
                        var index = Register(name, PlaceholderKind.Select, nameStart);
                        ExpectBranchesComma(name, type);
                        return ParseSelectBranches(name, index, open);
                    }

                case null:
                    throw new MessageFormatException($"Expected a type after '{{{name},'. Use number, plural, or select.", typeStart);

                default:
                    throw new MessageFormatException(
                        $"The placeholder type '{type}' is not supported. Use number, plural, or select.",
                        typeStart);
            }
        }

        private void ExpectBranchesComma(string name, string type)
        {
            SkipWhiteSpace();
            if (!TryRead(','))
            {
                throw new MessageFormatException($"Expected ',' and branches after '{{{name}, {type}'.", _position);
            }
        }

        private PluralPart ParsePluralBranches(string name, int index, int open)
        {
            var exact = new List<PluralExactBranch>();
            var categories = new List<PluralCategoryBranch>();
            IReadOnlyList<MessagePart>? other = null;
            while (true)
            {
                SkipWhiteSpace();
                if (TryRead('}'))
                {
                    break;
                }

                if (_position >= source.Length)
                {
                    throw new MessageFormatException($"The placeholder '{name}' that starts here has no closing '}}'.", open);
                }

                var selectorStart = _position;
                if (TryRead('='))
                {
                    var value = ReadExactValue(selectorStart);
                    var parts = ParseBranch(index, $"={value.ToString(CultureInfo.InvariantCulture)}");
                    if (exact.Exists(branch => branch.Value == value))
                    {
                        throw new MessageFormatException($"The plural '{name}' has two '={value.ToString(CultureInfo.InvariantCulture)}' branches.", selectorStart);
                    }

                    exact.Add(new PluralExactBranch(value, parts));
                    continue;
                }

                var keyword = ReadIdentifier()
                    ?? throw new MessageFormatException($"Expected a plural branch such as 'one', 'other', or '=0' in '{name}'.", selectorStart);

                if (string.Equals(keyword, "offset", StringComparison.Ordinal))
                {
                    throw new MessageFormatException("Plural offsets are not supported.", selectorStart);
                }

                var category = ParseCategory(keyword)
                    ?? throw new MessageFormatException(
                        $"'{keyword}' is not a plural category. Use zero, one, two, few, many, other, or =N.",
                        selectorStart);
                var branch = ParseBranch(index, keyword);
                if (category == PluralCategory.Other)
                {
                    if (other is not null)
                    {
                        throw new MessageFormatException($"The plural '{name}' has two 'other' branches.", selectorStart);
                    }

                    other = branch;
                    continue;
                }

                if (categories.Exists(existing => existing.Category == category))
                {
                    throw new MessageFormatException($"The plural '{name}' has two '{keyword}' branches.", selectorStart);
                }

                categories.Add(new PluralCategoryBranch(category, branch));
            }

            return other is null
                ? throw new MessageFormatException($"The plural '{name}' needs an 'other' branch.", open)
                : new PluralPart(index, [.. exact], [.. categories], other);
        }

        private SelectPart ParseSelectBranches(string name, int index, int open)
        {
            var branches = new List<SelectBranch>();
            IReadOnlyList<MessagePart>? other = null;
            while (true)
            {
                SkipWhiteSpace();
                if (TryRead('}'))
                {
                    break;
                }

                if (_position >= source.Length)
                {
                    throw new MessageFormatException($"The placeholder '{name}' that starts here has no closing '}}'.", open);
                }

                var keyStart = _position;
                var key = ReadSelectKey()
                    ?? throw new MessageFormatException($"Expected a select branch such as 'other' in '{name}'.", keyStart);
                var branch = ParseBranch(pluralPlaceholder: -1, key);
                if (string.Equals(key, "other", StringComparison.Ordinal))
                {
                    if (other is not null)
                    {
                        throw new MessageFormatException($"The select '{name}' has two 'other' branches.", keyStart);
                    }

                    other = branch;
                    continue;
                }

                if (branches.Exists(existing => string.Equals(existing.Key, key, StringComparison.Ordinal)))
                {
                    throw new MessageFormatException($"The select '{name}' has two '{key}' branches.", keyStart);
                }

                branches.Add(new SelectBranch(key, branch));
            }

            return other is null
                ? throw new MessageFormatException($"The select '{name}' needs an 'other' branch.", open)
                : new SelectPart(index, [.. branches], other);
        }

        private MessagePart[] ParseBranch(int pluralPlaceholder, string selector)
        {
            SkipWhiteSpace();
            var open = _position;
            if (!TryRead('{'))
            {
                throw new MessageFormatException($"Expected '{{' after the branch '{selector}'.", _position);
            }

            var parts = ParseMessage(pluralPlaceholder, open);
            _position++;
            return parts;
        }

        private long ReadExactValue(int selectorStart)
        {
            var start = _position;
            if (_position < source.Length && source[_position] == '-')
            {
                _position++;
            }

            while (_position < source.Length && char.IsAsciiDigit(source[_position]))
            {
                _position++;
            }

            return long.TryParse(source.AsSpan(start, _position - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new MessageFormatException("Expected a whole number after '='.", selectorStart);
        }

        private static PluralCategory? ParseCategory(string keyword) => keyword switch
        {
            "zero" => PluralCategory.Zero,
            "one" => PluralCategory.One,
            "two" => PluralCategory.Two,
            "few" => PluralCategory.Few,
            "many" => PluralCategory.Many,
            "other" => PluralCategory.Other,
            _ => null,
        };

        private int Register(string name, PlaceholderKind kind, int position)
        {
            var index = Placeholders.FindIndex(placeholder => string.Equals(placeholder.Name, name, StringComparison.Ordinal));
            if (index < 0)
            {
                Placeholders.Add(new MessagePlaceholder(name, kind));
                return Placeholders.Count - 1;
            }

            var existing = Placeholders[index].Kind;
            return existing == kind
                ? index
                : throw new MessageFormatException(
                    $"The placeholder '{name}' is used as {Describe(kind)} here and as {Describe(existing)} earlier.",
                    position);
        }

        private static string Describe(PlaceholderKind kind) => kind switch
        {
            PlaceholderKind.Text => "plain text",
            PlaceholderKind.Number => "a number",
            PlaceholderKind.Plural => "a plural",
            PlaceholderKind.Select => "a select",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown placeholder kind."),
        };

        private string? ReadIdentifier()
        {
            var start = _position;
            if (_position >= source.Length || !(char.IsAsciiLetter(source[_position]) || source[_position] == '_'))
            {
                return null;
            }

            _position++;
            while (_position < source.Length && (char.IsAsciiLetterOrDigit(source[_position]) || source[_position] == '_'))
            {
                _position++;
            }

            return source[start.._position];
        }

        private string? ReadSelectKey()
        {
            var start = _position;
            while (_position < source.Length
                && (char.IsAsciiLetterOrDigit(source[_position]) || source[_position] is '_' or '-'))
            {
                _position++;
            }

            return _position == start ? null : source[start.._position];
        }

        private bool TryRead(char expected)
        {
            if (_position < source.Length && source[_position] == expected)
            {
                _position++;
                return true;
            }

            return false;
        }

        private void SkipWhiteSpace()
        {
            while (_position < source.Length && char.IsWhiteSpace(source[_position]))
            {
                _position++;
            }
        }
    }
}
