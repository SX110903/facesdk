using Tai.App.ViewModels;
using Tai.Core.Penal;

namespace Tai.App.Tests;

public class MissingDataViewModelTests
{
    [Fact]
    public void Knows_when_everything_is_filled_in()
    {
        var ticket = Text("Ticket");
        var match = Text("Coincidencia (%)");
        var dialog = MissingDataViewModel.ForReport([ticket, match]);
        var changes = new List<string?>();
        dialog.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Assert.False(dialog.IsComplete);

        ticket.Value = "4821";
        match.Value = "   ";
        Assert.False(dialog.IsComplete);

        match.Value = "97";
        Assert.True(dialog.IsComplete);
        Assert.Contains(nameof(MissingDataViewModel.IsComplete), changes);
    }

    [Fact]
    public void Says_what_the_report_lacks_and_what_will_be_generated()
    {
        var one = MissingDataViewModel.ForReport([Text("Ticket")]);
        var two = MissingDataViewModel.ForReport([Text("Ticket"), Text("Coincidencia (%)")]);

        Assert.Equal("Datos del informe", one.WindowTitle);
        Assert.Equal("Al informe le falta un dato", one.Title);
        Assert.Equal("Rellénalo y genero el informe. Lo demás ya está puesto.", one.Subtitle);
        Assert.Equal("Generar el informe", one.Accept);
        Assert.Equal("Al informe le faltan 2 datos", two.Title);
        Assert.Equal("Rellénalos y genero el informe. Lo demás ya está puesto.", two.Subtitle);
    }

    [Fact]
    public void Says_it_for_the_request_and_for_both_documents_too()
    {
        var request = MissingDataViewModel.ForWarrant([Text("Número de causa")]);
        var both = MissingDataViewModel.ForBoth([Text("Ticket"), Text("Número de causa")]);

        Assert.Equal("Datos de la solicitud", request.WindowTitle);
        Assert.Equal("A la solicitud le falta un dato", request.Title);
        Assert.Equal("Rellénalo y genero la solicitud. Lo demás ya está puesto.", request.Subtitle);
        Assert.Equal("Generar la solicitud", request.Accept);

        Assert.Equal("Datos de los documentos", both.WindowTitle);
        Assert.Equal("A los documentos les faltan 2 datos", both.Title);
        Assert.Equal("Rellénalos y genero los dos documentos. Lo demás ya está puesto.", both.Subtitle);
        Assert.Equal("Generar los dos documentos", both.Accept);
    }

    [Fact]
    public void Nothing_reaches_the_documents_until_it_is_applied()
    {
        var written = new List<string>();
        var ticket = new TextDatum("Ticket", "", "", written.Add);
        var dialog = MissingDataViewModel.ForReport([ticket]);

        ticket.Value = "  4821 ";
        Assert.Empty(written);

        dialog.Apply();

        Assert.Equal(["4821"], written);
    }

    [Fact]
    public void Charges_are_chosen_on_a_copy_until_they_are_applied()
    {
        var target = new ChargeSelection();
        var datum = new ChargesDatum("Delitos", target);
        var dialog = MissingDataViewModel.ForWarrant([datum]);
        Assert.False(dialog.IsComplete);

        datum.Charges.Add(PenalCode.Find("8.7")!);

        Assert.True(dialog.IsComplete);
        Assert.Empty(target.Chosen);

        dialog.Apply();

        var applied = Assert.Single(target.Chosen);
        Assert.Equal(PenalCode.Find("8.7")!.Citation, applied.Article);
        Assert.NotSame(datum.Charges.Chosen[0], applied);
    }

    [Fact]
    public void A_blank_row_is_not_a_charge_yet()
    {
        var datum = new ChargesDatum("Delitos", new ChargeSelection());
        var changes = new List<string?>();
        datum.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        datum.Charges.AddByHand();
        Assert.False(datum.IsFilled);

        datum.Charges.Chosen[0].Name = "Delito que el código aún no trae";

        Assert.True(datum.IsFilled);
        Assert.Contains(nameof(MissingDatum.IsFilled), changes);
    }

    [Fact]
    public void Starts_from_the_charges_already_chosen()
    {
        var target = new ChargeSelection();
        target.AddByHand();
        target.Chosen[0].Name = "Delito escrito a mano";

        var datum = new ChargesDatum("Delitos", target);
        datum.Charges.Chosen[0].Name = "Otro nombre";

        Assert.Equal("Delito escrito a mano", target.Chosen[0].Name);
    }

    private static TextDatum Text(string label) => new(label, "", "", _ => { });
}
