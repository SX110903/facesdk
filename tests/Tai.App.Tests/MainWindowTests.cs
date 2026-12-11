using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Tai.App.Controls;
using Tai.App.Dialogos;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;

namespace Tai.App.Tests;

public class MainWindowTests
{
    [Fact]
    public Task The_report_keeps_its_ficha_text_when_adding_observations() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var window = new MainWindow(bench.Engine, bench.Settings);
        window.Show();
        try
        {
            var cardNotes = NotesBox(window);
            Assert.True(cardNotes.AcceptsReturn);
            cardNotes.Text = "Grabación revisada.\nCoincide la vestimenta.";
            Assert.True(window.ViewModel.Report.HasPendingEdits);
            await window.ViewModel.LoadFileAsync(bench.CapturePath());

            window.ButtonSaying("Ver informe").Press();
            var sheet = window.Opened<DocumentWindow>();
            var sheetNotes = NotesBox(sheet);
            Assert.True(sheetNotes.IsEffectivelyVisible);
            Assert.Equal(cardNotes.Text, sheetNotes.Text);

            window.ViewModel.Name.Value = "Marta Ibáñez Cano";
            Assert.Contains("Marta Ibáñez Cano", window.ViewModel.Report.Observations.Value);
            Assert.Equal("Grabación revisada.\nCoincide la vestimenta.", sheetNotes.Text);

            sheetNotes.Text = "Revisado por Elena Soto.";
            Assert.Equal(sheetNotes.Text, cardNotes.Text);
            window.ViewModel.Report.Observations.Value = "Párrafo corregido en la hoja.";
            cardNotes.Text = "También se revisó el segundo fotograma.";
            Assert.Equal("Párrafo corregido en la hoja.", window.ViewModel.Report.Observations.Value);

            await window.ViewModel.LoadFileAsync(bench.CapturePath());
            Assert.Equal("", cardNotes.Text);
            Assert.False(sheetNotes.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }

        static TextBox NotesBox(Window owner) => owner.GetVisualDescendants().OfType<TextBox>()
            .Single(box => AutomationProperties.GetName(box) == "Añadir observaciones");
    });

    [Fact]
    public Task The_request_card_is_built_the_first_time_the_box_is_checked() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var window = new MainWindow(bench.Engine, bench.Settings);
        window.Show();
        Assert.Null(window.Solicitud.Content);

        window.ViewModel.IsWarrantNeeded = true;
        var card = Assert.IsType<WarrantCard>(window.Solicitud.Content);
        window.ViewModel.IsWarrantNeeded = false;
        window.ViewModel.IsWarrantNeeded = true;

        Assert.Same(card, window.Solicitud.Content);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_request_opens_in_a_window_of_its_own_and_only_one() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var window = new MainWindow(bench.Engine, bench.Settings);
        window.Show();
        window.ViewModel.IsWarrantNeeded = true;

        window.ButtonSaying("Ver solicitud").Press();
        window.ButtonSaying("Ver solicitud").Press();
        window.ButtonSaying("Ver informe").Press();

        var request = window.Opened<DocumentWindow>(shown => shown.DataContext == window.ViewModel.Warrant);
        var report = window.Opened<DocumentWindow>(shown => shown.DataContext == window.ViewModel.Report);
        Assert.IsType<WarrantPage>(request.Hoja.Child);
        Assert.IsType<ReportPage>(report.Hoja.Child);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task Saving_both_asks_over_the_window_for_what_they_lack() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var window = new MainWindow(bench.Engine, bench.Settings);
        window.Show();
        window.ViewModel.IsWarrantNeeded = true;

        window.ButtonSaying("Guardar los dos PDF…").Press();

        var dialog = window.Opened<MissingDataWindow>();
        Assert.Equal("Datos de los documentos", dialog.Title);
        Assert.False(dialog.ButtonSaying("Generar los dos documentos").IsEffectivelyEnabled);
        dialog.Close();
        Assert.Equal("Los dos documentos se generarán cuando tengan todos los datos.", window.ViewModel.Status);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task New_document_asks_before_discarding_and_leaves_the_window_clean() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var window = new MainWindow(bench.Engine, bench.Settings);
        window.Show();
        Assert.False(window.ButtonSaying("Nuevo documento").IsEffectivelyEnabled);
        await window.ViewModel.LoadFileAsync(bench.CapturePath());
        window.ViewModel.IsWarrantNeeded = true;
        window.ViewModel.Warrant.Facts = "Emboscada a dos agentes en Joshua Road.";

        window.ButtonSaying("Nuevo documento").Press();
        window.Opened<ConfirmWindow>().ButtonSaying("Empezar otro").Press();

        Assert.False(window.ButtonSaying("Nuevo documento").IsEffectivelyEnabled);
        Assert.Equal("", window.ViewModel.Warrant.Facts);
        Assert.Equal("", window.ViewModel.Name.Value);
        Assert.False(window.ViewModel.IsWarrantNeeded);
        Assert.False(window.Solicitud.IsEffectivelyVisible);
        window.Close();
    });
}
