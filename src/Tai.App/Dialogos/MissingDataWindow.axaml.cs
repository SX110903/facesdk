using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Tai.App.ViewModels;

namespace Tai.App.Dialogos;

/// <summary>
/// Pide de una vez lo que les falta a los documentos que se van a generar. Devuelve true al
/// cerrarse si el usuario acepta; lo escrito lo aplica quien la abre, no la ventana.
/// </summary>
public partial class MissingDataWindow : Window
{
    internal MissingDataWindow(MissingDataViewModel data)
    {
        InitializeComponent();
        DataContext = data;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        this.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c is TextBox or ComboBox && c.IsVisible)?.Focus();
    }

    private void OnAcceptClick(object? sender, RoutedEventArgs e) => Close(true);

    private void OnLaterClick(object? sender, RoutedEventArgs e) => Close(false);
}
