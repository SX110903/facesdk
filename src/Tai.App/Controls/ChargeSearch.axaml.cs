using Avalonia.Controls;
using Avalonia.Input;
using Tai.App.ViewModels;

namespace Tai.App.Controls;

/// <summary>El buscador del Código Penal: se escribe, salen los artículos que casan y un clic añade el delito.</summary>
public partial class ChargeSearch : UserControl
{
    public ChargeSearch() => InitializeComponent();

    // Intro añade el primero de la lista sin soltar el teclado.
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return && DataContext is ChargeSelection charges)
        {
            charges.AddFirstMatch();
            e.Handled = true;
        }
    }
}
