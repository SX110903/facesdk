using Tai.Core.Ocr;

namespace Tai.Core.Fichas;

/// <summary>
/// Saca los datos de la Ficha Gubernamental a partir del OCR de una captura.
/// </summary>
/// <remarks>
/// La ficha tiene dos columnas. A la izquierda, la foto con el nombre y el código debajo.
/// A la derecha, una tabla de etiqueta y valor. No se depende de cómo agrupe el motor las
/// líneas: se buscan las etiquetas y, para cada una, el texto que está en su mismo renglón
/// más a la derecha.
/// </remarks>
public static class FichaReader
{
    private static readonly LabelSpec[] Labels =
    [
        new(FichaField.Code, "identificacion"),
        new(FichaField.Sex, "genero"),
        new(FichaField.Residence, "residencia"),
        new(FichaField.Age, "edad"),
        new(FichaField.Ethnicity, "raza"),
        new(FichaField.ActiveByC, "byc", "activos"),
        new(FichaField.Bolos, "bolo", "relacionados"),
        new(FichaField.Arrests, "arrestos"),
    ];

    private static readonly FichaField[] NumericFields =
        [FichaField.Age, FichaField.ActiveByC, FichaField.Bolos, FichaField.Arrests];

    private static readonly string[] Headings =
        ["mobile data computer", "ficha gubernamental", "informacion personal", "editar ficha"];

    // Cuánto puede separarse una etiqueta de la columna, en alturas de letra. Da margen por
    // si el OCR pierde la primera palabra ("ByC", "Nº").
    private const double MaxLabelDrift = 4;

    public static FichaReading Read(OcrPage page)
    {
        var phrases = PhraseGrouper.Group(page);
        var labels = FindLabels(phrases);
        var doubts = new List<ReadingNote>();

        var ficha = new Ficha
        {
            Sex = ReadSex(labels, phrases, doubts),
            Age = ReadAge(labels, phrases, doubts),
            Ethnicity = ReadText(FichaField.Ethnicity, labels, phrases) is { } ethnicity
                ? OcrValues.Ethnicity(ethnicity)
                : string.Empty,
            Residence = ReadText(FichaField.Residence, labels, phrases) ?? string.Empty,
            ActiveByC = ReadNumber(FichaField.ActiveByC, labels, phrases),
            Bolos = ReadNumber(FichaField.Bolos, labels, phrases),
            Arrests = ReadNumber(FichaField.Arrests, labels, phrases),
            PhotoLoaded = !phrases.Any(p => p.Key.Contains("editar ficha")),
        };

        var leftColumn = LeftColumn(page, phrases, labels);
        var caption = CaptionOf(leftColumn);
        var name = NameOf(leftColumn, caption);

        ficha = ficha with
        {
            Code = ReadCode(labels, phrases, caption, doubts),
            Name = ReadName(name, doubts),
        };

        var photo = name is not null && ficha.PhotoLoaded ? PhotoAbove(name) : (Box?)null;
        return new FichaReading(ficha, doubts, RowsToRetry(ficha, labels, phrases), photo);
    }

    /// <summary>
    /// Dónde cae la foto: un cuadrado centrado sobre el nombre, separado de él por una altura
    /// de letra. El lado, 13 veces la altura del nombre, sale de medir capturas reales; es una
    /// aproximación que la app ajusta luego mirando los píxeles.
    /// </summary>
    private static Box PhotoAbove(Phrase name)
    {
        var h = name.Bounds.Height;
        var side = h * 13;
        return new Box(name.Bounds.CenterX - side / 2, name.Bounds.Y - h - side, side, side);
    }

