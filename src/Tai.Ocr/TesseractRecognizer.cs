using Tai.Core.Ocr;
using Tai.Ocr.Images;
using Tai.Ocr.Tesseract;

namespace Tai.Ocr;

/// <summary>
/// El OCR de Tai sobre Tesseract. Cada lectura va al pool de hilos y pasan de una en una por
/// el motor, así que se puede compartir una instancia y llamarla desde donde haga falta.
/// </summary>
internal sealed class TesseractRecognizer(TesseractEngine engine) : ITextRecognizer, IDisposable
{
    private readonly SemaphoreSlim _turn = new(1, 1);

    public Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken) =>
        Task.Run(() => Read(OcrImage.Prepare(image, preparation), PageSegmentation.SparseText, cancellationToken), cancellationToken);

    public Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken) =>
        Task.Run(() => Read(OcrImage.Compose(image, composite), PageSegmentation.SingleBlock, cancellationToken), cancellationToken);

    public void Dispose()
    {
        engine.Dispose();
        _turn.Dispose();
    }

    private OcrPage Read(PreparedImage prepared, PageSegmentation segmentation, CancellationToken cancellationToken)
    {
        _turn.Wait(cancellationToken);
        try
        {
            var words = engine.Recognize(prepared, segmentation)
                .Select(word => new OcrWord(word.Text, Unscale(word.Bounds, prepared.Scale)));

            return new OcrPage(words, prepared.PageWidth, prepared.PageHeight);
        }
        finally
        {
            _turn.Release();
        }
    }

    private static Box Unscale(Area area, double scale) =>
        new(area.X / scale, area.Y / scale, area.Width / scale, area.Height / scale);
}
