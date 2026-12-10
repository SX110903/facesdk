using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Tai.App.Input;

namespace Tai.App.Platform;

/// <summary>El portapapeles del sistema a través de la ventana que lo usa.</summary>
internal sealed class AvaloniaClipboard(TopLevel owner) : IClipboardAccess
{
    private IClipboard Clipboard => owner.Clipboard ?? throw new InvalidOperationException("La ventana no tiene portapapeles.");

    public Task SetTextAsync(string text) => Clipboard.SetTextAsync(text);

    public async Task SetImageAsync(Bitmap image)
    {
        await Clipboard.SetBitmapAsync(image).ConfigureAwait(true);

        // Windows solo prepara cada formato cuando alguien lo pide. Con esto quedan ya en el
        // sistema y la imagen sigue disponible aunque se cierre Tai.
        await Clipboard.FlushAsync().ConfigureAwait(true);
    }

    public async Task<byte[]?> GetImageAsync()
    {
        using var data = await Clipboard.TryGetDataAsync().ConfigureAwait(true);
        if (data is null)
        {
            return null;
        }

        if (data.Formats.Contains(DataFormat.File) && await data.TryGetFilesAsync().ConfigureAwait(true) is [{ } file, ..])
        {
            var path = file.TryGetLocalPath();
            return path is not null && CaptureSource.IsSupportedFile(path) ? CaptureSource.FromFile(path) : null;
        }

        if (data.Formats.Contains(DataFormat.Bitmap) && await data.TryGetBitmapAsync().ConfigureAwait(true) is { } bitmap)
        {
            using (bitmap)
            {
                CaptureSource.CheckSize(bitmap.PixelSize.Width, bitmap.PixelSize.Height);
                return PixelImage.From(bitmap).MakeOpaque().ToPng();
            }
        }

        return null;
    }

    public Task<bool> HasImageAsync() => AskAsync(formats => formats.Contains(DataFormat.Bitmap) || formats.Contains(DataFormat.File));

    public Task<bool> HasTextAsync() => AskAsync(formats => formats.Contains(DataFormat.Text));

    // El portapapeles es de todos y a veces otro programa lo tiene abierto justo en ese momento.
    private async Task<bool> AskAsync(Func<IReadOnlyList<DataFormat>, bool> question)
    {
        try
        {
            return question(await Clipboard.GetDataFormatsAsync().ConfigureAwait(true));
        }
        catch (ExternalException)
        {
            return false;
        }
    }
}
