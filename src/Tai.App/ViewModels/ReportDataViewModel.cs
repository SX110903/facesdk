namespace Tai.App.ViewModels;

/// <summary>La ventana que pide lo que le falta al informe: todo junto y una sola vez.</summary>
internal sealed class ReportDataViewModel : Observable
{
    public ReportDataViewModel(IReadOnlyList<ReportDatum> data)
    {
        Data = data;
        foreach (var datum in data)
        {
            datum.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ReportDatum.IsFilled))
                {
                    Notify(nameof(IsComplete));
                }
            };
        }
    }

    public IReadOnlyList<ReportDatum> Data { get; }

    public string Title => Data.Count == 1 ? "Al informe le falta un dato" : $"Al informe le faltan {Data.Count} datos";

    public bool IsComplete => Data.All(datum => datum.IsFilled);

    public void Apply()
    {
        foreach (var datum in Data)
        {
            datum.Apply();
        }
    }
}
