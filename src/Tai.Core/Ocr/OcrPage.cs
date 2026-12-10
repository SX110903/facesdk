namespace Tai.Core.Ocr;

/// <summary>Rectángulo en píxeles de la imagen original, origen arriba a la izquierda.</summary>
public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public double CenterX => X + Width / 2;

    public double CenterY => Y + Height / 2;

    public Box Union(Box other)
    {
        var x = Math.Min(X, other.X);
        var y = Math.Min(Y, other.Y);
        return new Box(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
    }
}

public sealed record OcrWord(string Text, Box Bounds);

/// <summary>Lo que devuelve un motor de OCR, reducido a palabras con su posición.</summary>
public sealed class OcrPage
{
    public static readonly OcrPage Empty = new([], 0, 0);

    public OcrPage(IEnumerable<OcrWord> words, double width, double height)
    {
        Words = words.Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        Width = width;
        Height = height;
    }

    public IReadOnlyList<OcrWord> Words { get; }

    public double Width { get; }

    public double Height { get; }
}
