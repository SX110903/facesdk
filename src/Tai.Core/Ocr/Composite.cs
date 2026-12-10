namespace Tai.Core.Ocr;

/// <summary>
/// Un trozo de la captura (Source) y dónde va en la imagen compuesta (Target). Con FitToInk
/// solo se copia el último grupo de trazos del trozo (el número, sin el icono ni el hueco que
/// lo separa de su etiqueta) y se pega contra el borde izquierdo de Target.
/// </summary>
public sealed record CompositePiece(Box Source, Box Target, bool FitToInk = false);

/// <summary>
/// Una imagen nueva hecha con trozos de la captura. Sirve para volver a leer cosas que el OCR
/// pierde sueltas, como un "0" solo al final de una fila: pegado a su etiqueta se lee bien.
/// </summary>
public sealed class Composite(IEnumerable<CompositePiece> pieces, double width, double height)
{
    public IReadOnlyList<CompositePiece> Pieces { get; } = pieces.ToList();

    public double Width { get; } = width;

    public double Height { get; } = height;
}
