using Avalonia.Media.Imaging;

namespace Tai.App.Platform;

/// <summary>Para el modo diagnóstico, que no copia nada ni lee nada de nadie.</summary>
internal sealed class NoClipboard : IClipboardAccess
{
    public Task SetTextAsync(string text) => Task.CompletedTask;

    public Task SetImageAsync(Bitmap image) => Task.CompletedTask;

    public Task<byte[]?> GetImageAsync() => Task.FromResult<byte[]?>(null);

    public Task<bool> HasImageAsync() => Task.FromResult(false);

    public Task<bool> HasTextAsync() => Task.FromResult(false);
}
