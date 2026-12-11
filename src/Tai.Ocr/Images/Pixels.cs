using SkiaSharp;
using Tai.Core.Ocr;

namespace Tai.Ocr.Images;

/// <summary>Rectángulo en píxeles enteros de la imagen ya ampliada.</summary>
internal readonly record struct Area(int X, int Y, int Width, int Height)
{
    public static Area Of(Box box, double scale) =>
        new((int)Math.Round(box.X * scale), (int)Math.Round(box.Y * scale),
            (int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale));

    public Area Inflate(int margin) => new(X - margin, Y - margin, Width + (2 * margin), Height + (2 * margin));

    /// <summary>
    /// La parte de una imagen de ese tamaño que se toca al leer este rectángulo. Lo que se sale
    /// se lee del borde (<see cref="Pixels.ColorAt"/>), así que nunca queda vacía: como poco, el
    /// borde más cercano.
    /// </summary>
    public Area Within(int width, int height)
    {
        var left = Math.Clamp(X, 0, width - 1);
        var top = Math.Clamp(Y, 0, height - 1);
        var right = Math.Clamp(X + Width, left + 1, width);
        var bottom = Math.Clamp(Y + Height, top + 1, height);
        return new Area(left, top, right - left, bottom - top);
    }
}

/// <summary>
/// Píxeles BGRA de una imagen, con lo que hace falta para recortar y pegar trozos. Se leen donde
/// los tiene Skia: una captura ampliada son decenas de megas y copiarla a un array costaba tiempo
/// y memoria en cada pasada.
/// </summary>
internal sealed class Pixels : IDisposable
{
    /// <summary>Margen que <see cref="LastInkGroup"/> deja alrededor del número.</summary>
    public const int InkPad = 2;

    // Diferencia de brillo con el fondo a partir de la cual un píxel es trazo y no ruido.
    private const int InkContrast = 80;

    private readonly SKBitmap _bitmap;
    private readonly IntPtr _address;
    private readonly int _width;
    private readonly int _height;

    /// <summary>Se queda con el bitmap, que tiene que ser BGRA sin relleno al final de las filas.</summary>
    public Pixels(SKBitmap bitmap)
    {
        if (bitmap.ColorType != SKColorType.Bgra8888 || bitmap.RowBytes != bitmap.Width * sizeof(int))
        {
            throw new ArgumentException("La imagen tiene que ser BGRA de 32 bits.", nameof(bitmap));
        }

        _bitmap = bitmap;
        _address = bitmap.GetPixels();
        _width = bitmap.Width;
        _height = bitmap.Height;
    }

    public int Width => _width;

    public int Height => _height;

    // Un píxel por entero: azul en el byte bajo, luego verde, rojo y alfa.
    private Span<int> Colors
    {
        get
        {
            unsafe
            {
                return new Span<int>((void*)_address, _width * _height);
            }
        }
    }

    /// <summary>Una imagen nueva del tamaño dado, con todo a cero.</summary>
    public static Pixels Blank(int width, int height) => new(Allocate(width, height));

