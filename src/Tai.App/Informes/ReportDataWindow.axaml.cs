using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>Pide de una vez lo que le falta al informe. Devuelve true al cerrarse si se puede generar.</summary>
public partial class ReportDataWindow : Window
{
    private readonly ReportDataViewModel _data;

    internal ReportDataWindow(ReportDataViewModel data)
    {
        InitializeComponent();
        _data = data;
        DataContext = data;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        this.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c is TextBox or ComboBox && c.IsVisible)?.Focus();
    }

    private void OnGenerateClick(object? sender, RoutedEventArgs e)
    {
        _data.Apply();
        Close(true);
    }

    private void OnLaterClick(object? sender, RoutedEventArgs e) => Close(false);
}
