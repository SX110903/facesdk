namespace Tai.Core.Ocr;

/// <summary>Palabras contiguas de un mismo renglón: una etiqueta, un valor o un título.</summary>
internal sealed class Phrase
{
    private readonly List<OcrWord> _words = [];

    public Phrase(OcrWord first)
    {
        _words.Add(first);
        Bounds = first.Bounds;
    }

    public Box Bounds { get; private set; }

    public string Text => string.Join(" ", _words.Select(w => w.Text));

    public string Key => TextKey.From(Text);

    public IReadOnlyList<OcrWord> Words => _words;

    public void Add(OcrWord word)
    {
        _words.Add(word);
        Bounds = Bounds.Union(word.Bounds);
    }

    public bool SharesRowWith(Phrase other)
    {
        var height = Math.Max(Bounds.Height, other.Bounds.Height);
        return Math.Abs(Bounds.CenterY - other.Bounds.CenterY) <= height * 0.6;
    }

    public override string ToString() => Text;
}

/// <summary>
/// Junta las palabras sueltas del OCR en frases. Dos palabras van juntas si están en el
/// mismo renglón y el hueco entre ellas es como mucho un espacio normal. Así una etiqueta
/// y su valor, que en la ficha están en extremos opuestos, quedan separados.
/// </summary>
internal static class PhraseGrouper
{
    private const double MaxGapInHeights = 1.2;
    private const double MinVerticalOverlap = 0.5;

    public static IReadOnlyList<Phrase> Group(OcrPage page)
    {
        var phrases = new List<Phrase>();

        foreach (var word in page.Words.OrderBy(w => w.Bounds.X))
        {
            var target = phrases
                .Where(p => Continues(p, word))
                .OrderBy(p => word.Bounds.X - p.Bounds.Right)
                .FirstOrDefault();

            if (target is null)
            {
                phrases.Add(new Phrase(word));
            }
            else
            {
                target.Add(word);
            }
        }

        return phrases;
    }

    private static bool Continues(Phrase phrase, OcrWord word)
    {
        var last = phrase.Words[phrase.Words.Count - 1].Bounds;
        var next = word.Bounds;
        var height = Math.Max(last.Height, next.Height);
        var gap = next.X - last.Right;

        var overlap = Math.Min(last.Bottom, next.Bottom) - Math.Max(last.Y, next.Y);
        var sameRow = overlap >= Math.Min(last.Height, next.Height) * MinVerticalOverlap;

        return sameRow && gap >= -height * 0.3 && gap <= height * MaxGapInHeights;
    }
}
