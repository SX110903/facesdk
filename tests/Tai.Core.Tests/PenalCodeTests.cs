using Tai.Core.Penal;

namespace Tai.Core.Tests;

public class PenalCodeTests
{
    [Fact]
    public void Carries_every_article_of_the_public_table()
    {
        var articles = PenalCode.Articles;

        Assert.Equal(153, articles.Count);
        Assert.Equal(153, articles.Select(article => article.Number).Distinct().Count());
        Assert.All(articles, article =>
        {
            Assert.Matches(@"^\d\.\d{1,2}$", article.Number);
            Assert.False(string.IsNullOrWhiteSpace(article.Name));
            Assert.Equal(article.Name.Trim(), article.Name);
            Assert.Matches(@"^(\$\d{1,3}(,\d{3})*|—)$", article.Fine);
            Assert.Matches(@"^(\d+|—)$", article.Jail);
        });
    }

    [Theory]
    [InlineData(Severity.Minor, 30)]
    [InlineData(Severity.Moderate, 56)]
    [InlineData(Severity.Serious, 22)]
    [InlineData(Severity.Federal, 45)]
    public void Keeps_the_severity_of_the_table(Severity severity, int count) =>
        Assert.Equal(count, PenalCode.Articles.Count(article => article.Severity == severity));

    [Fact]
    public void Finds_an_article_by_its_number()
    {
        var article = PenalCode.Find(" 8.7 ");

        Assert.NotNull(article);
        Assert.Equal("Tentativa de Asesinato a un funcionario público", article.Name);
        Assert.Equal("$12,000", article.Fine);
        Assert.Equal("120", article.Jail);
        Assert.Equal("Federal", article.SeverityName);
        Assert.Equal("Código Penal, Art. 8.7", article.Citation);
    }

    [Fact]
    public void An_article_without_sanction_in_the_table_keeps_the_dash()
    {
        var article = PenalCode.Find("4.14");

        Assert.NotNull(article);
        Assert.Equal("—", article.Fine);
        Assert.Equal("—", article.Jail);
    }

    [Theory]
    [InlineData("5.4")]
    [InlineData("7.12")]
    [InlineData("10.1")]
    [InlineData("")]
    public void Does_not_make_up_articles_that_are_not_in_the_table(string number) =>
        Assert.Null(PenalCode.Find(number));

    [Theory]
    [InlineData("8.7", "8.7")]
    [InlineData("8,7", "8.7")]
    [InlineData("Art. 8.7", "8.7")]
    [InlineData("artículo 9.2", "9.2")]
    [InlineData("art 2.16", "2.16")]
    public void Searching_a_number_puts_that_article_first(string text, string expected) =>
        Assert.Equal(expected, PenalCode.Search(text, 5)[0].Number);

    [Fact]
    public void Searching_a_section_lists_it_in_order()
    {
        var found = PenalCode.Search("9", 50);

        Assert.Equal(11, found.Count);
        Assert.Equal("9.1", found[0].Number);
        Assert.All(found, article => Assert.StartsWith("9.", article.Number, StringComparison.Ordinal));
    }

    [Fact]
    public void A_number_with_one_decimal_also_offers_the_ones_that_follow()
    {
        var found = PenalCode.Search("8.1", 20).Select(article => article.Number).ToList();

        Assert.Equal("8.1", found[0]);
        Assert.Contains("8.10", found);
        Assert.Contains("8.19", found);
        Assert.DoesNotContain("8.2", found);
    }

    [Theory]
    [InlineData("evasion de pago", "2.16")]
    [InlineData("EVASIÓN DE PAGO", "2.16")]
    [InlineData("tentativa asesinato funcionario", "8.7")]
    [InlineData("violac", "4.13")]
    public void Searching_a_name_ignores_accents_case_and_missing_words(string text, string expected) =>
        Assert.Contains(PenalCode.Search(text, 8), article => article.Number == expected);

    [Fact]
    public void The_name_that_starts_with_the_text_comes_first()
    {
        var found = PenalCode.Search("secuestro", 10);

        Assert.StartsWith("Secuestro", found[0].Name, StringComparison.Ordinal);
        Assert.Contains(found, article => article.Number == "8.22");
    }

    [Fact]
    public void A_slip_of_the_keyboard_still_finds_the_article() =>
        Assert.Contains(PenalCode.Search("sequestro", 10), article => article.Name.StartsWith("Secuestro", StringComparison.Ordinal));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("zzzzzz")]
    [InlineData("99")]
    public void Finds_nothing_when_nothing_matches(string text) => Assert.Empty(PenalCode.Search(text, 10));

    [Fact]
    public void Never_returns_more_than_asked()
    {
        Assert.Equal(3, PenalCode.Search("de", 3).Count);
        Assert.Empty(PenalCode.Search("robo", 0));
    }
}
