namespace Tai.App.ViewModels;

/// <summary>
/// Un dato que se escribe: en una línea, en varias si es un texto largo como los hechos, o
/// eligiéndolo de una lista corta cuando no vale cualquier cosa, como el género.
/// </summary>
internal sealed class TextDatum : MissingDatum
{
    private readonly Action<string> _apply;
    private string _value;

    public TextDatum(
        string label,
        string hint,
        string value,
        Action<string> apply,
        IReadOnlyList<string>? choices = null,
        bool isLong = false)
        : base(label)
    {
        Hint = hint;
        _value = value;
        _apply = apply;
        Choices = choices;
        IsLong = isLong;
    }

    /// <summary>Un ejemplo de lo que se espera, como marca de agua del campo.</summary>
    public string Hint { get; }

    /// <summary>Los valores posibles cuando no vale cualquier texto.</summary>
    public IReadOnlyList<string>? Choices { get; }

    public bool HasChoices => Choices is not null;

    /// <summary>Un texto de varias líneas: el campo es más alto y admite saltos de línea.</summary>
    public bool IsLong { get; }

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

    public override bool IsFilled => _value.Trim().Length > 0;

    public override void Apply() => _apply(_value.Trim());
}
