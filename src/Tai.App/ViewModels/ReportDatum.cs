namespace Tai.App.ViewModels;

/// <summary>
/// Un dato que el informe necesita y no tiene. Se pide antes de generarlo y lo escrito no pasa
/// al informe ni a la ficha hasta que el usuario acepta, por si lo deja para luego.
/// </summary>
internal sealed class ReportDatum : Observable
{
    private readonly Action<string> _apply;
    private string _value;

    public ReportDatum(string label, string hint, string value, Action<string> apply, IReadOnlyList<string>? choices = null)
    {
        Label = label;
        Hint = hint;
        _value = value;
        _apply = apply;
        Choices = choices;
    }

    public string Label { get; }

    /// <summary>Un ejemplo de lo que se espera, como marca de agua del campo.</summary>
    public string Hint { get; }

    /// <summary>Los valores posibles cuando no vale cualquier texto, como el género.</summary>
    public IReadOnlyList<string>? Choices { get; }

    public bool HasChoices => Choices is not null;

    public string Value
    {
        get => _value;
        set
        {
            if (Set(ref _value, value ?? string.Empty))
            {
                Notify(nameof(IsFilled));
            }
        }
    }

    public bool IsFilled => _value.Trim().Length > 0;

    public void Apply() => _apply(_value.Trim());
}
