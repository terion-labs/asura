using System.Globalization;
using System.Runtime.CompilerServices;

namespace Asura.Core.Vocabulary;

/// <summary>
/// Formats a parsed message. Numbers, including <c>#</c>, use grouping in
/// <see cref="CultureInfo.CurrentCulture"/> (the region); plural branches
/// follow the rules of the message's language.
/// </summary>
public static class MessageFormatter
{
    /// <summary>
    /// Formats <paramref name="pattern"/> with arguments in the order of
    /// <see cref="MessagePattern.Placeholders"/>, choosing plural branches by
    /// the rules of <paramref name="language"/>.
    /// </summary>
    public static string Format(MessagePattern pattern, CultureInfo language, params ReadOnlySpan<MessageArgument> arguments)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (arguments.Length != pattern.Placeholders.Count)
        {
            throw new ArgumentException(
                $"The message takes {pattern.Placeholders.Count} arguments; {arguments.Length} were given.",
                nameof(arguments));
        }

        Span<int> slots = stackalloc int[pattern.Placeholders.Count];
        for (var index = 0; index < slots.Length; index++)
        {
            slots[index] = index;
        }

        return Format(pattern, slots, arguments, PluralRules.For(language), pseudo: false);
    }

    /// <summary>
    /// Formats with <paramref name="slots"/> mapping each placeholder of
    /// <paramref name="pattern"/> to its argument, so a translation may use
    /// the English message's placeholders in another order.
    /// </summary>
    internal static string Format(
        MessagePattern pattern,
        ReadOnlySpan<int> slots,
        ReadOnlySpan<MessageArgument> arguments,
        Func<long, PluralCategory> plural,
        bool pseudo)
    {
        var context = new Context(pattern, slots, arguments, plural, pseudo);
        var builder = new DefaultInterpolatedStringHandler(0, 0, CultureInfo.CurrentCulture, stackalloc char[256]);
        if (pseudo)
        {
            builder.AppendLiteral("[");
        }

        var literalLength = 0;
        Append(ref builder, pattern.Parts, in context, ref literalLength);
        if (pseudo)
        {
            builder.AppendLiteral(" ");
            builder.AppendFormatted(new string('~', PseudoLocalization.TildesFor(literalLength)));
            builder.AppendLiteral("]");
        }

        return builder.ToStringAndClear();
    }

    private static void Append(
        ref DefaultInterpolatedStringHandler builder,
        IReadOnlyList<MessagePart> parts,
        in Context context,
        ref int literalLength)
    {
        foreach (var part in parts)
        {
            switch (part)
            {
                case LiteralPart literal:
                    literalLength += literal.Text.Length;
                    builder.AppendFormatted(context.Pseudo ? PseudoLocalization.Accent(literal.Text) : literal.Text);
                    break;
                case TextArgumentPart text:
                    builder.AppendFormatted(context.Text(text.Placeholder));
                    break;
                case NumberArgumentPart number:
                    builder.AppendFormatted(context.Number(number.Placeholder), "N0");
                    break;
                case PluralCountPart count:
                    builder.AppendFormatted(context.Number(count.Placeholder), "N0");
                    break;
                case PluralPart plural:
                    Append(ref builder, Choose(plural, context.Number(plural.Placeholder), context.Plural), in context, ref literalLength);
                    break;
                case SelectPart select:
                    Append(ref builder, Choose(select, context.Text(select.Placeholder)), in context, ref literalLength);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown message part {part.GetType().Name}.");
            }
        }
    }

    private static IReadOnlyList<MessagePart> Choose(PluralPart plural, long count, Func<long, PluralCategory> rule)
    {
        foreach (var branch in plural.Exact)
        {
            if (branch.Value == count)
            {
                return branch.Parts;
            }
        }

        var category = rule(count);
        foreach (var branch in plural.Categories)
        {
            if (branch.Category == category)
            {
                return branch.Parts;
            }
        }

        return plural.Other;
    }

    private static IReadOnlyList<MessagePart> Choose(SelectPart select, string value)
    {
        foreach (var branch in select.Branches)
        {
            if (string.Equals(branch.Key, value, StringComparison.Ordinal))
            {
                return branch.Parts;
            }
        }

        return select.Other;
    }

    private readonly ref struct Context(
        MessagePattern pattern,
        ReadOnlySpan<int> slots,
        ReadOnlySpan<MessageArgument> arguments,
        Func<long, PluralCategory> plural,
        bool pseudo)
    {
        private readonly MessagePattern _pattern = pattern;
        private readonly ReadOnlySpan<int> _slots = slots;
        private readonly ReadOnlySpan<MessageArgument> _arguments = arguments;

        public Func<long, PluralCategory> Plural { get; } = plural;

        public bool Pseudo { get; } = pseudo;

        public long Number(int placeholder)
        {
            var argument = _arguments[_slots[placeholder]];
            return argument.IsNumber
                ? argument.Number
                : throw new ArgumentException($"The placeholder '{_pattern.Placeholders[placeholder].Name}' takes a number.");
        }

        public string Text(int placeholder)
        {
            var argument = _arguments[_slots[placeholder]];
            return argument.IsNumber
                ? throw new ArgumentException($"The placeholder '{_pattern.Placeholders[placeholder].Name}' takes text.")
                : argument.Text;
        }
    }
}
