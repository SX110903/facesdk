using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;
using Tai.Core.Fichas;

namespace Tai.App.Tests;

public class DocumentPdfTests
{
    [Fact]
    public Task Writes_one_page_the_size_of_the_report() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(new Ficha { Name = "Marta Ibáñez", Code = "#ZT4R", Sex = Sex.Female, Age = 31 });
        using var image = DocumentImage.Render(bench.Report);
        using var pdf = new MemoryStream();

        DocumentPdf.Write(image, pdf, bench.Report.Title);

        var text = Encoding.Latin1.GetString(pdf.ToArray());
        Assert.StartsWith("%PDF-1.", text, StringComparison.Ordinal);
        Assert.Contains("%%EOF", text, StringComparison.Ordinal);
        Assert.Contains("/Count 1", text, StringComparison.Ordinal);
        // Skia redondea la página a puntos enteros: 794 px a 96 ppp son 595,5 puntos, el ancho de un A4.
        Assert.Contains("/MediaBox [0 0 596 ", text, StringComparison.Ordinal);
        Assert.InRange(pdf.Length, 20_000, 3_000_000);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_documents_are_drawn_in_the_format_the_pdf_takes_as_it_is() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        using var image = DocumentImage.Render(bench.Report);

        // Con cualquier otro formato el PDF saldría igual, pero pasando antes por PNG, que tarda el triple.
        Assert.Equal(PixelFormats.Bgra8888, image.Format);
        Assert.Equal(AlphaFormat.Premul, image.AlphaFormat);
        return Task.CompletedTask;
    });

    // Con el rojo y el azul cambiados de sitio, o con la imagen guardada como JPEG, el PDF seguiría
    // siendo válido: hay que mirar los colores. BGRA es el formato que se pasa tal cual; RGBA, uno
    // de los que van por PNG.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Keeps_the_colours_of_the_image(bool bgra) => Ui.RunAsync(() =>
    {
        (byte Red, byte Green, byte Blue)[] colours = [(255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 255)];
        using var image = OneRowOf(colours, bgra);
        using var pdf = new MemoryStream();

        DocumentPdf.Write(image, pdf, "Colores");

        Assert.Equal(colours.SelectMany(c => new[] { c.Red, c.Green, c.Blue }), EmbeddedRgb(pdf.ToArray()));
        return Task.CompletedTask;
    });

    private static WriteableBitmap OneRowOf((byte Red, byte Green, byte Blue)[] colours, bool bgra)
    {
        var bytes = colours
            .SelectMany(c => bgra ? new byte[] { c.Blue, c.Green, c.Red, 255 } : [c.Red, c.Green, c.Blue, 255])
            .ToArray();
        var image = new WriteableBitmap(
            new PixelSize(colours.Length, 1), new Vector(96, 96), bgra ? PixelFormats.Bgra8888 : PixelFormats.Rgba8888, AlphaFormat.Premul);

        using var pixels = image.Lock();
        Marshal.Copy(bytes, 0, pixels.Address, bytes.Length);
        return image;
    }

    // Skia mete la imagen en el PDF como RGB comprimido con zlib.
    private static byte[] EmbeddedRgb(byte[] pdf)
    {
        var header = Regex.Match(Encoding.Latin1.GetString(pdf), @"/ColorSpace /DeviceRGB\b.*?/Length (\d+)>> stream\n", RegexOptions.Singleline);
        Assert.True(header.Success, "El PDF no lleva la imagen en color.");

        var length = int.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
        using var packed = new MemoryStream(pdf, header.Index + header.Length, length);
        using var unpacked = new ZLibStream(packed, CompressionMode.Decompress);
        using var rgb = new MemoryStream();
        unpacked.CopyTo(rgb);
        return rgb.ToArray();
    }
}
