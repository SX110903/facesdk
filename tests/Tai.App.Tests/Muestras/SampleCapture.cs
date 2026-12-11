using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Tai.App.Tests.Muestras;

/// <summary>
/// Una imagen con las medidas de la ficha simulada (1185x433): fondo oscuro del MDC, la franja
/// clara de la cabecera y un rectángulo claro donde va la foto, apoyado sobre el nombre. Basta
/// para que el recorte de la foto tenga algo que encontrar.
/// </summary>
internal static class SampleCapture
{
    public const int Width = 1185;
    public const int Height = 433;
    public const int PhotoWidth = 230;

    private const int PhotoBottom = 360;
    private const int HeaderHeight = 57;
    private const int HeaderGap = 30;

    /// <summary>Solo en el hilo de interfaz: codificar PNG necesita la plataforma gráfica.</summary>
    public static byte[] Png(int photoHeight = 230)
    {
        var photo = new PixelRect(88, PhotoBottom - photoHeight, PhotoWidth, photoHeight);
        var header = new PixelRect(0, photo.Y - HeaderGap - HeaderHeight, Width, HeaderHeight);
        using var bitmap = new WriteableBitmap(new PixelSize(Width, Height), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using (var buffer = bitmap.Lock())
        {
            var row = new byte[buffer.RowBytes];
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var shade = (byte)(Inside(photo, x, y) || Inside(header, x, y) ? 200 : 30);
                    row[x * 4] = shade;
                    row[(x * 4) + 1] = shade;
                    row[(x * 4) + 2] = shade;
                    row[(x * 4) + 3] = 255;
                }

                Marshal.Copy(row, 0, buffer.Address + (y * buffer.RowBytes), row.Length);
            }
        }

        using var png = new MemoryStream();
        bitmap.Save(png);
        return png.ToArray();
    }

    // PixelRect.Contains cuenta el borde derecho y el de abajo; aquí el rectángulo mide justo lo que dice.
    private static bool Inside(PixelRect rect, int x, int y) => x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;

    public static string WriteTo(string directory, int photoHeight = 230)
    {
        var path = Path.Combine(directory, "ficha.png");
        File.WriteAllBytes(path, Png(photoHeight));
        return path;
    }
}
