using Tai.Core.Ocr;

namespace Tai.App.Ocr;

/// <summary>Un motor que no carga, para probar cómo lo cuenta la app.</summary>
internal static class MissingEngine
{
    public static ITextRecognizer Load() => throw new InvalidOperationException("El motor de lectura no está disponible en esta instalación.");
}
