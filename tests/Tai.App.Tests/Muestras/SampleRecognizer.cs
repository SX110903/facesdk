using Tai.Core.Ocr;
using Tai.Core.Tests;

namespace Tai.App.Tests.Muestras;

/// <summary>Un motor de lectura que devuelve siempre la misma página, venga la imagen que venga.</summary>
internal sealed class SampleRecognizer(MdcCapture capture) : ITextRecognizer
{
    public int Calls { get; private set; }

    /// <summary>Si se pone, ninguna lectura termina antes que ella: para probar qué pasa con una a medias.</summary>
    public Task? Gate { get; set; }

    public async Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken)
    {
        Calls++;
        if (Gate is { } gate)
        {
            await gate.ConfigureAwait(false);
        }

        return capture.ToPage();
    }

    public Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken) =>
        Task.FromResult(new OcrPage([], composite.Width, composite.Height));
}
