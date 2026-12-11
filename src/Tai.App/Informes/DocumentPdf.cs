using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Tai.App.Informes;

/// <summary>
/// Un documento como PDF de una sola página, con la misma imagen que se copia o se guarda como PNG,
/// para que lo que se entrega sea idéntico sea cual sea el formato. La página mide lo que mide el documento.
/// </summary>
internal static class DocumentPdf
{
    // La página se diseñó a 96 píxeles por pulgada; el PDF se mide en puntos, 72 por pulgada.
    private const float PointsPerPixel = 72f / 96f;

    public static void Write(Bitmap image, Stream destination, string title)
    {
        using var picture = ToSkia(image);
        var width = (float)image.Size.Width * PointsPerPixel;
        var height = (float)image.Size.Height * PointsPerPixel;
        var now = DateTime.Now;

        // Sobre los valores de fábrica de Skia: sin ellos la calidad vale 0, y una imagen sin nada
        // translúcido se guardaría como JPEG de la peor calidad. La página se libraba por su marco.
        using var document = SKDocument.CreatePdf(destination, SKDocumentPdfMetadata.Default with
        {
            Title = title,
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

    /// <summary>
    /// Los píxeles pasan a Skia tal cual. Codificarlos en PNG para decodificarlos acto seguido, que
    /// es el camino corto, tardaba el triple y dejaba la imagen decodificada en la caché de Skia.
    /// </summary>
    private static SKImage ToSkia(Bitmap image)
    {
        // BGRA premultiplicado es como deja Avalonia lo que dibuja, en Windows y en Linux.
        if (image.Format != PixelFormats.Bgra8888 || image.AlphaFormat != AlphaFormat.Premul)
        {
            return Reencoded(image);
        }

        var size = image.PixelSize;
        using var pixels = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
        image.CopyPixels(new PixelRect(size), pixels.GetPixels(), pixels.ByteCount, pixels.RowBytes);

        // Ya no se va a tocar: así la imagen comparte estos píxeles en vez de copiarlos otra vez.
        pixels.SetImmutable();
        return SKImage.FromBitmap(pixels);
    }

    // Para una imagen en cualquier otro formato: más lento, pero Skia la entiende venga como venga.
    private static SKImage Reencoded(Bitmap image)
    {
        using var png = new MemoryStream();
        image.Save(png);
        png.Position = 0;
        return SKImage.FromEncodedData(png) ?? throw new IOException("No se ha podido preparar la imagen del documento.");
    }
}
