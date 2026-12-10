using System.IO;
using System.Runtime.InteropServices;
using Tai.Core.Ocr;
using Windows.Globalization;
using Windows.Media.Ocr;
using OcrWord = Tai.Core.Ocr.OcrWord;
using WinRect = Windows.Foundation.Rect;

namespace Tai.Ocr;

/// <summary>El OCR que trae Windows 10 y 11. Funciona sin conexión y no hay que instalar nada.</summary>
internal sealed class WindowsOcr : ITextRecognizer
{
    private readonly OcrEngine? _engine = CreateEngine();

    public bool IsAvailable => _engine is not null;

    public string LanguageName => _engine?.RecognizerLanguage.DisplayName ?? "ninguno";

    public static IEnumerable<Language> InstalledLanguages => OcrEngine.AvailableRecognizerLanguages;

    public async Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken)
    {
        var (prepared, width, height) = await OcrImage
            .PrepareAsync(image, preparation, OcrEngine.MaxImageDimension, cancellationToken)
            .ConfigureAwait(false);

        using (prepared)
        {
            return new OcrPage(await RecognizeAsync(prepared, cancellationToken).ConfigureAwait(false), width, height);
        }
    }

    public async Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken)
    {
        using var prepared = await OcrImage
            .ComposeAsync(image, composite, OcrEngine.MaxImageDimension, cancellationToken)
            .ConfigureAwait(false);

        return new OcrPage(await RecognizeAsync(prepared, cancellationToken).ConfigureAwait(false), composite.Width, composite.Height);
    }

    private async Task<IEnumerable<OcrWord>> RecognizeAsync(PreparedImage prepared, CancellationToken cancellationToken)
    {
        var engine = _engine ?? throw new OcrUnavailableException();
        var result = await engine.RecognizeAsync(prepared.Bitmap).AsTask(cancellationToken).ConfigureAwait(false);

        return result.Lines
            .SelectMany(line => line.Words)
            .Select(word => new OcrWord(word.Text, Unscale(word.BoundingRect, prepared.Scale)))
            .ToList();
    }

    // Las etiquetas de la ficha llevan tildes, así que el español es la mejor opción si está.
    // En sistemas sin el OCR de Windows se devuelve null y la ventana explica qué falta.
    private static OcrEngine? CreateEngine()
    {
        try
        {
            var spanish = OcrEngine.AvailableRecognizerLanguages
                .FirstOrDefault(l => l.LanguageTag.StartsWith("es", StringComparison.OrdinalIgnoreCase));

            return spanish is null
                ? OcrEngine.TryCreateFromUserProfileLanguages()
                : OcrEngine.TryCreateFromLanguage(spanish);
        }
        catch (Exception e) when (e is COMException or TypeLoadException or FileNotFoundException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static Box Unscale(WinRect rect, double scale) =>
        new(rect.X / scale, rect.Y / scale, rect.Width / scale, rect.Height / scale);
}

internal sealed class OcrUnavailableException : Exception
{
    public OcrUnavailableException()
        : base("Windows no tiene ningún idioma con OCR instalado. Añade Español o English en " +
               "Configuración > Hora e idioma > Idioma y vuelve a abrir Tai.")
    {
    }
}
