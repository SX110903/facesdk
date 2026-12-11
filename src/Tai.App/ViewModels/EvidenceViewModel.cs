namespace Tai.App.ViewModels;

/// <summary>Una prueba de la solicitud: de qué tipo es, dónde está subida y qué acredita.</summary>
internal sealed class EvidenceViewModel : Observable
{
    private int _number;
    private string _kind;
    private string _link = string.Empty;

    public EvidenceViewModel(string kind, bool isRecognition = false)
    {
        _kind = kind;
        IsRecognition = isRecognition;
        Description.PropertyChanged += (_, _) => Notify(nameof(IsBlank));
        Description.Edited += (_, _) => Edited?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>El usuario ha cambiado el tipo, el enlace o la descripción.</summary>
    public event EventHandler? Edited;

    /// <summary>El Informe TI que genera Tai con la solicitud: va siempre y no se puede quitar.</summary>
    public bool IsRecognition { get; }

    public bool CanRemove => !IsRecognition;

    /// <summary>El puesto que ocupa entre las pruebas, empezando por 1.</summary>
    public int Number
    {
        get => _number;
        internal set
        {
            if (Set(ref _number, value))
            {
                Notify(nameof(Heading));
            }
        }
    }

    public string Kind
    {
        get => _kind;
        set
        {
            if (Set(ref _kind, value ?? string.Empty))
            {
                Notify(nameof(Heading));
                Notify(nameof(IsBlank));
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string Link
    {
        get => _link;
        set
        {
            if (Set(ref _link, value ?? string.Empty))
            {
                Notify(nameof(IsBlank));
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Lo que dice la prueba. La del Informe TI se escribe sola mientras no se toque.</summary>
    public DerivedText Description { get; } = new();

    /// <summary>El rótulo de su tarjeta: el tipo, o «Prueba 2» mientras no se elija.</summary>
    public string Heading => _kind.Trim().Length > 0 ? _kind : $"Prueba {_number}";

    public bool IsBlank =>
        _kind.Trim().Length == 0 && _link.Trim().Length == 0 && Description.Value.Trim().Length == 0;
}
