namespace Asura.Core.Vocabulary;

/// <summary>
/// One argument to a vocabulary message: an integer for number and plural
/// placeholders, a string for plain and select ones. A struct, so passing
/// arguments does not box.
/// </summary>
public readonly record struct MessageArgument
{
    private readonly string? _text;
    private readonly long _number;

    private MessageArgument(string? text, long number)
    {
        _text = text;
        _number = number;
    }

    public bool IsNumber => _text is null;

    public long Number => IsNumber ? _number : throw new InvalidOperationException("The argument is text, not a number.");

    public string Text => _text ?? throw new InvalidOperationException("The argument is a number, not text.");

    public static MessageArgument Of(long number) => new(null, number);

    public static MessageArgument Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new MessageArgument(text, 0);
    }
}
