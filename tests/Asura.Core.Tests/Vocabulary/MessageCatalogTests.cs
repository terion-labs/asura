using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.Core.Tests.Vocabulary;

public sealed class MessageCatalogTests
{
    private static readonly MessageCatalog Common = new("Asura.Core.Vocabulary.Common", typeof(CommonText).Assembly);

    // Sample.resx and its German translation live in this test project.
    private static readonly MessageCatalog Sample = new("Asura.Core.Tests.Vocabulary.Sample", typeof(MessageCatalogTests).Assembly);

    [Fact]
    public void Generated_members_read_the_english_vocabulary()
    {
        Assert.Equal("Cancel", CommonText.Cancel);
        Assert.Equal("Restart Now", CommonText.RestartNow);
        Assert.Equal("Cancel", Common.Get("Cancel"));
    }

    [Fact]
    public void A_key_missing_from_english_is_a_programming_error()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Common.Get("NoSuchMessage"));

        Assert.Contains("NoSuchMessage", exception.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Common.Format("NoSuchMessage", MessageArgument.Of(1)));
    }

    [Fact]
    public void Get_and_Format_must_match_whether_the_message_takes_arguments()
    {
        Assert.Throws<InvalidOperationException>(() => Common.Get("ItemCount"));
        Assert.Throws<ArgumentException>(() => Common.Format("ItemCount"));
        Assert.Throws<ArgumentException>(() => Common.Format("ItemCount", MessageArgument.Of(1), MessageArgument.Of(2)));
    }

    [Fact]
    public void A_translation_may_reorder_placeholders()
    {
        using var scope = new CultureScope("de-DE", "de-DE");

        Assert.Equal("Docs: eine Datei", Sample.Format("FilesIn", MessageArgument.Of(1), MessageArgument.Of("Docs")));
        Assert.Equal("Docs: 1.204 Dateien", Sample.Format("FilesIn", MessageArgument.Of(1204), MessageArgument.Of("Docs")));
    }

    [Fact]
    public void English_is_shown_where_a_translation_is_missing_malformed_or_uses_unknown_placeholders()
    {
        using var scope = new CultureScope("de-DE", "de-DE");

        Assert.Equal("Untranslated", Sample.Get("Untranslated"));
        Assert.Equal("Hello, Ada", Sample.Format("Malformed", MessageArgument.Of("Ada")));
        Assert.Equal("Hello, Ada", Sample.Format("UnknownPlaceholder", MessageArgument.Of("Ada")));
        Assert.Equal("1 file", Sample.Format("EnglishPlural", MessageArgument.Of(1)));
    }

    [Fact]
    public void Each_ui_language_gets_its_own_text_for_a_key()
    {
        Assert.Equal("1 file in Docs", Sample.Format("FilesIn", MessageArgument.Of(1), MessageArgument.Of("Docs")));
        using (new CultureScope("en-US", "de-DE"))
        {
            Assert.Equal("Docs: eine Datei", Sample.Format("FilesIn", MessageArgument.Of(1), MessageArgument.Of("Docs")));
        }

        Assert.Equal("1 file in Docs", Sample.Format("FilesIn", MessageArgument.Of(1), MessageArgument.Of("Docs")));
    }

    [Fact]
    public void Portuguese_variants_use_their_own_resources_and_plural_rules()
    {
        using (new CultureScope("pt-PT", "pt-PT"))
        {
            Assert.Equal("Definições", CommonText.Settings);
            Assert.Equal("0 itens", CommonText.ItemCountPlain(0));
            Assert.Equal("1 item", CommonText.ItemCountPlain(1));
        }

        using (new CultureScope("pt-BR", "pt-BR"))
        {
            Assert.Equal("Configurações", CommonText.Settings);
            Assert.Equal("0 item", CommonText.ItemCountPlain(0));
            Assert.Equal("1 item", CommonText.ItemCountPlain(1));
        }
    }

    [Fact]
    public void The_pseudo_language_accents_and_pads_only_literal_text()
    {
        using var scope = new CultureScope("en-US", PseudoLocalization.CultureName);

        Assert.Equal("[Ŕéšţåŕţ Ñöŵ ~~~]", CommonText.RestartNow);
        Assert.Equal("[Çöññéçţîñĝ ţö production-api… ~~~~~]", CommonText.ConnectingTo("production-api"));
        Assert.Equal("[Đéĺéţé Ƒöĺđéŕ ~~~~]", CommonText.DeleteItemTitle("folder"));
        Assert.Equal("[1,204 îţéɱš ~]", CommonText.ItemCount(1204));
        Assert.Equal("[Ñö îţéɱš ~~]", CommonText.ItemCount(0));
    }

    [Fact]
    public void The_pseudo_language_is_a_culture_on_every_platform()
    {
        var culture = new CultureInfo(PseudoLocalization.CultureName);

        Assert.True(PseudoLocalization.IsPseudo(culture));
        Assert.False(PseudoLocalization.IsPseudo(CultureInfo.GetCultureInfo("en-US")));
    }

    [Fact]
    public void Test_assemblies_start_in_united_states_english()
    {
        Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentCulture?.Name);
        Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentUICulture?.Name);
        Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
        Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
    }
}
