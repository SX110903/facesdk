using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using Tai.App.Input;
using Tai.App.Tests.Muestras;

namespace Tai.App.Tests;

public class PixelImageTests
{
    // Algunos programas dejan el alfa a cero en lo que copian: la captura tiene que llegar igual al lector.
    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public Task A_pasted_image_reaches_the_reader_with_its_colours_whatever_its_alpha(byte alpha) => Ui.RunAsync(() =>
    {
        byte[] bgra = [10, 20, 30, alpha, 200, 150, 100, alpha, 0, 0, 0, alpha, 255, 255, 255, alpha];
        using var pasted = new WriteableBitmap(new PixelSize(2, 2), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using (var pixels = pasted.Lock())
        {
            Marshal.Copy(bgra, 0, pixels.Address, bgra.Length);
        }

        var png = PixelImage.From(pasted).ToOpaquePng();

        using var read = SKBitmap.Decode(png);
        Assert.Equal(SKAlphaType.Opaque, read.AlphaType);
        Assert.Equal([new SKColor(30, 20, 10), new SKColor(100, 150, 200), SKColors.Black, SKColors.White], read.Pixels);
        return Task.CompletedTask;
    });
}
