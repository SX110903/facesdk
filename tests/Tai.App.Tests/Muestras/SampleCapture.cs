using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Tai.App.Tests.Muestras;

/// <summary>
/// Una imagen con las medidas de la ficha simulada (1185x433): fondo oscuro del MDC y un
/// rectángulo claro donde va la foto. Basta para que el recorte de la foto tenga algo que encontrar.
/// </summary>
internal static class SampleCapture
{
    public const int Width = 1185;
    public const int Height = 433;

    private static readonly PixelRect PhotoArea = new(88, 130, 230, 230);

    /// <summary>Solo en el hilo de interfaz: codificar PNG necesita la plataforma gráfica.</summary>
    public static byte[] Png()
    {
        using var bitmap = new WriteableBitmap(new PixelSize(Width, Height), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using (var buffer = bitmap.Lock())
        {
            var row = new byte[buffer.RowBytes];
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var inPhoto = PhotoArea.Contains(new PixelPoint(x, y));
                    var shade = (byte)(inPhoto ? 200 : 30);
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

    public static string WriteTo(string directory)
    {
        var path = Path.Combine(directory, "ficha.png");
        File.WriteAllBytes(path, Png());
        return path;
    }
}
