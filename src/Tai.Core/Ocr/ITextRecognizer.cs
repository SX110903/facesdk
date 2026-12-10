namespace Tai.Core.Ocr;

/// <summary>
/// Cómo se prepara la imagen antes del OCR. La ficha del MDC es texto claro sobre fondo
/// oscuro, y los motores de OCR leen mejor texto oscuro sobre fondo claro.
/// </summary>
public enum ImagePreparation
{
    HighContrast,
    Original,
}

public interface ITextRecognizer
{
    Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken);

    /// <summary>
    /// Monta la imagen compuesta con trozos de <paramref name="image"/>, la lee en alto
    /// contraste y devuelve las palabras con posiciones dentro de la composición.
    /// </summary>
    Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken);
}
