using Avalonia;
using Avalonia.Media.Imaging;
using Tai.Core.Ocr;

namespace Tai.App.Input;

/// <summary>Recorta la foto de la ficha para el informe.</summary>
internal static class FacePhoto
{
    // Diferencia de brillo con el fondo de la ficha a partir de la cual un píxel es de la foto.
    private const int Contrast = 24;

    // Parte de una fila o columna que tiene que ser foto para contar como tal.
    private const double Filled = 0.3;

    /// <summary>
    /// El lector solo sabe dónde cae la foto más o menos. Aquí se busca alrededor el bloque
    /// que se distingue del fondo y que contiene el centro de esa estimación; si no aparece,
    /// se recorta la estimación tal cual.
    /// </summary>
    public static Bitmap Crop(byte[] capture, Box estimate)
    {
        using var stream = new MemoryStream(capture, writable: false);
        using var image = new Bitmap(stream);

        var margin = estimate.Width * 0.15;
        var area = Clamp(new Box(estimate.X - margin, estimate.Y - margin, estimate.Width + (2 * margin), estimate.Height + margin), image.PixelSize);
        var pixels = PixelImage.From(image, area);
        var photo = FindPhoto(pixels, area, estimate) ?? Clamp(estimate, image.PixelSize);

        return pixels.Crop(photo.Translate(-(PixelVector)area.Position)).ToBitmap();
    }

    private static PixelRect? FindPhoto(PixelImage pixels, PixelRect area, Box estimate)
    {
        if (area.Width < 8 || area.Height < 8)
        {
            return null;
        }

        // La esquina de abajo a la izquierda queda entre la foto y el nombre: es fondo.
        var background = pixels.Brightness(0, area.Height - 1);
        bool IsPhoto(int x, int y) => Math.Abs(pixels.Brightness(x, y) - background) > Contrast;

        var rows = Enumerable.Range(0, area.Height)
            .Select(y => Enumerable.Range(0, area.Width).Count(x => IsPhoto(x, y)) > area.Width * Filled)
            .ToList();
        var columns = Enumerable.Range(0, area.Width)
            .Select(x => Enumerable.Range(0, area.Height).Count(y => IsPhoto(x, y)) > area.Height * Filled)
            .ToList();

        var gap = (int)(estimate.Width * 0.05);
        var vertical = InkColumns.GroupAround(rows, (int)(estimate.CenterY - area.Y), gap);
        var horizontal = InkColumns.GroupAround(columns, (int)(estimate.CenterX - area.X), gap);
        if (vertical is not { } v || horizontal is not { } h || (h.End - h.Start) < estimate.Width * 0.5)
        {
            return null;
        }

        return new PixelRect(area.X + h.Start, area.Y + v.Start, h.End - h.Start + 1, v.End - v.Start + 1);
    }

    private static PixelRect Clamp(Box box, PixelSize image)
    {
        var left = (int)Math.Max(0, box.X);
        var top = (int)Math.Max(0, box.Y);
        var right = (int)Math.Min(image.Width, box.Right);
        var bottom = (int)Math.Min(image.Height, box.Bottom);
        return new PixelRect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }
}
