using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Tai.App.Controls;

/// <summary>
/// La tarjeta de la Solicitud de Búsqueda y Captura: lo que hay que escribir de cada caso y los
/// botones para sacar la solicitud junto al informe.
/// </summary>
public partial class WarrantCard : UserControl
{
    public WarrantCard() => InitializeComponent();

    /// <summary>Se ha pedido ver la solicitud en su ventana, que abre quien aloja la tarjeta.</summary>
    public event EventHandler? ViewRequested;

    private void OnViewClick(object? sender, RoutedEventArgs e) => ViewRequested?.Invoke(this, EventArgs.Empty);
}
