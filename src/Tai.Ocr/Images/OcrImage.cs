using SkiaSharp;
using Tai.Core.Ocr;

namespace Tai.Ocr.Images;

/// <summary>
/// Una imagen en gris lista para Tesseract. Scale es cuánto se amplió, para devolver las
/// posiciones a la escala original; PageWidth y PageHeight, el tamaño de la página en esa
/// escala (la captura o la composición).
/// </summary>
internal sealed record PreparedImage(byte[] Gray, int Width, int Height, double Scale, double PageWidth, double PageHeight);

/// <summary>
/// Deja la captura como mejor la lee el OCR: ampliada para que la letra pequeña (el código
/// bajo la foto) tenga tamaño suficiente y, si se pide, en grises y con texto oscuro.
/// </summary>
internal static class OcrImage
{
    private const double PageUpscale = 2.0;
    private const double CompositeUpscale = 3.0;

    // Por encima de esto, la captura ampliada gastaría demasiada memoria.
    private const double MaxDecodedSide = 6000;

    // Cúbico y nítido: con filtros más suaves Tesseract pierde algún valor de la tabla.
    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.CatmullRom);

    public static PreparedImage Prepare(byte[] data, ImagePreparation preparation)
    {
        var decoded = Decode(data, PageUpscale);
        var gray = preparation == ImagePreparation.HighContrast ? decoded.Pixels.ToDarkTextOnLight() : decoded.Pixels.ToGray();

        return new PreparedImage(gray, decoded.Pixels.Width, decoded.Pixels.Height, decoded.Scale, decoded.OriginalWidth, decoded.OriginalHeight);
    }

    public static PreparedImage Compose(byte[] data, Composite composite)
    {
        var decoded = Decode(data, CompositeUpscale);
        var scale = decoded.Scale;
        var target = Pixels.Blank((int)Math.Ceiling(composite.Width * scale), (int)Math.Ceiling(composite.Height * scale));

        // El fondo se toma de una esquina del primer recorte, que siempre es fondo de la ficha.
        var corner = composite.Pieces[0].Source;
        target.Fill(decoded.Pixels.ColorAt((int)(corner.X * scale), (int)(corner.Y * scale)));

        foreach (var piece in composite.Pieces)
        {
            var from = Area.Of(piece.Source, scale);
            var to = Area.Of(piece.Target, scale);

            if (piece.FitToInk && decoded.Pixels.LastInkGroup(from) is { } ink)
            {
                to = new Area(to.X, to.Y + (ink.Y - from.Y), ink.Width, ink.Height);
                from = ink;
            }

            target.CopyFrom(decoded.Pixels, from, to);
        }

        return new PreparedImage(target.ToDarkTextOnLight(), target.Width, target.Height, scale, composite.Width, composite.Height);
    }

    private static (Pixels Pixels, double Scale, int OriginalWidth, int OriginalHeight) Decode(byte[] data, double upscale)
    {
        using var decoded = Decode(data);
        var scale = Math.Min(upscale, MaxDecodedSide / Math.Max(decoded.Width, decoded.Height));
        var width = Math.Max(1, (int)(decoded.Width * scale));
        var height = Math.Max(1, (int)(decoded.Height * scale));

        using var scaled = decoded.Resize(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), Sampling)
            ?? throw new InvalidDataException("No se ha podido ampliar la imagen.");

        return (new Pixels(scaled.Bytes, width, height), scale, decoded.Width, decoded.Height);
    }

    private static SKBitmap Decode(byte[] data)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(data))
            ?? throw new InvalidDataException("No se ha podido decodificar la imagen.");

        return SKBitmap.Decode(codec, codec.Info.WithColorType(SKColorType.Bgra8888).WithAlphaType(SKAlphaType.Premul))
            ?? throw new InvalidDataException("No se ha podido decodificar la imagen.");
    }
}
