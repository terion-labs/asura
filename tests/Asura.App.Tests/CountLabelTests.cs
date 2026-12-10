using System.Globalization;
using Asura.App.Views;
using Asura.Core.Vocabulary;

namespace Asura.App.Tests;

/// <summary>
/// Counts read as real plurals: "1 slot", "3 slots", never "1 slots" or
/// "slot(s)", and zero reads "No slots", never "0 slots".
/// </summary>
public sealed class CountLabelTests
{
    [Theory]
    [InlineData(0, "No slots")]
    [InlineData(1, "1 slot")]
    [InlineData(3, "3 slots")]
    public void A_count_takes_the_noun_in_its_number(long count, string expected)
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(expected, SettingsText.SlotCountOrNone(count));
    }

    [Theory]
    [InlineData(0, "no items")]
    [InlineData(1, "1 item")]
    [InlineData(1204, "1,204 items")]
    public void A_count_inside_a_sentence_keeps_zero_lowercase(long count, string expected)
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(expected, CommonText.ItemCountInSentence(count));
    }

    [Fact]
    public void An_irregular_plural_is_its_own_message()
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(["1 entry", "2 entries"], [AgentText.AuditEntryCount(1), AgentText.AuditEntryCount(2)]);
    }

    [Theory]
    [InlineData(0, "No conflicts")]
    [InlineData(1, "1 conflict")]
    public void The_conflict_converter_writes_its_noun(int count, string expected)
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(expected, CountLabel.Conflicts.Convert(count, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(1, "1 panel")]
    [InlineData(4, "4 panels")]
    public void The_panel_converter_writes_its_noun(int count, string expected)
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(expected, CountLabel.Panels.Convert(count, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(2, 0, "Imported 2 new items")]
    [InlineData(0, 3, "Replaced 3 items")]
    [InlineData(1, 3, "Imported 1 new item and replaced 3 items")]
    [InlineData(0, 0, "Nothing was imported")]
    public void An_import_summary_names_only_what_happened(int inserted, int replaced, string expected) =>
        Assert.Equal(
            expected,
            MainWindow.ImportSummary(new Asura.App.DefinitionBundleImportReceipt(inserted, replaced, ReloadError: null)));
}
