using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tai.Input;

internal sealed class InvalidCaptureException(string message) : Exception(message);

/// <summary>De dónde puede venir una captura: un archivo o el portapapeles.</summary>
internal static class CaptureSource
{
    public const long MaxBytes = 20 * 1024 * 1024;

    // Una ficha entera a 4K ronda los 8 megapíxeles; esto deja margen de sobra.
    private const long MaxPixels = 40_000_000;
    private const int MaxAspectRatio = 20;

    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"];

    public static string FileFilter => "Imágenes|" + string.Join(";", Extensions.Select(e => "*" + e));

    public static bool IsSupportedFile(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static byte[] FromFile(string path)
    {
        if (!IsSupportedFile(path))
        {
            throw new InvalidCaptureException("Ese archivo no es una imagen que Tai sepa leer (PNG, JPG, BMP, GIF o TIFF).");
        }

        var file = new FileInfo(path);
        if (!file.Exists)
        {
            throw new InvalidCaptureException("El archivo ya no existe.");
        }

        if (file.Length > MaxBytes)
        {
            throw new InvalidCaptureException("La imagen pasa de 20 MB. Recorta solo la ficha y vuelve a probar.");
        }

        return Checked(File.ReadAllBytes(path));
    }

    /// <summary>La imagen del portapapeles en PNG, o null si no hay ninguna.</summary>
    public static byte[]? FromClipboard()
    {
        var data = Clipboard.GetDataObject();
        if (data is null)
        {
            return null;
        }

        // Recortes de Windows 11 y navegadores dejan un PNG tal cual: es lo más fiel.
        if (data.GetDataPresent("PNG") && data.GetData("PNG") is MemoryStream png)
        {
            return png.Length <= MaxBytes ? Checked(png.ToArray()) : throw new InvalidCaptureException("La imagen pasa de 20 MB.");
        }

        if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
        {
            return IsSupportedFile(files[0]) ? FromFile(files[0]) : null;
        }

        if (data.GetDataPresent(DataFormats.Bitmap) && Clipboard.GetImage() is { } bitmap)
        {
            CheckSize(bitmap.PixelWidth, bitmap.PixelHeight);
            return ToPng(bitmap);
        }

        return null;
    }

    public static bool ClipboardHasImage() => AskClipboard(() =>
    {
        var data = Clipboard.GetDataObject();
        return data is not null
            && (data.GetDataPresent("PNG")
                || data.GetDataPresent(DataFormats.Bitmap)
                || (data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && IsSupportedFile(files[0])));
    });

    public static bool ClipboardHasText() => AskClipboard(Clipboard.ContainsText);

    public static (int Width, int Height) SizeOf(byte[] image)
    {
        using var stream = new MemoryStream(image, writable: false);
        var frame = BitmapDecoder
            .Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None)
            .Frames[0];

        return (frame.PixelWidth, frame.PixelHeight);
    }

    // Se mira el tamaño antes de nada: una imagen enorme o muy alargada no es una ficha y
    // ampliarla para el OCR se comería la memoria.
    private static byte[] Checked(byte[] image)
    {
        var (width, height) = SizeOf(image);
        CheckSize(width, height);
        return image;
    }

    private static void CheckSize(int width, int height)
    {
        if ((long)width * height > MaxPixels || Math.Max(width, height) > (long)MaxAspectRatio * Math.Min(width, height))
        {
            throw new InvalidCaptureException("Esa imagen es demasiado grande o alargada para ser una ficha. Recorta solo la ventana del MDC.");
        }
    }

    // El portapapeles es de todos y a veces otro programa lo tiene abierto justo en ese momento.
    private static bool AskClipboard(Func<bool> question)
    {
        try
        {
            return question();
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    // Algunos programas dejan el canal alfa a cero en el bitmap del portapapeles y la imagen
    // sale negra. Convertir a Bgr32 descarta ese canal.
    private static byte[] ToPng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bitmap, PixelFormats.Bgr32, null, 0)));

        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }
}
