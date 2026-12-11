using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Tai.App.Informes;

/// <summary>
/// El informe como PDF de una sola página, con la misma imagen que se copia o se guarda como PNG,
/// para que lo que se entrega sea idéntico sea cual sea el formato. La página mide lo que mide el informe.
/// </summary>
internal static class ReportPdf
{
    // La página se diseñó a 96 píxeles por pulgada; el PDF se mide en puntos, 72 por pulgada.
    private const float PointsPerPixel = 72f / 96f;

    public static void Write(Bitmap image, Stream destination)
    {
        using var picture = Decode(image);
        var width = (float)image.Size.Width * PointsPerPixel;
        var height = (float)image.Size.Height * PointsPerPixel;
        var now = DateTime.Now;

        using var document = SKDocument.CreatePdf(destination, new SKDocumentPdfMetadata
        {
            Title = "Informe Técnico TI",
            Creator = "Tai",
            Creation = now,
            Modified = now,
        });
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High };
        using var page = document.BeginPage(width, height);
        page.DrawImage(picture, SKRect.Create(width, height), paint);
        document.EndPage();
        document.Close();
    }

    private static SKImage Decode(Bitmap image)
    {
        using var png = new MemoryStream();
        image.Save(png);
        png.Position = 0;
        return SKImage.FromEncodedData(png) ?? throw new IOException("No se ha podido preparar la imagen del informe.");
    }
}
