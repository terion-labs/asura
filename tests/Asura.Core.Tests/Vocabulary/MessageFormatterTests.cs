using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.Core.Tests.Vocabulary;

public sealed class MessageFormatterTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData("en-US", "Line 1,204,000")]
    [InlineData("de-DE", "Line 1.204.000")]
    public void Numbers_are_grouped_for_the_region_while_the_language_stays_english(string region, string expected)
    {
        using var scope = new CultureScope(region, "en-US");

        Assert.Equal(expected, CommonText.LineNumber(1_204_000));
    }

    [Theory]
    [InlineData(0, "No items")]
    [InlineData(1, "1 item")]
    [InlineData(2, "2 items")]
    [InlineData(-1, "-1 item")]
    [InlineData(1204, "1,204 items")]
    public void Plural_messages_try_exact_matches_then_the_english_category(long count, string expected)
    {
        Assert.Equal(expected, CommonText.ItemCount(count));
    }

    [Fact]
    public void The_count_in_a_plural_branch_is_grouped_for_the_region()
    {
        using var scope = new CultureScope("de-DE", "en-US");

        Assert.Equal("1.204 items", CommonText.ItemCount(1204));
    }

    [Fact]
    public void An_exact_match_wins_over_its_category()
    {
        var pattern = MessagePattern.Parse("{n, plural, =1 {exactly one} one {# one} other {# other}}");

        Assert.Equal("exactly one", MessageFormatter.Format(pattern, English, MessageArgument.Of(1)));
        Assert.Equal("2 other", MessageFormatter.Format(pattern, English, MessageArgument.Of(2)));
    }

    [Fact]
    public void A_missing_category_branch_falls_back_to_other()
    {
        var pattern = MessagePattern.Parse("{n, plural, other {# things}}");

        Assert.Equal("1 things", MessageFormatter.Format(pattern, English, MessageArgument.Of(1)));
    }

    [Theory]
    [InlineData("file", "Delete File")]
    [InlineData("folder", "Delete Folder")]
    [InlineData("symbolic-link", "Delete Item")]
    [InlineData("File", "Delete Item")]
    public void Select_matches_its_key_exactly_and_otherwise_uses_other(string kind, string expected)
    {
        Assert.Equal(expected, CommonText.DeleteItemTitle(kind));
    }

    [Fact]
    public void Nested_messages_format_their_own_placeholders()
    {
        var pattern = MessagePattern.Parse(
            "{count, plural, one {{kind, select, folder {One folder} other {One file}} in {place}} other {# items in {place}}}");

        Assert.Equal("One folder in Docs", MessageFormatter.Format(pattern, English, MessageArgument.Of(1), MessageArgument.Of("folder"), MessageArgument.Of("Docs")));
        Assert.Equal("3 items in Docs", MessageFormatter.Format(pattern, English, MessageArgument.Of(3), MessageArgument.Of("folder"), MessageArgument.Of("Docs")));
    }

    [Fact]
    public void Plain_arguments_are_inserted_as_is()
    {
        Assert.Equal("Couldn't connect to {prod}'s host.", CommonText.CouldNotConnect("{prod}'s host"));
        Assert.Equal("Connecting to production-api…", CommonText.ConnectingTo("production-api"));
    }

    [Fact]
    public void Arguments_must_match_the_placeholders_in_number_and_type()
    {
        var pattern = MessagePattern.Parse("{count, plural, other {# in {name}}}");

        Assert.Throws<ArgumentException>(() => MessageFormatter.Format(pattern, English, MessageArgument.Of(1)));
        Assert.Throws<ArgumentException>(() => MessageFormatter.Format(pattern, English, MessageArgument.Of("1"), MessageArgument.Of("Docs")));
        Assert.Throws<ArgumentException>(() => MessageFormatter.Format(pattern, English, MessageArgument.Of(1), MessageArgument.Of(2)));
    }

    [Theory]
    [InlineData("en", 1, PluralCategory.One)]
    [InlineData("en-GB", 1, PluralCategory.One)]
    [InlineData("en-US", 0, PluralCategory.Other)]
    [InlineData("en-US", 21, PluralCategory.Other)]
    [InlineData("ru-RU", 1, PluralCategory.Other)]
    [InlineData("", 1, PluralCategory.Other)]
    public void Only_shipped_languages_have_plural_rules(string language, long count, PluralCategory expected)
    {
        Assert.Equal(expected, PluralRules.Select(CultureInfo.GetCultureInfo(language), count));
    }
}
