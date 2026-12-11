using Tai.App.ViewModels;
using Tai.Core.Penal;

namespace Tai.App.Tests;

public class ChargeSelectionTests
{
    [Fact]
    public void Typing_offers_articles_of_the_penal_code()
    {
        var charges = new ChargeSelection { Search = "tentativa de asesinato" };

        Assert.True(charges.HasMatches);
        Assert.False(charges.NothingFound);
        Assert.InRange(charges.Matches.Count, 1, 6);
        Assert.Contains(charges.Matches, article => article.Number == "8.7");
    }

    [Fact]
    public void Choosing_an_article_fills_the_row_like_the_request_cites_it()
    {
        var charges = new ChargeSelection { Search = "8.7" };

        charges.AddFirstMatch();

        var charge = Assert.Single(charges.Chosen);
        Assert.Equal(1, charge.Number);
        Assert.Equal("Código Penal, Art. 8.7", charge.Article);
        Assert.Equal("Tentativa de Asesinato a un funcionario público", charge.Name);
        Assert.Equal("Federal", charge.Severity);
        Assert.Equal("", charges.Search);
        Assert.True(charges.HasAny);
    }

    [Fact]
    public void An_article_already_chosen_is_not_offered_or_added_again()
    {
        var charges = new ChargeSelection();
        charges.Add(PenalCode.Find("9.2")!);

        charges.Search = "9.2";
        charges.Add(PenalCode.Find("9.2")!);

        Assert.Single(charges.Chosen);
        Assert.DoesNotContain(charges.Matches, article => article.Number == "9.2");
    }

    [Fact]
    public void Rows_are_numbered_in_order_and_renumbered_when_one_goes()
    {
        var charges = new ChargeSelection();
        charges.Add(PenalCode.Find("8.7")!);
        charges.Add(PenalCode.Find("9.2")!);
        charges.Add(PenalCode.Find("2.16")!);

        charges.Remove(charges.Chosen[0]);

        Assert.Equal([1, 2], charges.Chosen.Select(charge => charge.Number));
        Assert.Equal("Código Penal, Art. 9.2", charges.Chosen[0].Article);
    }

    [Fact]
    public void What_the_code_does_not_carry_can_be_written_by_hand()
    {
        var charges = new ChargeSelection { Search = "  Delito recién aprobado  " };
        Assert.True(charges.NothingFound);

        charges.AddByHand();

        var charge = Assert.Single(charges.Chosen);
        Assert.Equal("Delito recién aprobado", charge.Name);
        Assert.Equal("", charge.Article);
        Assert.True(charges.HasAny);
    }

    [Fact]
    public void A_blank_row_is_not_a_charge_until_something_is_written()
    {
        var charges = new ChargeSelection();
        var announced = 0;
        charges.Changed += (_, _) => announced++;

        charges.AddByHand();
        Assert.False(charges.HasAny);

        charges.Chosen[0].Name = "Robo";

        Assert.True(charges.HasAny);
        Assert.Equal(2, announced);
    }

    [Fact]
    public void Copies_the_charges_of_another_selection_without_sharing_them()
    {
        var asked = new ChargeSelection();
        asked.Add(PenalCode.Find("8.7")!);
        var charges = new ChargeSelection();
        charges.Add(PenalCode.Find("1.1")!);

        charges.CopyFrom(asked);
        asked.Chosen[0].Name = "Otro";

        var charge = Assert.Single(charges.Chosen);
        Assert.Equal("Tentativa de Asesinato a un funcionario público", charge.Name);
    }

    [Fact]
    public void Clearing_leaves_nothing_chosen_or_typed()
    {
        var charges = new ChargeSelection();
        charges.Add(PenalCode.Find("8.7")!);
        charges.Search = "robo";

        charges.Clear();

        Assert.Empty(charges.Chosen);
        Assert.Equal("", charges.Search);
        Assert.False(charges.HasAny);
    }

    [Fact]
    public void The_severities_are_the_ones_of_the_penal_code() =>
        Assert.Equal(["Leve", "Moderado", "Grave", "Federal"], ChargeViewModel.Severities);
}
