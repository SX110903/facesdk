namespace Tai.App.ViewModels;

/// <summary>Un dato de la ficha en el formulario: lo leído por OCR y lo que corrija el usuario.</summary>
internal sealed class EditableField(string label) : Observable
{
    private string _value = string.Empty;
    private string? _note;

    public event EventHandler? Edited;

    public string Label { get; } = label;

    public string Value
    {
        get => _value;
        set
        {
            if (Set(ref _value, value ?? string.Empty))
            {
                // Si el usuario lo toca, se entiende que ya lo ha revisado.
                Note = null;
                Edited?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Por qué conviene revisar el campo. Null si está bien.</summary>
    public string? Note
    {
        get => _note;
        private set
        {
            if (Set(ref _note, value))
            {
                Notify(nameof(NeedsReview));
            }
        }
    }

    public bool NeedsReview => Note is not null;

    /// <summary>Pone lo leído de la captura con su nota. Escribir en Value, en cambio, la borra.</summary>
    public void Fill(string value, string? note)
    {
        if (Set(ref _value, value, nameof(Value)))
        {
            Edited?.Invoke(this, EventArgs.Empty);
        }

        Note = note;
    }
}