    /// <summary>
    /// Para cada número que falta, el recuadro de su etiqueta y el hueco donde debería estar
    /// el valor. Los valores van alineados a la derecha, así que el borde derecho se saca de
    /// los que sí se leyeron.
    /// </summary>
    private static List<RetryRow> RowsToRetry(Ficha ficha, IReadOnlyDictionary<FichaField, Phrase> labels, IReadOnlyList<Phrase> phrases)
    {
        var rights = labels.Keys
            .Select(field => ValueOf(field, labels, phrases))
            .Where(value => value is not null)
            .Select(value => value!.Bounds.Right)
            .ToList();

        if (rights.Count == 0)
        {
            return [];
        }

        var valuesRight = Median(rights);

        return NumericFields
            .Where(field => !ficha.Has(field) && labels.ContainsKey(field))
            .Select(field =>
            {
                // Alto justo para no coger trozos de las filas de arriba y abajo. A lo ancho, el
                // valor cabe con holgura: tres cifras y el icono de alerta que llevan los ByC y BOLO.
                var label = labels[field].Bounds;
                var h = label.Height;
                return new RetryRow(
                    field,
                    new Box(label.X - h * 0.3, label.Y - h * 0.2, label.Width + h * 0.6, h * 1.4),
                    new Box(valuesRight - h * 3, label.Y - h * 0.2, h * 3.3, h * 1.4),
                    h);
            })
            .ToList();
    }

    /// <summary>
    /// Las etiquetas de la tabla están alineadas a la izquierda. Si algo más se parece a una
    /// etiqueta (un apellido como "Polo", por ejemplo) se descarta por no estar en esa columna.
    /// </summary>
    private static Dictionary<FichaField, Phrase> FindLabels(IReadOnlyList<Phrase> phrases)
    {
        var candidates = Labels
            .Select(spec => (spec.Field, Phrases: phrases.Where(spec.Matches).ToList()))
            .Where(c => c.Phrases.Count > 0)
            .ToList();

        if (candidates.Count == 0)
        {
            return [];
        }

        var unambiguous = candidates.Where(c => c.Phrases.Count == 1).Select(c => c.Phrases[0].Bounds.X).ToList();
        var columnX = Median(unambiguous.Count > 0 ? unambiguous : candidates.SelectMany(c => c.Phrases).Select(p => p.Bounds.X).ToList());

        var labels = new Dictionary<FichaField, Phrase>();
        foreach (var (field, matches) in candidates)
        {
            var closest = matches.OrderBy(p => Math.Abs(p.Bounds.X - columnX)).First();
            if (Math.Abs(closest.Bounds.X - columnX) <= closest.Bounds.Height * MaxLabelDrift)
            {
                labels[field] = closest;
            }
        }

        return labels;
    }

    private static double Median(List<double> values)
    {
        values.Sort();
        var middle = values.Count / 2;
        return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
    }

    private static Phrase? ValueOf(FichaField field, IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases) =>
        ValuesOf(field, labels, phrases).FirstOrDefault();

    /// <summary>Lo que hay a la derecha de la etiqueta en su renglón, de derecha a izquierda.</summary>
    private static IEnumerable<Phrase> ValuesOf(FichaField field, IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases)
    {
        if (!labels.TryGetValue(field, out var label))
        {
            return [];
        }

        return phrases
            .Where(p => p != label && p.Bounds.X > label.Bounds.Right && p.SharesRowWith(label))
            .OrderByDescending(p => p.Bounds.Right);
    }

    /// <summary>Todo lo que hay a la derecha de la etiqueta, por si el OCR parte el valor en trozos.</summary>
    private static string? ReadText(FichaField field, IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases)
    {
        var value = string.Join(" ", ValuesOf(field, labels, phrases).OrderBy(p => p.Bounds.X).Select(p => p.Text.Trim()));
        return value.Length == 0 ? null : value;
    }

    private static int? ReadNumber(FichaField field, IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases) =>
        ValuesOf(field, labels, phrases)
            .Select(p => OcrValues.Number(p.Text))
            .FirstOrDefault(n => n.HasValue);

    private static Sex ReadSex(IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases, List<ReadingNote> doubts)
    {
        var text = ReadText(FichaField.Sex, labels, phrases);
        if (text is null)
        {
            return Sex.Unknown;
        }

        var sex = OcrValues.Sex(text);
        if (sex == Sex.Unknown)
        {
            doubts.Add(new ReadingNote(FichaField.Sex, $"No reconozco el género «{text}»."));
        }

        return sex;
    }

    private static int? ReadAge(IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases, List<ReadingNote> doubts)
    {
        var age = ReadNumber(FichaField.Age, labels, phrases);
        if (age is null || IsCredibleAge(age.Value))
        {
            return age;
        }

        doubts.Add(new ReadingNote(FichaField.Age, $"La edad leída ({age}) no es creíble."));
        return null;
    }

