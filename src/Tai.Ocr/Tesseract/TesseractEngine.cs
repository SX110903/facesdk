using System.Runtime.InteropServices;
using Tai.Ocr.Images;

namespace Tai.Ocr.Tesseract;

/// <summary>Cómo le decimos a Tesseract que está repartido el texto.</summary>
internal enum PageSegmentation
{
    /// <summary>Un bloque de texto en renglones, como la imagen compuesta.</summary>
    SingleBlock = 6,

    /// <summary>Texto suelto por toda la imagen, como la ficha.</summary>
    SparseText = 11,
}

internal sealed record RecognizedWord(string Text, Area Bounds);

/// <summary>
/// Una instancia de Tesseract con el modelo cargado. No admite dos lecturas a la vez; de eso se
/// encarga quien la usa.
/// </summary>
internal sealed class TesseractEngine : IDisposable
{
    private readonly TesseractHandle _handle;

    private TesseractEngine(TesseractHandle handle)
    {
        _handle = handle;
    }

    public static TesseractEngine Open(ReadOnlySpan<byte> model)
    {
        var handle = NativeMethods.TessBaseAPICreate();
        try
        {
            if (NativeMethods.TessBaseAPIInit5(handle, model, model.Length, "spa", NativeMethods.LstmOnly, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero, 0, 0) != 0)
            {
                throw new OcrUnavailableException();
            }

            // Las imágenes llegan sin resolución y Tesseract avisaría en cada lectura. 70 es lo
            // que asume él mismo en ese caso; con la captura ya ampliada va bien. Solo se tocan
            // parámetros de esta instancia: los globales no se pueden cambiar con otra en uso.
            NativeMethods.TessBaseAPISetVariable(handle, "user_defined_dpi", "70");
            return new TesseractEngine(handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Lee una imagen en gris de 8 bits. Las posiciones son píxeles de esa imagen.</summary>
    public List<RecognizedWord> Recognize(PreparedImage image, PageSegmentation segmentation)
    {
        NativeMethods.TessBaseAPISetPageSegMode(_handle, (int)segmentation);
        NativeMethods.TessBaseAPISetImage(_handle, image.Gray, image.Width, image.Height, 1, image.Width);
        try
        {
            if (NativeMethods.TessBaseAPIRecognize(_handle, IntPtr.Zero) != 0)
            {
                return [];
            }

            return ReadWords();
        }
        finally
        {
            // Suelta la imagen y el resultado; el modelo se queda cargado.
            NativeMethods.TessBaseAPIClear(_handle);
        }
    }

    public void Dispose() => _handle.Dispose();

    private List<RecognizedWord> ReadWords()
    {
        var words = new List<RecognizedWord>();
        var iterator = NativeMethods.TessBaseAPIGetIterator(_handle);
        if (iterator == IntPtr.Zero)
        {
            return words;
        }

        try
        {
            var page = NativeMethods.TessResultIteratorGetPageIterator(iterator);
            do
            {
                var text = TextAt(iterator);
                if (text.Length > 0
                    && NativeMethods.TessPageIteratorBoundingBox(page, NativeMethods.WordLevel, out var left, out var top, out var right, out var bottom) != 0)
                {
                    words.Add(new RecognizedWord(text, new Area(left, top, right - left, bottom - top)));
                }
            }
            while (NativeMethods.TessPageIteratorNext(page, NativeMethods.WordLevel) != 0);
        }
        finally
        {
            NativeMethods.TessResultIteratorDelete(iterator);
        }

        return words;
    }

    private static string TextAt(IntPtr iterator)
    {
        var text = NativeMethods.TessResultIteratorGetUTF8Text(iterator, NativeMethods.WordLevel);
        if (text == IntPtr.Zero)
        {
            return string.Empty;
        }

        try
        {
            return Marshal.PtrToStringUTF8(text)?.Trim() ?? string.Empty;
        }
        finally
        {
            NativeMethods.TessDeleteText(text);
        }
    }
}
