using Avalonia.Input;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;

namespace Tai.App.Tests;

public class DocumentWindowTests
{
    [Fact]
    public Task Shows_the_report_and_the_request_each_on_its_own_page() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        var report = new DocumentWindow(bench.Report, bench.Clipboard);
        var request = new DocumentWindow(bench.Warrant, bench.Clipboard);

        Assert.IsType<ReportPage>(report.Hoja.Child);
        Assert.Equal("Informe Técnico TI", report.Title);
        Assert.IsType<WarrantPage>(request.Hoja.Child);
        Assert.Equal("Solicitud de Orden de Busca y Captura", request.Title);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Only_the_document_with_a_photo_takes_a_dropped_image() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        var report = new DocumentWindow(bench.Report, bench.Clipboard);
        var request = new DocumentWindow(bench.Warrant, bench.Clipboard);

        Assert.True(DragDrop.GetAllowDrop(report));
        Assert.False(DragDrop.GetAllowDrop(request));
        return Task.CompletedTask;
    });
}
