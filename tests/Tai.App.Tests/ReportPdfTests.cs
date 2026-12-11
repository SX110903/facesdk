using System.Text;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;
using Tai.Core.Fichas;

namespace Tai.App.Tests;

public class ReportPdfTests
{
    [Fact]
    public Task Writes_one_page_the_size_of_the_report() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(new Ficha { Name = "Marta Ibáñez", Code = "#ZT4R", Sex = Sex.Female, Age = 31 });
        using var image = ReportImage.Render(bench.Report);
        using var pdf = new MemoryStream();

        ReportPdf.Write(image, pdf);

        var text = Encoding.Latin1.GetString(pdf.ToArray());
        Assert.StartsWith("%PDF-1.", text, StringComparison.Ordinal);
        Assert.Contains("%%EOF", text, StringComparison.Ordinal);
        Assert.Contains("/Count 1", text, StringComparison.Ordinal);
        // Skia redondea la página a puntos enteros: 794 px a 96 ppp son 595,5 puntos, el ancho de un A4.
        Assert.Contains("/MediaBox [0 0 596 ", text, StringComparison.Ordinal);
        Assert.InRange(pdf.Length, 20_000, 3_000_000);
        return Task.CompletedTask;
    });
}