    private static string ReadCode(IReadOnlyDictionary<FichaField, Phrase> labels, IEnumerable<Phrase> phrases, Phrase? caption, List<ReadingNote> doubts)
    {
        var fromTable = ValueOf(FichaField.Code, labels, phrases) is { } value ? OcrValues.Code(value.Text) : null;
        var fromCaption = caption is null ? null : OcrValues.Code(caption.Text);
        var code = fromTable ?? fromCaption;

        if (code is null)
        {
            return string.Empty;
        }

        if (fromTable is not null && fromCaption is not null && fromTable != fromCaption)
        {
            doubts.Add(new ReadingNote(
                FichaField.Code,
                $"El código sale distinto en la tabla ({fromTable}) y bajo la foto ({fromCaption})."));
        }
        else if (fromTable is null)
        {
            // El pie de la foto es la letra más pequeña de la ficha y no hay con qué contrastarlo.
            doubts.Add(new ReadingNote(FichaField.Code, "El código solo se ha leído bajo la foto; compruébalo."));
        }
        else if (code.Any(char.IsDigit))
        {
            doubts.Add(new ReadingNote(FichaField.Code, "El código tiene números: comprueba que no sea una O, una I o una B."));
        }

        return code;
    }

    internal static bool IsCredibleAge(int age) => age is > 0 and < 120;

    /// <summary>
    /// Lo que queda a la izquierda de la tabla: la foto, el nombre y el código. Sin etiquetas
    /// se toma el primer tercio, que es lo que ocupa esa columna en la ficha.
    /// </summary>
    private static List<Phrase> LeftColumn(OcrPage page, IEnumerable<Phrase> phrases, IReadOnlyDictionary<FichaField, Phrase> labels)
    {
        var tableStart = labels.Count > 0 ? labels.Values.Min(l => l.Bounds.X) : page.Width / 3;

        return phrases
            .Where(p => p.Bounds.Right < tableStart)
            .Where(p => !Headings.Any(h => p.Key.Contains(h)))
            .ToList();
    }

    /// <summary>
    /// El código pequeño bajo la foto. Cualquier palabra de cuatro letras lo parece, así que
    /// gana la que lleva almohadilla y, si no, la más baja de la columna.
    /// </summary>
    private static Phrase? CaptionOf(IEnumerable<Phrase> leftColumn) =>
        leftColumn
            .Where(p => p.Words.Count == 1 && OcrValues.Code(p.Text) is not null)
            .OrderByDescending(p => p.Text.TrimStart().StartsWith("#", StringComparison.Ordinal))
            .ThenByDescending(p => p.Bounds.Bottom)
            .FirstOrDefault();

    /// <summary>
    /// El nombre va justo encima del código pequeño. Si el código no se ha leído, se coge el
    /// texto más grande de la columna izquierda, que en la ficha siempre es el nombre.
    /// </summary>
    private static Phrase? NameOf(IReadOnlyList<Phrase> leftColumn, Phrase? caption)
    {
        var candidates = leftColumn.Where(p => OcrValues.LooksLikeName(p.Text)).ToList();

        return caption is null
            ? candidates.OrderByDescending(p => p.Bounds.Height).FirstOrDefault()
            : candidates
                .Where(p => p.Bounds.CenterY < caption.Bounds.Y)
                .Where(p => Math.Abs(p.Bounds.CenterX - caption.Bounds.CenterX) < Math.Max(p.Bounds.Width, caption.Bounds.Width))
                .OrderByDescending(p => p.Bounds.Bottom)
                .FirstOrDefault();
    }

    private static string ReadName(Phrase? name, List<ReadingNote> doubts)
    {
        if (name is null)
        {
            return string.Empty;
        }

        var text = OcrValues.Name(name.Text);
        if (!text.Contains(" "))
        {
            doubts.Add(new ReadingNote(FichaField.Name, "Solo he leído una palabra del nombre."));
        }

        return text;
    }

    private sealed class LabelSpec(FichaField field, params string[] keyWords)
    {
        public FichaField Field { get; } = field;

        public bool Matches(Phrase phrase)
        {
            var words = phrase.Key.Split(' ');
            return words.Length <= 4 && words.Any(w => keyWords.Any(k => TextKey.Resembles(w, k)));
        }
    }
}
