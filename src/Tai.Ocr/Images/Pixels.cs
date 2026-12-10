using Tai.Core.Ocr;

namespace Tai.Ocr.Images;

/// <summary>Rectángulo en píxeles enteros de la imagen ya ampliada.</summary>
internal readonly record struct Area(int X, int Y, int Width, int Height)
{
    public static Area Of(Box box, double scale) =>
        new((int)Math.Round(box.X * scale), (int)Math.Round(box.Y * scale),
            (int)Math.Round(box.Width * scale), (int)Math.Round(box.Height * scale));
}

/// <summary>Píxeles BGRA de una imagen, con lo que hace falta para recortar y pegar trozos.</summary>
internal sealed class Pixels
{
    // Diferencia de brillo con el fondo a partir de la cual un píxel es trazo y no ruido.
    private const int InkContrast = 80;

    private readonly byte[] _bgra;
    private readonly int _width;
    private readonly int _height;

    public Pixels(byte[] bgra, int width, int height)
    {
        _bgra = bgra;
        _width = width;
        _height = height;
    }

    public int Width => _width;

    public int Height => _height;

    public static Pixels Blank(int width, int height) => new(new byte[width * height * 4], width, height);

    public int ColorAt(int x, int y)
    {
        x = Math.Max(0, Math.Min(_width - 1, x));
        y = Math.Max(0, Math.Min(_height - 1, y));
        return BitConverter.ToInt32(_bgra, ((y * _width) + x) * 4);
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

        const int Pad = 2;
        return new Area(left - Pad, rows[0] - Pad, right - left + 1 + (2 * Pad), rows[rows.Count - 1] - rows[0] + 1 + (2 * Pad));

        bool IsInk(int x, int y)
        {
            var color = ColorAt(x, y);
            return !IsRed(Red(color), Green(color), Blue(color)) && Math.Abs(Brightness(color) - background) > InkContrast;
        }
    }

    public void Fill(int color)
    {
        var bytes = BitConverter.GetBytes(color);
        for (var i = 0; i < _bgra.Length; i += 4)
        {
            Buffer.BlockCopy(bytes, 0, _bgra, i, 4);
        }
    }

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

            Buffer.BlockCopy(
                source._bgra, ((sourceY * source.Width) + from.X + left) * 4,
                _bgra, ((targetY * _width) + to.X + left) * 4,
                copyWidth * 4);
        }
    }

    /// <summary>Escala de grises de 8 bits, tal cual.</summary>
    public byte[] ToGray()
    {
        var gray = new byte[_width * _height];
        for (var i = 0; i < gray.Length; i++)
        {
            gray[i] = Luma(_bgra[(i * 4) + 2], _bgra[(i * 4) + 1], _bgra[i * 4]);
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
        var gray = new byte[_width * _height];
        var red = new bool[gray.Length];
        long total = 0;
        var counted = 0;

        for (var i = 0; i < gray.Length; i++)
        {
            int b = _bgra[i * 4], g = _bgra[(i * 4) + 1], r = _bgra[(i * 4) + 2];
            gray[i] = Luma(r, g, b);
            red[i] = IsRed(r, g, b);

            if (!red[i])
            {
                total += gray[i];
                counted++;
            }
        }

        var invert = total < 128L * Math.Max(1, counted);

        for (var i = 0; i < gray.Length; i++)
        {
            if (red[i])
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

    private static bool IsRed(int red, int green, int blue) => red > 120 && green * 2 < red && blue * 2 < red;

    private static byte Luma(int red, int green, int blue) => (byte)(((blue * 29) + (green * 150) + (red * 77)) >> 8);

    private static int Blue(int color) => color & 0xFF;

    private static int Green(int color) => (color >> 8) & 0xFF;

    private static int Red(int color) => (color >> 16) & 0xFF;

    private static int Brightness(int color) => Luma(Red(color), Green(color), Blue(color));
}
