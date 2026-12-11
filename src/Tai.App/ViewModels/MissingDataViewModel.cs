namespace Tai.App.ViewModels;

/// <summary>La ventana que pide lo que le falta a lo que se va a generar: todo junto y una sola vez.</summary>
internal sealed class MissingDataViewModel : Observable
{
    private readonly Subject _subject;

    private MissingDataViewModel(IReadOnlyList<MissingDatum> data, Subject subject)
    {
        Data = data;
        _subject = subject;
        foreach (var datum in data)
        {
            datum.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MissingDatum.IsFilled))
                {
                    Notify(nameof(IsComplete));
                }
            };
        }
    }

    public IReadOnlyList<MissingDatum> Data { get; }

    public string WindowTitle => _subject.WindowTitle;

    public string Title => Data.Count == 1
        ? $"{_subject.Lacking} falta un dato"
        : $"{_subject.Lacking} faltan {Data.Count} datos";

    public string Subtitle =>
        $"{(Data.Count == 1 ? "Rellénalo" : "Rellénalos")} y genero {_subject.Product}. Lo demás ya está puesto.";

    /// <summary>Lo que dice el botón de aceptar: «Generar el informe».</summary>
    public string Accept => "Generar " + _subject.Product;

    public bool IsComplete => Data.All(datum => datum.IsFilled);

    public static MissingDataViewModel ForReport(IReadOnlyList<MissingDatum> data) =>
        new(data, new Subject("Datos del informe", "Al informe le", "el informe"));

    public static MissingDataViewModel ForWarrant(IReadOnlyList<MissingDatum> data) =>
        new(data, new Subject("Datos de la solicitud", "A la solicitud le", "la solicitud"));

    public static MissingDataViewModel ForBoth(IReadOnlyList<MissingDatum> data) =>
        new(data, new Subject("Datos de los documentos", "A los documentos les", "los dos documentos"));

    public void Apply()
    {
        foreach (var datum in Data)
        {
            datum.Apply();
        }
    }

    // Lo que cambia según se vaya a generar el informe, la solicitud o los dos.
    private sealed record Subject(string WindowTitle, string Lacking, string Product);
}
