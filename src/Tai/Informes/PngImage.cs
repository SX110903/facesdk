using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Tai.Informes;

internal static class PngImage
{
    public static void Save(BitmapSource image, string path) => File.WriteAllBytes(path, Encode(image));

    /// <summary>Copia la imagen con dos formatos: PNG para Discord y los navegadores, y bitmap para el resto.</summary>
    public static void CopyToClipboard(BitmapSource image)
    {
        var data = new DataObject();
        data.SetImage(image);
        data.SetData("PNG", new MemoryStream(Encode(image)));
        Clipboard.SetDataObject(data, copy: true);
    }

    private static byte[] Encode(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var png = new MemoryStream();
        encoder.Save(png);
        return png.ToArray();
    }
}
