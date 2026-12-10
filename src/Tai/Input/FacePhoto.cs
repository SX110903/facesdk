using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tai.Core.Ocr;

namespace Tai.Input;

/// <summary>Recorta la foto de la ficha para pegarla en el informe.</summary>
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
    public static BitmapSource Crop(byte[] capture, Box estimate)
    {
        BitmapSource image;
        using (var stream = new MemoryStream(capture, writable: false))
        {
            image = BitmapFrame.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
        }

        var margin = estimate.Width * 0.15;
        var area = Clamp(new Box(estimate.X - margin, estimate.Y - margin, estimate.Width + 2 * margin, estimate.Height + margin), image);
        var photo = FindPhoto(image, area, estimate) ?? Clamp(estimate, image);

        var crop = new CroppedBitmap(image, photo);
        crop.Freeze();
        return crop;
    }

    /// <summary>Copia la foto con dos formatos: PNG para los navegadores y bitmap para el resto.</summary>
    public static void CopyToClipboard(BitmapSource photo)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(photo));
        var png = new MemoryStream();
        encoder.Save(png);

        var data = new DataObject();
        data.SetImage(photo);
        data.SetData("PNG", png);
        Clipboard.SetDataObject(data, copy: true);
    }

    private static Int32Rect? FindPhoto(BitmapSource image, Int32Rect area, Box estimate)
    {
        if (area.Width < 8 || area.Height < 8)
        {
            return null;
        }

        var stride = area.Width * 4;
        var pixels = new byte[stride * area.Height];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(area, pixels, stride, 0);

        // La esquina de abajo a la izquierda queda entre la foto y el nombre: es fondo.
        var background = Brightness(pixels, ((area.Height - 1) * stride) + 0);
        bool IsPhoto(int x, int y) => Math.Abs(Brightness(pixels, (y * stride) + (x * 4)) - background) > Contrast;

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

        return new Int32Rect(area.X + h.Start, area.Y + v.Start, h.End - h.Start + 1, v.End - v.Start + 1);
    }

    private static int Brightness(byte[] bgra, int i) => ((bgra[i] * 29) + (bgra[i + 1] * 150) + (bgra[i + 2] * 77)) >> 8;

    private static Int32Rect Clamp(Box box, BitmapSource image)
    {
        var left = (int)Math.Max(0, box.X);
        var top = (int)Math.Max(0, box.Y);
        var right = (int)Math.Min(image.PixelWidth, box.Right);
        var bottom = (int)Math.Min(image.PixelHeight, box.Bottom);
        return new Int32Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }
}
