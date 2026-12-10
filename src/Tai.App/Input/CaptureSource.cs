namespace Tai.App.Input;

internal sealed class InvalidCaptureException(string message) : Exception(message);

/// <summary>Qué imágenes acepta Tai y con qué límites, vengan de un archivo o del portapapeles.</summary>
internal static class CaptureSource
{
    public const long MaxBytes = 20 * 1024 * 1024;

    // Una ficha entera a 4K ronda los 8 megapíxeles; esto deja margen de sobra.
    private const long MaxPixels = 40_000_000;
    private const int MaxAspectRatio = 20;

    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp"];

    public static IReadOnlyList<string> FilePatterns { get; } = Extensions.Select(e => "*" + e).ToList();

    public static bool IsSupportedFile(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static byte[] FromFile(string path)
    {
        if (!IsSupportedFile(path))
        {
            throw new InvalidCaptureException("Ese archivo no es una imagen que Tai sepa leer (PNG, JPG, BMP, GIF o WEBP).");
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

    public static (int Width, int Height) SizeOf(byte[] image) =>
        ImageHeader.TryReadSize(image)
        ?? throw new InvalidCaptureException("Esa imagen no se puede leer. Prueba con una captura en PNG o JPG.");

    /// <summary>Se mira el tamaño antes de nada: una imagen enorme o muy alargada no es una ficha.</summary>
    public static byte[] Checked(byte[] image)
    {
        if (image.LongLength > MaxBytes)
        {
            throw new InvalidCaptureException("La imagen pasa de 20 MB. Recorta solo la ficha y vuelve a probar.");
        }

        var (width, height) = SizeOf(image);
        CheckSize(width, height);
        return image;
    }

    public static void CheckSize(int width, int height)
    {
        if (width <= 0 || height <= 0
            || (long)width * height > MaxPixels
            || Math.Max(width, height) > (long)MaxAspectRatio * Math.Min(width, height))
        {
            throw new InvalidCaptureException("Esa imagen es demasiado grande o alargada para ser una ficha. Recorta solo la ventana del MDC.");
        }
    }
}
