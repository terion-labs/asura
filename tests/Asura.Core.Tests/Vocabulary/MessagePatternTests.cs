using Asura.Core.Vocabulary;

namespace Asura.Core.Tests.Vocabulary;

public sealed class MessagePatternTests
{
    [Fact]
    public void Plain_text_is_one_literal_without_placeholders()
    {
        var pattern = MessagePattern.Parse("Stash Changes");

        var literal = Assert.IsType<LiteralPart>(Assert.Single(pattern.Parts));
        Assert.Equal("Stash Changes", literal.Text);
        Assert.Empty(pattern.Placeholders);
    }

    [Fact]
    public void An_empty_message_has_no_parts()
    {
        var pattern = MessagePattern.Parse(string.Empty);

        Assert.Empty(pattern.Parts);
        Assert.Empty(pattern.Placeholders);
    }

    [Fact]
    public void Placeholders_are_listed_outer_first_in_order_of_first_appearance()
    {
        var pattern = MessagePattern.Parse(
            "{service}: {count, plural, one {{kind, select, file {# file} other {# item}}} other {# items in {service}}} at {line, number}");

        Assert.Equal(
            [
                new MessagePlaceholder("service", PlaceholderKind.Text),
                new MessagePlaceholder("count", PlaceholderKind.Plural),
                new MessagePlaceholder("kind", PlaceholderKind.Select),
                new MessagePlaceholder("line", PlaceholderKind.Number),
            ],
            pattern.Placeholders);
    }

    [Fact]
    public void Whitespace_inside_braces_is_ignored()
    {
        var pattern = MessagePattern.Parse("{ count , number }");

        Assert.IsType<NumberArgumentPart>(Assert.Single(pattern.Parts));
        Assert.Equal(PlaceholderKind.Number, Assert.Single(pattern.Placeholders).Kind);
    }

    [Fact]
    public void A_plural_keeps_exact_matches_categories_and_other_apart()
    {
        var pattern = MessagePattern.Parse("{count, plural, =0 {No rows} one {# row} few {# rows} other {# rows}}");

        var plural = Assert.IsType<PluralPart>(Assert.Single(pattern.Parts));
        Assert.Equal(0L, Assert.Single(plural.Exact).Value);
        Assert.Equal([PluralCategory.One, PluralCategory.Few], plural.Categories.Select(branch => branch.Category));
        Assert.IsType<PluralCountPart>(plural.Other[0]);
        Assert.Equal(" rows", Assert.IsType<LiteralPart>(plural.Other[1]).Text);
    }

    [Fact]
    public void A_select_keeps_its_keys_and_other()
    {
        var pattern = MessagePattern.Parse("{kind, select, file {File} symbolic-link {Link} other {Item}}");

        var select = Assert.IsType<SelectPart>(Assert.Single(pattern.Parts));
        Assert.Equal(["file", "symbolic-link"], select.Branches.Select(branch => branch.Key), StringComparer.Ordinal);
        Assert.Equal("Item", Assert.IsType<LiteralPart>(Assert.Single(select.Other)).Text);
    }

    [Fact]
    public void A_placeholder_may_repeat_with_the_same_kind()
    {
        var pattern = MessagePattern.Parse("{name} and {name}");

        Assert.Single(pattern.Placeholders);
    }

    [Theory]
    [InlineData("Couldn't connect.", "Couldn't connect.")]
    [InlineData("It''s here", "It's here")]
    [InlineData("'{name}'", "{name}")]
    [InlineData("Use '{'braces'}'", "Use {braces}")]
    [InlineData("'{it''s}'", "{it's}")]
    [InlineData("Issue '#'12", "Issue '#'12")]
    [InlineData("'", "'")]
    [InlineData("ends with '", "ends with '")]
    public void Apostrophes_quote_only_before_syntax_characters(string source, string expected)
    {
        var pattern = MessagePattern.Parse(source);

        Assert.Equal(expected, Assert.IsType<LiteralPart>(Assert.Single(pattern.Parts)).Text);
        Assert.Empty(pattern.Placeholders);
    }

