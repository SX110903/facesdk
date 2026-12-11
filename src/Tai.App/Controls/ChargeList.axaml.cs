using Avalonia.Controls;
using Tai.App.ViewModels;

namespace Tai.App.Controls;

/// <summary>
/// Los delitos elegidos, uno por fila: se retocan, se quitan y se añade uno a mano cuando el
/// Código Penal que lleva Tai no lo trae.
/// </summary>
public partial class ChargeList : UserControl
{
    public ChargeList() => InitializeComponent();

    // La gravedad solo se escribe en el delito al elegir una de la lista: así una que se haya
    // puesto a mano en la solicitud y no esté entre estas no se borra por pasar por aquí.
    private void OnSeverityChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { DataContext: ChargeViewModel charge } && e.AddedItems is [string severity])
        {
            charge.Severity = severity;
        }
    }
}
