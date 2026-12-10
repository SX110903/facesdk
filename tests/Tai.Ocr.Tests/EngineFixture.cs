using Tai.Core.Fichas;
using Tai.Core.Ocr;

namespace Tai.Ocr.Tests;

/// <summary>El motor se carga una vez para todos los tests, como hace la app.</summary>
public sealed class EngineFixture : IDisposable
{
    public ITextRecognizer Recognizer { get; } = OcrEngine.Load();

    public CaptureReader Reader => new(Recognizer);

    public Task<FichaReading> ReadAsync(byte[] image) => Reader.ReadAsync(image, TestContext.Current.CancellationToken);

    public void Dispose() => (Recognizer as IDisposable)?.Dispose();
}
