using System.Globalization;
using System.Text;

namespace Asura.Application.Localization;

/// <summary>
/// Rewrites a .NET custom time pattern between the 12-hour form (<c>h</c>
/// with the AM/PM designator <c>tt</c>) and the 24-hour form (<c>H</c>
/// without it). Quoted and escaped literal text is kept as it is.
/// </summary>
public static class TimePattern
{
    /// <summary>Between a trailing time and its designator, as CLDR writes it: a narrow no-break space.</summary>
    private const string TrailingSeparator = " ";

    /// <summary>
    /// Where a language puts the designator when its region has only a
    /// 24-hour pattern to learn from: Chinese and Japanese write 下午3:05 and
    /// 午後3:05; Korean writes 오후 3:05. Every other language trails.
    /// </summary>
    public static string? LeadingDesignator(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.TwoLetterISOLanguageName switch
        {
            "zh" or "ja" => "tt",
            "ko" => "tt ",
            _ => null,
        };
    }

    public static string ToTwentyFourHour(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var tokens = Tokenize(pattern);
        var designator = tokens.FindIndex(token => token.Symbol == 't');
        if (designator < 0 && !tokens.Exists(token => token.Symbol == 'h'))
        {
            return pattern;
        }

        if (designator >= 0)
        {
            var firstTime = tokens.FindIndex(token => token.IsTime);
            tokens.RemoveAt(designator);
            if (firstTime > designator)
            {
                // Leading: drop the space between the designator and the time.
                while (designator < tokens.Count && tokens[designator].IsWhitespace)
                {
                    tokens.RemoveAt(designator);
                }
            }
            else
            {
                while (designator > 0 && tokens[designator - 1].IsWhitespace)
                {
                    tokens.RemoveAt(--designator);
                }
            }
        }

        return Join(tokens, hour => new string('H', Math.Min(hour.Text.Length, 2)));
    }

    /// <param name="pattern">The culture's own pattern.</param>
    /// <param name="leadingDesignator">
    /// The designator and the text after it when the language puts it first,
    /// as <see cref="LeadingDesignator"/> gives it; null to put it last.
    /// </param>
    public static string ToTwelveHour(string pattern, string? leadingDesignator)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var tokens = Tokenize(pattern);
        if (!tokens.Exists(token => token.Symbol == 'H'))
        {
            // No 24-hour field: already 12-hour, or no hour at all.
            return pattern;
        }

        if (!tokens.Exists(token => token.Symbol == 't'))
        {
            if (leadingDesignator is not null)
            {
                var first = tokens.FindIndex(token => token.IsTime);
                tokens.Insert(first, Token.Literal(leadingDesignator));
            }
            else
            {
                var last = tokens.FindLastIndex(token => token.IsTime);
                tokens.Insert(last + 1, Token.Literal(TrailingSeparator + "tt"));
            }
        }

        return Join(tokens, _ => "h");
    }

    private static string Join(List<Token> tokens, Func<Token, string> rewriteHour)
    {
        var builder = new StringBuilder();
        foreach (var token in tokens)
        {
            builder.Append(token.Symbol is 'H' or 'h' ? rewriteHour(token) : token.Text);
        }

        return builder.ToString();
    }

    private static List<Token> Tokenize(string pattern)
    {
        var tokens = new List<Token>();
        var index = 0;
        while (index < pattern.Length)
        {
            var character = pattern[index];
            var start = index;
            if (character is '\'' or '"')
            {
                index++;
                while (index < pattern.Length && pattern[index] != character)
                {
                    index += pattern[index] == '\\' ? 2 : 1;
                }

                index = Math.Min(index + 1, pattern.Length);
                tokens.Add(Token.Literal(pattern[start..index]));
            }
            else if (character == '\\')
            {
                index = Math.Min(index + 2, pattern.Length);
                tokens.Add(Token.Literal(pattern[start..index]));
            }
            else if (char.IsAsciiLetter(character))
            {
                while (index < pattern.Length && pattern[index] == character)
                {
                    index++;
                }

                tokens.Add(new Token(pattern[start..index], character));
            }
            else
            {
                index++;
                tokens.Add(Token.Literal(pattern[start..index]));
            }
        }

        return tokens;
    }

    private readonly record struct Token(string Text, char Symbol)
    {
        public bool IsTime => Symbol is 'h' or 'H' or 'm' or 's' or 'f' or 'F';

        public bool IsWhitespace => Symbol == '\0' && Text.Length == 1 && char.IsWhiteSpace(Text[0]);

        public static Token Literal(string text) => new(text, '\0');
    }
}
