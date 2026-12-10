using Tai.Core.Ocr;

namespace Tai.Core.Fichas;

/// <summary>
/// Lee una captura en hasta tres pasadas. La primera, con la imagen en alto contraste, lee
/// casi todo. Si faltan números de la tabla, se leen sus filas por separado. Si aún falta
/// algo, se repite con la imagen original y se completan los huecos.
/// </summary>
public sealed class CaptureReader(ITextRecognizer recognizer)
{
    public async Task<FichaReading> ReadAsync(byte[] image, CancellationToken cancellationToken = default)
    {
        var reading = await ReadAsync(image, ImagePreparation.HighContrast, cancellationToken).ConfigureAwait(false);
        reading = await RetryRowsAsync(image, reading, cancellationToken).ConfigureAwait(false);

        if (reading.IsComplete)
        {
            return reading;
        }

        var original = await ReadAsync(image, ImagePreparation.Original, cancellationToken).ConfigureAwait(false);
        return reading.CompleteWith(original);
    }

    private async Task<FichaReading> ReadAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken)
    {
        var page = await recognizer.RecognizeAsync(image, preparation, cancellationToken).ConfigureAwait(false);
        return FichaReader.Read(page);
    }

    private async Task<FichaReading> RetryRowsAsync(byte[] image, FichaReading reading, CancellationToken cancellationToken)
    {
        var rows = reading.RowsToRetry;
        if (rows.Count == 0)
        {
            return reading;
        }

        var composite = RowStitcher.Compose(rows);
        var page = await recognizer.RecognizeCompositeAsync(image, composite, cancellationToken).ConfigureAwait(false);
        return reading.WithRetriedNumbers(RowStitcher.ReadNumbers(page, composite, rows));
    }
}
