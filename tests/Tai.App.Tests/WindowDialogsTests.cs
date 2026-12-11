using Avalonia.Controls;
using Avalonia.VisualTree;
using Tai.App.Dialogos;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;

namespace Tai.App.Tests;

public class WindowDialogsTests
{
    private static readonly Confirmation Question = new("¿Empezar otro documento?", "Lo escrito se pierde.", "Empezar otro", "Seguir con este");

    [Fact]
    public Task A_question_is_only_a_yes_when_its_accept_button_is_clicked() => Ui.RunAsync(async () =>
    {
        var main = new Window();
        main.Show();
        var dialogs = new WindowDialogs(main);

        var accepted = dialogs.ConfirmAsync(Question);
        main.Opened<ConfirmWindow>().ButtonSaying("Empezar otro").Press();
        var declined = dialogs.ConfirmAsync(Question);
        main.Opened<ConfirmWindow>().ButtonSaying("Seguir con este").Press();
        var closed = dialogs.ConfirmAsync(Question);
        main.Opened<ConfirmWindow>().Close();

        Assert.True(await accepted);
        Assert.False(await declined);
        Assert.False(await closed);
        main.Close();
    });

    [Fact]
    public Task The_missing_data_cannot_be_accepted_until_it_is_all_there() => Ui.RunAsync(async () =>
    {
        var main = new Window();
        main.Show();
        var ticket = new TextDatum("Ticket", "Extraordinario / 0147", "", _ => { });
        var facts = new TextDatum("Motivo y hechos", "Qué pasó", "", _ => { }, isLong: true);

        var asking = new WindowDialogs(main).AskMissingDataAsync(MissingDataViewModel.ForWarrant([ticket, facts]));
        var dialog = main.Opened<MissingDataWindow>();
        var accept = dialog.ButtonSaying("Generar la solicitud");
        var fields = dialog.GetVisualDescendants().OfType<TextBox>().Where(field => field.IsVisible).ToList();
        Assert.False(accept.IsEffectivelyEnabled);

        fields[0].Text = "4821";
        fields[1].Text = "Emboscada a dos agentes.\nEl autor huyó.";

        Assert.Equal("4821", ticket.Value);
        Assert.Equal("Emboscada a dos agentes.\nEl autor huyó.", facts.Value);
        Assert.False(fields[0].AcceptsReturn);
        Assert.True(fields[1].AcceptsReturn);
        Assert.True(accept.IsEffectivelyEnabled);
        accept.Press();
        Assert.True(await asking);
        main.Close();
    });

    [Fact]
    public Task Leaving_the_missing_data_for_later_is_a_no() => Ui.RunAsync(async () =>
    {
        var main = new Window();
        main.Show();
        var dialogs = new WindowDialogs(main);
        var missing = MissingDataViewModel.ForReport([new TextDatum("Ticket", "", "", _ => { })]);

        var later = dialogs.AskMissingDataAsync(missing);
        main.Opened<MissingDataWindow>().ButtonSaying("Ahora no").Press();
        var closed = dialogs.AskMissingDataAsync(missing);
        main.Opened<MissingDataWindow>().Close();

        Assert.False(await later);
        Assert.False(await closed);
        main.Close();
    });

    [Fact]
    public Task The_charges_are_chosen_in_the_window_that_asks_for_them() => Ui.RunAsync(async () =>
    {
        var main = new Window();
        main.Show();
        var charges = new ChargesDatum("Delitos", new ChargeSelection());

        var asking = new WindowDialogs(main).AskMissingDataAsync(MissingDataViewModel.ForWarrant([charges]));
        var dialog = main.Opened<MissingDataWindow>();
        dialog.GetVisualDescendants().OfType<TextBox>().First(field => field.IsVisible).Text = "8.7";
        dialog.ButtonSaying("Tentativa de Asesinato a un funcionario público").Press();

        Assert.Equal("Código Penal, Art. 8.7", Assert.Single(charges.Charges.Chosen).Article);
        dialog.ButtonSaying("Generar la solicitud").Press();
        Assert.True(await asking);
        main.Close();
    });
}
