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
    [InlineData("de", 1, PluralCategory.One)]
    [InlineData("de-DE", 0, PluralCategory.Other)]
    [InlineData("fr", 0, PluralCategory.One)]
    [InlineData("fr", 1, PluralCategory.One)]
    [InlineData("fr", 2, PluralCategory.Other)]
    [InlineData("fr", 1_000_000, PluralCategory.Many)]
    [InlineData("pt-BR", 0, PluralCategory.One)]
    [InlineData("pt-BR", 1, PluralCategory.One)]
    [InlineData("pt-BR", 2, PluralCategory.Other)]
    [InlineData("pt-BR", 1_000_000, PluralCategory.Many)]
    [InlineData("pt-PT", 0, PluralCategory.Other)]
    [InlineData("pt-PT", 1, PluralCategory.One)]
    [InlineData("pt-PT", 2, PluralCategory.Other)]
    [InlineData("pt-PT", 1_000_000, PluralCategory.Many)]
    [InlineData("es", 1, PluralCategory.One)]
    [InlineData("es", 0, PluralCategory.Other)]
    [InlineData("es", 1_000_000, PluralCategory.Many)]
    [InlineData("it", 1, PluralCategory.One)]
    [InlineData("it", 2, PluralCategory.Other)]
    [InlineData("it", 1_000_000, PluralCategory.Many)]
    [InlineData("cs", 1, PluralCategory.One)]
    [InlineData("cs", 2, PluralCategory.Few)]
    [InlineData("cs", 4, PluralCategory.Few)]
    [InlineData("cs", 5, PluralCategory.Other)]
    [InlineData("pl", 1, PluralCategory.One)]
    [InlineData("pl", 2, PluralCategory.Few)]
    [InlineData("pl", 12, PluralCategory.Many)]
    [InlineData("pl", 22, PluralCategory.Few)]
    [InlineData("pl", 5, PluralCategory.Many)]
    [InlineData("ro", 1, PluralCategory.One)]
    [InlineData("ro", 0, PluralCategory.Few)]
    [InlineData("ro", 19, PluralCategory.Few)]
    [InlineData("ro", 20, PluralCategory.Other)]
    [InlineData("ro", 101, PluralCategory.Few)]
    [InlineData("uk-UA", 1, PluralCategory.One)]
    [InlineData("uk-UA", 21, PluralCategory.One)]
    [InlineData("uk-UA", 2, PluralCategory.Few)]
    [InlineData("uk-UA", 3, PluralCategory.Few)]
    [InlineData("uk-UA", 5, PluralCategory.Many)]
    [InlineData("uk-UA", 11, PluralCategory.Many)]
    [InlineData("uk-UA", 12, PluralCategory.Many)]
    [InlineData("uk-UA", 14, PluralCategory.Many)]
    [InlineData("ru-RU", 1, PluralCategory.One)]
    [InlineData("ru-RU", 21, PluralCategory.One)]
    [InlineData("ru-RU", 2, PluralCategory.Few)]
    [InlineData("ru-RU", 11, PluralCategory.Many)]
    [InlineData("ru-RU", 12, PluralCategory.Many)]
    [InlineData("ru-RU", 5, PluralCategory.Many)]
    [InlineData("ja", 1, PluralCategory.Other)]
    [InlineData("ko", 1, PluralCategory.Other)]
    [InlineData("zh-Hans", 1, PluralCategory.Other)]
    [InlineData("zh-Hant", 1, PluralCategory.Other)]
    [InlineData("vi", 1, PluralCategory.Other)]
    [InlineData("id", 1, PluralCategory.Other)]
    [InlineData("th", 1, PluralCategory.Other)]
    [InlineData("da", 1, PluralCategory.One)]
    [InlineData("sv", 1, PluralCategory.One)]
    [InlineData("nb", 1, PluralCategory.One)]
    [InlineData("nl", 1, PluralCategory.One)]
    [InlineData("fi", 1, PluralCategory.One)]
    [InlineData("hu", 1, PluralCategory.One)]
    [InlineData("tr", 1, PluralCategory.One)]
    [InlineData("el", 1, PluralCategory.One)]
    [InlineData("sw", 1, PluralCategory.Other)]
    [InlineData("", 1, PluralCategory.Other)]
    public void Shipped_languages_follow_cldr_plural_rules_and_unknown_languages_fall_back_to_other(string language, long count, PluralCategory expected)
    {
        Assert.Equal(expected, PluralRules.Select(CultureInfo.GetCultureInfo(language), count));
    }

    [Theory]
    [InlineData("en", 1d, PluralCategory.One)]
    [InlineData("en", 0.25d, PluralCategory.Other)]
    [InlineData("en", 5d, PluralCategory.Other)]
    [InlineData("uk", 1d, PluralCategory.One)]
    [InlineData("uk", 2d, PluralCategory.Few)]
    [InlineData("uk", 5d, PluralCategory.Many)]
    [InlineData("uk", 21d, PluralCategory.One)]
    [InlineData("uk", 0.25d, PluralCategory.Other)]
    [InlineData("uk", 1.5d, PluralCategory.Other)]
    [InlineData("ru", 1d, PluralCategory.One)]
    [InlineData("ru", 2d, PluralCategory.Few)]
    [InlineData("ru", 5d, PluralCategory.Many)]
    [InlineData("ru", 21d, PluralCategory.One)]
    [InlineData("ru", 0.25d, PluralCategory.Other)]
    [InlineData("ru", 1.5d, PluralCategory.Other)]
    [InlineData("pl", 5d, PluralCategory.Many)]
    [InlineData("pl", 0.25d, PluralCategory.Other)]
    [InlineData("cs", 2d, PluralCategory.Few)]
    [InlineData("cs", 5d, PluralCategory.Other)]
    [InlineData("cs", 0.25d, PluralCategory.Many)]
    [InlineData("ro", 1d, PluralCategory.One)]
    [InlineData("ro", 2d, PluralCategory.Few)]
    [InlineData("ro", 20d, PluralCategory.Other)]
    [InlineData("ro", 0.25d, PluralCategory.Few)]
    [InlineData("fr", 0.25d, PluralCategory.One)]
    [InlineData("fr", 1.5d, PluralCategory.One)]
    [InlineData("fr", 2.5d, PluralCategory.Other)]
    [InlineData("da", 0d, PluralCategory.Other)]
    [InlineData("da", 0.5d, PluralCategory.One)]
    [InlineData("da", 1d, PluralCategory.One)]
    [InlineData("da", 1.5d, PluralCategory.One)]
    [InlineData("da", 2.5d, PluralCategory.Other)]
    [InlineData("pt-BR", 0.25d, PluralCategory.One)]
    [InlineData("pt-PT", 0.25d, PluralCategory.Other)]
    [InlineData("pt-PT", 1d, PluralCategory.One)]
    public void Fractional_values_follow_cldr_decimal_plural_rules(string language, double value, PluralCategory expected)
    {
        Assert.Equal(expected, PluralRules.Select(CultureInfo.GetCultureInfo(language), value));
    }
}
