using Tai.Core.Ocr;

namespace Tai.App.Ocr;

/// <summary>
/// Hasta que el motor incluido llegue a esta rama no hay nada que pueda leer. Al unirlas,
/// <c>App</c> pasa a cargar <c>Tai.Ocr.OcrEngine.Load()</c> y este archivo se borra.
/// </summary>
internal static class MissingEngine
{
    public static ITextRecognizer Load() => throw new OcrUnavailableException();
}

internal sealed class OcrUnavailableException()
    : Exception("El motor de lectura no está disponible en esta instalación.");
