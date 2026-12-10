using System.Runtime.InteropServices.WindowsRuntime;
using Tai.Core.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Tai.Ocr;

internal sealed class PreparedImage(SoftwareBitmap bitmap, double scale) : IDisposable
{
    public SoftwareBitmap Bitmap { get; } = bitmap;

    /// <summary>Cuánto se ha ampliado; para devolver las posiciones a la escala original.</summary>
    public double Scale { get; } = scale;

    public void Dispose() => Bitmap.Dispose();
}

/// <summary>
/// Deja la captura como mejor la lee el OCR: ampliada para que la letra pequeña (el código
/// bajo la foto) tenga tamaño suficiente y, si se pide, en grises y con texto oscuro.
/// </summary>
internal static class OcrImage
{
    private const double PageUpscale = 2.0;
    internal static double CompositeUpscale = 3.0;
    internal static bool CompositeInvert = true;
    internal static bool CompositeThreshold;

    // Por encima de esto, decodificar la captura ampliada gastaría demasiada memoria.
    private const double MaxDecodedSide = 6000;

    public static async Task<(PreparedImage Image, uint Width, uint Height)> PrepareAsync(
        byte[] data, ImagePreparation preparation, uint maxDimension, CancellationToken cancellationToken)
    {
        var decoded = await DecodeAsync(
                data,
                (width, height) => new[]
                {
                    PageUpscale,
                    (double)maxDimension / Math.Max(width, height),
                    MaxDecodedSide / Math.Max(width, height),
                }.Min(),
                cancellationToken)
            .ConfigureAwait(false);

        if (preparation == ImagePreparation.HighContrast)
        {
            ToDarkTextOnLight(decoded.Pixels.Bgra);
        }

        return (new PreparedImage(decoded.Pixels.ToBitmap(), decoded.Scale), decoded.OriginalWidth, decoded.OriginalHeight);
    }

    public static async Task<PreparedImage> ComposeAsync(
        byte[] data, Composite composite, uint maxDimension, CancellationToken cancellationToken)
    {
        var decoded = await DecodeAsync(
                data,
                (width, height) => new[]
                {
                    CompositeUpscale,
                    maxDimension / Math.Max(composite.Width, composite.Height),
                    MaxDecodedSide / Math.Max(width, height),
                }.Min(),
                cancellationToken)
            .ConfigureAwait(false);

        var scale = decoded.Scale;
        var width = (int)Math.Ceiling(composite.Width * scale);
        var height = (int)Math.Ceiling(composite.Height * scale);
        var target = new Pixels(new byte[width * height * 4], width, height);

        // El fondo se toma de una esquina del primer recorte, que siempre es fondo de la ficha.
        var corner = composite.Pieces[0].Source;
        target.Fill(decoded.Pixels.ColorAt((int)(corner.X * scale), (int)(corner.Y * scale)));

        foreach (var piece in composite.Pieces)
        {
            target.CopyFrom(decoded.Pixels, Scaled(piece.Source, scale), Scaled(piece.Target, scale));
        }

        if (CompositeInvert)
        {
            ToDarkTextOnLight(target.Bgra);
        }

        if (CompositeThreshold)
        {
            for (var i = 0; i < target.Bgra.Length; i += 4)
            {
                var v = target.Bgra[i] < 160 ? (byte)0 : (byte)255;
                target.Bgra[i] = v; target.Bgra[i + 1] = v; target.Bgra[i + 2] = v;
            }
        }

        return new PreparedImage(target.ToBitmap(), scale);
    }

    private static async Task<(Pixels Pixels, double Scale, uint OriginalWidth, uint OriginalHeight)> DecodeAsync(
        byte[] data, Func<uint, uint, double> scaleFor, CancellationToken cancellationToken)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(data.AsBuffer()).AsTask(cancellationToken).ConfigureAwait(false);
        stream.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(cancellationToken).ConfigureAwait(false);
        var scale = scaleFor(decoder.PixelWidth, decoder.PixelHeight);
        var width = Math.Max(1u, (uint)(decoder.PixelWidth * scale));
        var height = Math.Max(1u, (uint)(decoder.PixelHeight * scale));

