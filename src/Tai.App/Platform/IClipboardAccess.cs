using Avalonia.Media.Imaging;

namespace Tai.App.Platform;

/// <summary>
/// Lo que los modelos necesitan del portapapeles. La ventana lo cumple con el de Avalonia y
/// los tests con uno en memoria.
/// </summary>
internal interface IClipboardAccess
{
    Task SetTextAsync(string text);

    /// <summary>Deja la imagen en todos los formatos que entienda el sistema (PNG y bitmap en Windows).</summary>
    Task SetImageAsync(Bitmap image);

    /// <summary>La imagen del portapapeles en PNG, o null si no hay ninguna.</summary>
    Task<byte[]?> GetImageAsync();

    Task<bool> HasImageAsync();

    Task<bool> HasTextAsync();
}
