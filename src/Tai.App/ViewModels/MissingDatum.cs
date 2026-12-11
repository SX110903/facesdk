namespace Tai.App.ViewModels;

/// <summary>
/// Un dato que un documento necesita y no tiene. Se pide antes de generarlo y lo que se ponga no
/// pasa al documento ni a la ficha hasta que el usuario acepta, por si lo deja para luego.
/// </summary>
internal abstract class MissingDatum(string label) : Observable
{
    public string Label { get; } = label;

    public abstract bool IsFilled { get; }

    public abstract void Apply();
}
