using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.Core.Tests.Vocabulary;

public sealed class DisplayOrderTests
{
    private static string[] Sorted(string region, params string[] names)
    {
        using var scope = new CultureScope(region, "en-US");
        return [.. names.OrderBy(name => name, DisplayOrder.Instance)];
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("uk-UA")]
    [InlineData("ja-JP")]
    [InlineData("fr-FR")]
    public void Digits_compare_as_numbers(string region) =>
        Assert.Equal(["item1", "item2", "item10", "item20"], Sorted(region, "item10", "item2", "item20", "item1"));

    [Fact]
    public void Case_does_not_split_the_alphabet() =>
        Assert.Equal(["apple", "Banana", "cherry"], Sorted("en-US", "cherry", "Banana", "apple"));

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void An_accented_letter_sorts_beside_its_base_letter(string region) =>
        Assert.Equal(["Apfel", "Ärger", "Birne", "Zebra"], Sorted(region, "Zebra", "Ärger", "Birne", "Apfel"));

    [Fact]
    public void Cyrillic_follows_the_ukrainian_alphabet() =>
        Assert.Equal(["гора", "ґанок", "дерево", "їжак", "Яблуко"], Sorted("uk-UA", "Яблуко", "дерево", "ґанок", "їжак", "гора"));

    [Fact]
    public void Names_that_compare_equal_still_sort_the_same_way_every_time()
    {
        string[] forward = Sorted("en-US", "readme", "README", "Readme", "item 2", "item 02");
        string[] backward = Sorted("en-US", "item 02", "Readme", "README", "item 2", "readme");
        Assert.Equal(forward, backward);
        Assert.Equal(["item 02", "item 2", "README", "Readme", "readme"], forward);
    }

    [Fact]
    public void Null_sorts_first_and_equals_itself()
    {
        Assert.Equal(0, DisplayOrder.CompareIn(CultureInfo.InvariantCulture, null, null));
        Assert.True(DisplayOrder.CompareIn(CultureInfo.InvariantCulture, null, "a") < 0);
        Assert.True(DisplayOrder.CompareIn(CultureInfo.InvariantCulture, "a", null) > 0);
    }

    [Fact]
    public void Equal_text_compares_equal() =>
        Assert.Equal(0, DisplayOrder.CompareIn(CultureInfo.GetCultureInfo("en-US"), "same", "same"));
}
