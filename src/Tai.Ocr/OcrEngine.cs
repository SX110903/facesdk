using Tai.Core.Ocr;
using Tai.Ocr.Tesseract;

namespace Tai.Ocr;

/// <summary>
/// El OCR que lleva Tai dentro: Tesseract con el modelo de español, sin instalar nada en el
/// equipo. Se carga una vez y la instancia se reutiliza para todas las capturas.
/// </summary>
public static class OcrEngine
{
    private const string ModelResource = "Tai.Ocr.spa.traineddata";

    /// <exception cref="OcrUnavailableException">Si la biblioteca o el modelo no cargan.</exception>
    public static ITextRecognizer Load()
    {
        try
        {
            return new TesseractRecognizer(OpenEngine());
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new OcrUnavailableException(e);
        }
    }

    private static TesseractEngine OpenEngine()
    {
        using var model = typeof(OcrEngine).Assembly.GetManifestResourceStream(ModelResource)
            ?? throw new OcrUnavailableException();

        // El recurso ya está en memoria con la DLL y Tesseract se hace su propia copia al cargarlo:
        // se le da tal cual, sin pasarlo antes por un array que no serviría para nada más.
        if (model is UnmanagedMemoryStream inMemory)
        {
            unsafe
            {
                return TesseractEngine.Open(new ReadOnlySpan<byte>(inMemory.PositionPointer, checked((int)inMemory.Length)));
            }
        }

        var copy = new byte[model.Length];
        model.ReadExactly(copy);
        return TesseractEngine.Open(copy);
    }
}

/// <summary>El motor de OCR incluido en Tai no ha podido cargarse. El mensaje es para el usuario.</summary>
public sealed class OcrUnavailableException : Exception
{
    private const string DefaultMessage =
        "No se ha podido cargar el OCR que lleva Tai dentro. Vuelve a instalar Tai desde la última " +
        "versión publicada y, si sigue pasando, abre un issue con el informe de diagnóstico.";

    public OcrUnavailableException()
        : base(DefaultMessage)
    {
    }

    public OcrUnavailableException(string message)
        : base(message)
    {
    }

    public OcrUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal OcrUnavailableException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