        var transform = new BitmapTransform
        {
            ScaledWidth = width,
            ScaledHeight = height,
            InterpolationMode = BitmapInterpolationMode.Fant,
        };

        var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage)
            .AsTask(cancellationToken)
            .ConfigureAwait(false);

        var pixels = new Pixels(pixelData.DetachPixelData(), (int)width, (int)height);
        return (pixels, scale, decoder.PixelWidth, decoder.PixelHeight);
    }

    private static (int X, int Y, int Width, int Height) Scaled(Box box, double scale) =>
        ((int)Math.Round(box.X * scale), (int)Math.Round(box.Y * scale),
         (int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale));

    /// <summary>
    /// Pasa a escala de grises y, si la imagen es oscura como la del MDC, invierte para que el
    /// texto quede negro sobre blanco. El rojo de la ficha (la franja y el icono de alerta junto
    /// a los ByC y BOLO) se borra: el OCR confunde el icono con un 2.
    /// </summary>
    private static void ToDarkTextOnLight(byte[] bgra)
    {
        long total = 0;
        var counted = 0;

        for (var i = 0; i < bgra.Length; i += 4)
        {
            int blue = bgra[i], green = bgra[i + 1], red = bgra[i + 2];
            var isRed = red > 120 && green * 2 < red && blue * 2 < red;

            var luma = (byte)(((blue * 29) + (green * 150) + (red * 77)) >> 8);
            bgra[i] = luma;
            bgra[i + 3] = isRed ? (byte)0 : (byte)255;

            if (!isRed)
            {
                total += luma;
                counted++;
            }
        }

        var invert = total < 128L * Math.Max(1, counted);

        for (var i = 0; i < bgra.Length; i += 4)
        {
            var value = bgra[i];
            if (bgra[i + 3] == 0)
            {
                value = 255;
            }
            else if (invert)
            {
                value = (byte)(255 - value);
            }

            bgra[i] = value;
            bgra[i + 1] = value;
            bgra[i + 2] = value;
            bgra[i + 3] = 255;
        }
    }

    private sealed class Pixels(byte[] bgra, int width, int height)
    {
        public byte[] Bgra { get; } = bgra;

        public int Width => width;

        public int Height => height;

        public int ColorAt(int x, int y)
        {
            x = Math.Max(0, Math.Min(width - 1, x));
            y = Math.Max(0, Math.Min(height - 1, y));
            return BitConverter.ToInt32(Bgra, ((y * width) + x) * 4);
        }

        public void Fill(int color)
        {
            var bytes = BitConverter.GetBytes(color);
            for (var i = 0; i < Bgra.Length; i += 4)
            {
                System.Buffer.BlockCopy(bytes, 0, Bgra, i, 4);
            }
        }

        /// <summary>Copia un rectángulo de otra imagen del mismo tamaño de píxel, recortando lo que se salga.</summary>
        public void CopyFrom(Pixels source, (int X, int Y, int Width, int Height) from, (int X, int Y, int Width, int Height) to)
        {
            var left = Math.Max(0, -from.X);
            var copyWidth = Math.Min(Math.Min(from.Width, to.Width), Math.Min(source.Width - from.X, width - to.X)) - left;
            if (copyWidth <= 0)
            {
                return;
            }

            for (var row = 0; row < Math.Min(from.Height, to.Height); row++)
            {
                var sourceY = from.Y + row;
                var targetY = to.Y + row;
                if (sourceY < 0 || sourceY >= source.Height || targetY < 0 || targetY >= height)
                {
                    continue;
                }

                System.Buffer.BlockCopy(
                    source.Bgra, ((sourceY * source.Width) + from.X + left) * 4,
                    Bgra, ((targetY * width) + to.X + left) * 4,
                    copyWidth * 4);
            }
        }

        public SoftwareBitmap ToBitmap() =>
            SoftwareBitmap.CreateCopyFromBuffer(Bgra.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
    }
}