    [Fact]
    public void An_apostrophe_quotes_a_pound_sign_directly_inside_a_plural_branch()
    {
        var pattern = MessagePattern.Parse("{count, plural, other {'#' is #}}");

        var branch = Assert.IsType<PluralPart>(Assert.Single(pattern.Parts)).Other;
        Assert.Equal("# is ", Assert.IsType<LiteralPart>(branch[0]).Text);
        Assert.IsType<PluralCountPart>(branch[1]);
    }

    [Fact]
    public void A_pound_sign_is_text_inside_a_select_nested_in_a_plural()
    {
        // ICU replaces # only directly inside the plural's own branches.
        var pattern = MessagePattern.Parse("{count, plural, other {{kind, select, other {#}}}}");

        var plural = Assert.IsType<PluralPart>(Assert.Single(pattern.Parts));
        var select = Assert.IsType<SelectPart>(Assert.Single(plural.Other));
        Assert.Equal("#", Assert.IsType<LiteralPart>(Assert.Single(select.Other)).Text);
    }

    [Theory]
    [InlineData("Hello {", 7, "Expected a placeholder name after '{'.")]
    [InlineData("Hello {1}", 7, "Expected a placeholder name after '{'.")]
    [InlineData("Hello }", 6, "A '}' has no matching '{'.")]
    [InlineData("{name", 5, "Expected ',' or '}' after the placeholder name 'name'.")]
    [InlineData("{name;}", 5, "Expected ',' or '}' after the placeholder name 'name'.")]
    [InlineData("{count, date}", 8, "The placeholder type 'date' is not supported.")]
    [InlineData("{count, }", 8, "Expected a type after '{count,'.")]
    [InlineData("{count, number, integer}", 14, "Number styles are not supported.")]
    [InlineData("{count, plural}", 14, "Expected ',' and branches after '{count, plural'.")]
    [InlineData("{count, plural, one {# item}}", 0, "The plural 'count' needs an 'other' branch.")]
    [InlineData("{kind, select, file {File}}", 0, "The select 'kind' needs an 'other' branch.")]
    [InlineData("{count, plural, ones {x} other {y}}", 16, "'ones' is not a plural category.")]
    [InlineData("{count, plural, one {x} one {y} other {z}}", 24, "The plural 'count' has two 'one' branches.")]
    [InlineData("{count, plural, other {x} other {y}}", 26, "The plural 'count' has two 'other' branches.")]
    [InlineData("{count, plural, =0 {a} =0 {b} other {c}}", 23, "The plural 'count' has two '=0' branches.")]
    [InlineData("{count, plural, = {a} other {c}}", 16, "Expected a whole number after '='.")]
    [InlineData("{count, plural, offset:1 other {#}}", 16, "Plural offsets are not supported.")]
    [InlineData("{kind, select, file {a} file {b} other {c}}", 24, "The select 'kind' has two 'file' branches.")]
    [InlineData("{kind, select, file other {c}}", 20, "Expected '{' after the branch 'file'.")]
    [InlineData("{count, number} {count, plural, other {#}}", 17, "The placeholder 'count' is used as a plural here and as a number earlier.")]
    [InlineData("{name} {name, select, other {x}}", 8, "The placeholder 'name' is used as a select here and as plain text earlier.")]
    [InlineData("'{unterminated", 0, "The quoted text that starts here has no closing apostrophe.")]
    [InlineData("{count, plural, other {x}", 0, "The placeholder 'count' that starts here has no closing '}'.")]
    [InlineData("{count, plural, other {x", 22, "The branch that starts here has no closing '}'.")]
    public void A_malformed_message_reports_where_and_why(string source, int position, string reason)
    {
        var exception = Assert.Throws<MessageFormatException>(() => MessagePattern.Parse(source));

        Assert.Equal(position, exception.Position);
        Assert.Contains(reason, exception.Reason, StringComparison.Ordinal);
        Assert.EndsWith($"(at character {position + 1})", exception.Message, StringComparison.Ordinal);
    }
}
