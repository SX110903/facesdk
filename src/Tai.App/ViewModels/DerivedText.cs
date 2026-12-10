namespace Tai.App.ViewModels;

/// <summary>
/// Un texto del informe que se saca de la ficha y la sigue mientras el usuario no lo toque.
/// Si lo cambia a mano, se respeta hasta la siguiente captura.
/// </summary>
internal sealed class DerivedText : Observable
{
    private string _value = string.Empty;
    private bool _edited;

    public string Value
    {
        get => _value;
        set
        {
            if (Set(ref _value, value ?? string.Empty))
            {
                _edited = true;
            }
        }
    }

    public void Follow(string value)
    {
        if (!_edited)
        {
            Set(ref _value, value, nameof(Value));
        }
    }

    public void Reset(string value)
    {
        _edited = false;
        Set(ref _value, value, nameof(Value));
    }
}
