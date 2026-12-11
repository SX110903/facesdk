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

    // Ampliar es lo más caro de preparar una página y cada franja se calcula por su cuenta:
    // se reparten entre los núcleos. Por debajo de esta altura no compensa.
    private const int MinBandHeight = 64;

    private const string EnlargeFailed = "No se ha podido ampliar la imagen.";

    public static PreparedImage Prepare(byte[] data, ImagePreparation preparation)
    {
        using var capture = Decode(data);
        var scale = ScaleFor(capture, PageUpscale);
        using var enlarged = Enlarge(capture, scale, parts: null);
        var gray = preparation == ImagePreparation.HighContrast ? enlarged.ToDarkTextOnLight() : enlarged.ToGray();

        return new PreparedImage(gray, enlarged.Width, enlarged.Height, scale, capture.Width, capture.Height);
    }

    public static PreparedImage Compose(byte[] data, Composite composite)
    {
        using var capture = Decode(data);
        var scale = ScaleFor(capture, CompositeUpscale);
        var sources = composite.Pieces.Select(piece => Area.Of(piece.Source, scale)).ToList();

        // De la captura ampliada solo hacen falta los recortes, con el margen que deja LastInkGroup
        // alrededor del número: ampliarla entera era casi todo el tiempo de esta pasada.
        using var enlarged = Enlarge(capture, scale, sources.Select(source => source.Inflate(Pixels.InkPad)));
        using var target = Pixels.Blank((int)Math.Ceiling(composite.Width * scale), (int)Math.Ceiling(composite.Height * scale));

        // El fondo se toma de una esquina del primer recorte, que siempre es fondo de la ficha.
        var corner = composite.Pieces[0].Source;
        target.Fill(enlarged.ColorAt((int)(corner.X * scale), (int)(corner.Y * scale)));

        for (var i = 0; i < sources.Count; i++)
        {
            var from = sources[i];
            var to = Area.Of(composite.Pieces[i].Target, scale);

            if (composite.Pieces[i].FitToInk && enlarged.LastInkGroup(from) is { } ink)
            {
                to = new Area(to.X, to.Y + (ink.Y - from.Y), ink.Width, ink.Height);
                from = ink;
            }

            target.CopyFrom(enlarged, from, to);
        }

        return new PreparedImage(target.ToDarkTextOnLight(), target.Width, target.Height, scale, composite.Width, composite.Height);
    }

    private static double ScaleFor(SKBitmap capture, double upscale) =>
        Math.Min(upscale, MaxDecodedSide / Math.Max(capture.Width, capture.Height));

    /// <summary>
    /// La captura ampliada con el filtro cúbico de Skia, el nítido: con filtros más suaves
    /// Tesseract pierde algún valor de la tabla. Si se dan <paramref name="parts"/>, solo se
    /// calculan esas zonas y el resto de la imagen se queda a cero, sin llegar a ocupar memoria.
    /// </summary>
    private static Pixels Enlarge(SKBitmap capture, double scale, IEnumerable<Area>? parts)
    {
        var width = Math.Max(1, (int)(capture.Width * scale));
        var height = Math.Max(1, (int)(capture.Height * scale));
        var enlarged = Pixels.Allocate(width, height);
        try
        {
            // Lo mismo que hace SKBitmap.Resize por dentro, píxel a píxel, pero eligiendo qué zona se pinta.
            using var sampler = SKShader.CreateBitmap(
                capture, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
                SKMatrix.CreateScale((float)width / capture.Width, (float)height / capture.Height))
                ?? throw new InvalidDataException(EnlargeFailed);

            if (parts is null)
            {
                var bands = Math.Clamp(height / MinBandHeight, 1, Environment.ProcessorCount);
                Parallel.For(0, bands, band =>
                {
                    var top = (int)((long)height * band / bands);
                    var bottom = (int)((long)height * (band + 1) / bands);
                    Paint(enlarged, sampler, new Area(0, top, width, bottom - top));
                });
            }
            else
            {
                foreach (var part in parts)
                {
                    Paint(enlarged, sampler, part.Within(width, height));
                }
            }

            return new Pixels(enlarged);
        }
        catch
        {
            enlarged.Dispose();
            throw;
        }
    }

    // Cada llamada pinta con su propia vista de la imagen: así varias a la vez no comparten nada
    // de Skia más que la memoria de los píxeles, y cada una escribe en su zona.
    private static void Paint(SKBitmap enlarged, SKShader sampler, Area area)
    {
        using var view = new SKBitmap();
        if (!view.InstallPixels(enlarged.Info, enlarged.GetPixels(), enlarged.RowBytes))
        {
            throw new InvalidDataException(EnlargeFailed);
        }

        using var canvas = new SKCanvas(view);
        using var paint = new SKPaint { Shader = sampler, FilterQuality = SKFilterQuality.High, BlendMode = SKBlendMode.Src };
        canvas.DrawRect(SKRect.Create(area.X, area.Y, area.Width, area.Height), paint);
    }

    private static SKBitmap Decode(byte[] data)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(data))
            ?? throw new InvalidDataException("No se ha podido decodificar la imagen.");

        var capture = SKBitmap.Decode(codec, codec.Info.WithColorType(SKColorType.Bgra8888).WithAlphaType(SKAlphaType.Premul))
            ?? throw new InvalidDataException("No se ha podido decodificar la imagen.");

        // No se va a tocar: así Skia la usa de origen al ampliar sin copiarla antes.
        capture.SetImmutable();
        return capture;
    }
}