    /// <summary>Reserva un bitmap BGRA a cero. Skia no toca la memoria hasta que se pinta en ella.</summary>
    public static SKBitmap Allocate(int width, int height)
    {
        var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul)))
        {
            bitmap.Dispose();
            throw new InvalidDataException("No hay memoria para una imagen de ese tamaño.");
        }

        return bitmap;
    }

    public void Dispose() => _bitmap.Dispose();

    public int ColorAt(int x, int y)
    {
        x = Math.Max(0, Math.Min(_width - 1, x));
        y = Math.Max(0, Math.Min(_height - 1, y));
        return Colors[(y * _width) + x];
    }

    /// <summary>
    /// El recuadro del último grupo de trazos de un recorte: el número de una fila, sin el
    /// icono rojo ni el hueco que lo separa de la etiqueta. Null si el recorte está vacío.
    /// </summary>
    public Area? LastInkGroup(Area area)
    {
        var background = Brightness(ColorAt(area.X, area.Y));
        var columns = Enumerable.Range(area.X, area.Width)
            .Select(x => Enumerable.Range(area.Y, area.Height).Any(y => IsInk(x, y)))
            .ToList();

        // Entre cifras hay uno o dos píxeles; entre el icono y el número, medio carácter.
        if (InkColumns.LastGroup(columns, area.Height / 5) is not { } group)
        {
            return null;
        }

        var left = area.X + group.Start;
        var right = area.X + group.End;
        var rows = Enumerable.Range(area.Y, area.Height)
            .Where(y => Enumerable.Range(left, right - left + 1).Any(x => IsInk(x, y)))
            .ToList();

        return new Area(left, rows[0], right - left + 1, rows[rows.Count - 1] - rows[0] + 1).Inflate(InkPad);

        bool IsInk(int x, int y)
        {
            var color = ColorAt(x, y);
            return !IsRed(Red(color), Green(color), Blue(color)) && Math.Abs(Brightness(color) - background) > InkContrast;
        }
    }

    public void Fill(int color) => Colors.Fill(color);

    /// <summary>Copia un rectángulo de otra imagen, recortando lo que se salga de cualquiera de las dos.</summary>
    public void CopyFrom(Pixels source, Area from, Area to)
    {
        var left = Math.Max(0, -from.X);
        var copyWidth = Math.Min(Math.Min(from.Width, to.Width), Math.Min(source.Width - from.X, _width - to.X)) - left;
        if (copyWidth <= 0)
        {
            return;
        }

        for (var row = 0; row < Math.Min(from.Height, to.Height); row++)
        {
            var sourceY = from.Y + row;
            var targetY = to.Y + row;
            if (sourceY < 0 || sourceY >= source.Height || targetY < 0 || targetY >= _height)
            {
                continue;
            }

            source.Colors.Slice((sourceY * source.Width) + from.X + left, copyWidth)
                .CopyTo(Colors.Slice((targetY * _width) + to.X + left, copyWidth));
        }
    }

    /// <summary>Escala de grises de 8 bits, tal cual.</summary>
    public byte[] ToGray()
    {
        var colors = Colors;
        var gray = new byte[colors.Length];
        for (var i = 0; i < colors.Length; i++)
        {
            gray[i] = (byte)Brightness(colors[i]);
        }

        return gray;
    }

    /// <summary>
    /// Escala de grises y, si la imagen es oscura como la del MDC, invertida para que el texto
    /// quede negro sobre blanco. El rojo de la ficha (la franja y el icono de alerta junto a
    /// los ByC y BOLO) se borra: el OCR confunde el icono con un 2.
    /// </summary>
    public byte[] ToDarkTextOnLight()
    {
        var colors = Colors;
        var gray = new byte[colors.Length];
        long total = 0;
        var counted = 0;

        for (var i = 0; i < colors.Length; i++)
        {
            var color = colors[i];
            gray[i] = (byte)Brightness(color);

            if (!IsRed(color))
            {
                total += gray[i];
                counted++;
            }
        }

        var invert = total < 128L * Math.Max(1, counted);

        for (var i = 0; i < colors.Length; i++)
        {
            if (IsRed(colors[i]))
            {
                gray[i] = 255;
            }
            else if (invert)
            {
                gray[i] = (byte)(255 - gray[i]);
            }
        }

        return gray;
    }

    private static bool IsRed(int color) => IsRed(Red(color), Green(color), Blue(color));

    private static bool IsRed(int red, int green, int blue) => red > 120 && green * 2 < red && blue * 2 < red;

    private static int Luma(int red, int green, int blue) => ((blue * 29) + (green * 150) + (red * 77)) >> 8;

    private static int Blue(int color) => color & 0xFF;

    private static int Green(int color) => (color >> 8) & 0xFF;

    private static int Red(int color) => (color >> 16) & 0xFF;

    private static int Brightness(int color) => Luma(Red(color), Green(color), Blue(color));
}
