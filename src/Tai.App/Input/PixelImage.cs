using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Tai.App.Input;

/// <summary>Los píxeles de una imagen en BGRA, para mirarlos y recortarlos: un Bitmap no los deja ver.</summary>
internal sealed class PixelImage
{
    private const int BytesPerPixel = 4;
    private static readonly Vector ScreenDpi = new(96, 96);

    // Un solo filtro y la compresión más rápida. Con el PNG de fábrica de Skia, pasar una captura
    // pegada al lector tardaba unos 80 ms; así son 10, pesa un 10 % más y se decodifica antes.
    private static readonly SKPngEncoderOptions QuickPng = new(SKPngEncoderFilterFlags.Sub, zLibLevel: 1);

    private readonly byte[] _bgra;

    private PixelImage(byte[] bgra, int width, int height)
    {
        _bgra = bgra;
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }

    public static PixelImage From(Bitmap bitmap) => From(bitmap, new PixelRect(bitmap.PixelSize));

    /// <summary>Copia solo el trozo indicado, que tiene que caer dentro de la imagen.</summary>
    public static PixelImage From(Bitmap bitmap, PixelRect area)
    {
        if (bitmap.Format != PixelFormats.Bgra8888)
        {
            return Transcoded(bitmap).Crop(area);
        }

        var stride = area.Width * BytesPerPixel;
        var bgra = new byte[stride * area.Height];
        var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(area, handle.AddrOfPinnedObject(), bgra.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        return new PixelImage(bgra, area.Width, area.Height);
    }

    public int Brightness(int x, int y)
    {
        var i = ((y * Width) + x) * BytesPerPixel;
        return ((_bgra[i] * 29) + (_bgra[i + 1] * 150) + (_bgra[i + 2] * 77)) >> 8;
    }

    public PixelImage Crop(PixelRect rect)
    {
        var stride = rect.Width * BytesPerPixel;
        var bgra = new byte[stride * rect.Height];
        for (var row = 0; row < rect.Height; row++)
        {
            Buffer.BlockCopy(_bgra, (((rect.Y + row) * Width) + rect.X) * BytesPerPixel, bgra, row * stride, stride);
        }

        return new PixelImage(bgra, rect.Width, rect.Height);
    }

    public Bitmap ToBitmap()
    {
        var bitmap = new WriteableBitmap(new PixelSize(Width, Height), ScreenDpi, PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using var buffer = bitmap.Lock();
        var stride = Width * BytesPerPixel;
        for (var row = 0; row < Height; row++)
        {
            Marshal.Copy(_bgra, row * stride, buffer.Address + (row * buffer.RowBytes), stride);
        }

        return bitmap;
    }

    /// <summary>
    /// La imagen en PNG y sin transparencia, que es como la recibe el lector. Algunos programas
    /// dejan el canal alfa a cero en el bitmap del portapapeles y la imagen saldría negra; una
    /// captura de pantalla nunca es transparente, así que el alfa ni se mira. El PNG solo sirve
    /// para llevarla en memoria: se comprime lo justo.
    /// </summary>
    public byte[] ToOpaquePng()
    {
        var handle = GCHandle.Alloc(_bgra, GCHandleType.Pinned);
        try
        {
            var info = new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            using var pixels = new SKPixmap(info, handle.AddrOfPinnedObject(), Width * BytesPerPixel);
            using var png = pixels.Encode(QuickPng) ?? throw new InvalidCaptureException("Esa imagen no se puede leer. Prueba con una captura en PNG o JPG.");
            return png.ToArray();
        }
        finally
        {
            handle.Free();
        }
    }

    private static PixelImage Transcoded(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        using var copy = new WriteableBitmap(size, ScreenDpi, PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using var buffer = copy.Lock();
        bitmap.CopyPixels(buffer, AlphaFormat.Unpremul);

        var stride = size.Width * BytesPerPixel;
        var bgra = new byte[stride * size.Height];
        for (var row = 0; row < size.Height; row++)
        {
            Marshal.Copy(buffer.Address + (row * buffer.RowBytes), bgra, row * stride, stride);
        }

        return new PixelImage(bgra, size.Width, size.Height);
    }
}
