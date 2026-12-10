using Tai.Core.Ocr;

namespace Tai.Core.Fichas;

/// <summary>Algo que conviene revisar antes de copiar. Field es null si afecta a toda la ficha.</summary>
public sealed record ReadingNote(FichaField? Field, string Message);

/// <summary>El resultado de leer una captura: la ficha y lo que hay que revisar.</summary>
public sealed class FichaReading
{
    private readonly IReadOnlyList<ReadingNote> _doubts;

    public FichaReading(Ficha ficha, IEnumerable<ReadingNote> doubts)
        : this(ficha, doubts, [])
    {
    }

    internal FichaReading(Ficha ficha, IEnumerable<ReadingNote> doubts, IReadOnlyList<RetryRow> rowsToRetry, Box? photo = null)
    {
        Ficha = ficha;
        _doubts = doubts.ToList();
        RowsToRetry = rowsToRetry;
        Photo = photo;
    }

    public Ficha Ficha { get; }

    /// <summary>Dónde está, más o menos, la foto de la ficha en la captura. Null si no ha cargado.</summary>
    public Box? Photo { get; }

    public IReadOnlyList<FichaField> MissingFields =>
        FichaFields.All.Where(f => !Ficha.Has(f)).ToList();

    public bool IsComplete => MissingFields.Count == 0;

    /// <summary>Dudas de lectura y, al final, los campos que no se pudieron leer.</summary>
    public IReadOnlyList<ReadingNote> Notes =>
        _doubts
            .Concat(MissingFields.Select(f => new ReadingNote(f, $"No he podido leer {FichaFields.Describe(f)}.")))
            .ToList();

    public IEnumerable<FichaField> FieldsToReview =>
        Notes.Where(n => n.Field.HasValue).Select(n => n.Field!.Value).Distinct();

    /// <summary>Filas con etiqueta pero sin número, para leerlas otra vez por separado.</summary>
    internal IReadOnlyList<RetryRow> RowsToRetry { get; }

    /// <summary>
    /// Rellena los campos que faltan con los de otra lectura de la misma captura. Lo que ya
    /// se leyó aquí no se toca, y lo que se toma prestado queda marcado para revisar.
    /// </summary>
    public FichaReading CompleteWith(FichaReading fallback)
    {
        var ficha = Ficha with { PhotoLoaded = Ficha.PhotoLoaded && fallback.Ficha.PhotoLoaded };
        var borrowed = MissingFields.Where(fallback.Ficha.Has).ToList();

        foreach (var field in borrowed)
        {
            ficha = ficha.WithFieldFrom(fallback.Ficha, field);
        }

        var fallbackDoubts = fallback._doubts.Where(d => d.Field is { } field && borrowed.Contains(field)).ToList();
        var unflagged = borrowed
            .Where(field => !fallbackDoubts.Any(d => d.Field == field))
            .Select(field => new ReadingNote(field, "Leído en otra pasada; compruébalo."));

        var doubts = _doubts
            .Where(d => d.Field is null || !borrowed.Contains(d.Field.Value))
            .Concat(fallbackDoubts)
            .Concat(unflagged);

        var photo = ficha.PhotoLoaded ? Photo ?? fallback.Photo : null;
        return new FichaReading(ficha, doubts, RowsToRetry.Where(r => !ficha.Has(r.Field)).ToList(), photo);
    }

    /// <summary>Añade números leídos en la segunda pasada, marcados para revisar.</summary>
    internal FichaReading WithRetriedNumbers(IReadOnlyDictionary<FichaField, int> numbers)
    {
        var ficha = Ficha;
        var doubts = _doubts.ToList();

        foreach (var number in numbers.Where(n => !Ficha.Has(n.Key)))
        {
            ficha = ficha.WithNumber(number.Key, number.Value);
            doubts.Add(new ReadingNote(number.Key, "Leído en otra pasada; compruébalo."));
        }

        return new FichaReading(ficha, doubts, RowsToRetry.Where(r => !ficha.Has(r.Field)).ToList(), Photo);
    }
}
