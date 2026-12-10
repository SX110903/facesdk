using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using Tai.App.Platform;

namespace Tai.App.Tests.Muestras;

/// <summary>Un portapapeles en memoria: guarda lo último copiado y puede simular que está ocupado.</summary>
internal sealed class FakeClipboard : IClipboardAccess
{
    public string? Text { get; private set; }

    public Bitmap? Image { get; private set; }

    /// <summary>Lo que devolverá PegarAsync, como PNG. Null para un portapapeles sin imagen.</summary>
    public byte[]? ImageToPaste { get; set; }

    public bool Busy { get; set; }

    public Task SetTextAsync(string text)
    {
        Check();
        Text = text;
        return Task.CompletedTask;
    }

    public Task SetImageAsync(Bitmap image)
    {
        Check();
        Image = image;
        return Task.CompletedTask;
    }

    public Task<byte[]?> GetImageAsync() => Task.FromResult(ImageToPaste);

    public Task<bool> HasImageAsync() => Task.FromResult(ImageToPaste is not null);

    public Task<bool> HasTextAsync() => Task.FromResult(Text is not null);

    private void Check()
    {
        if (Busy)
        {
            throw new BusyClipboardException();
        }
    }

    // Lo que lanza el portapapeles de Windows cuando otra aplicación lo tiene abierto.
    private sealed class BusyClipboardException() : ExternalException("Portapapeles ocupado.");
}
