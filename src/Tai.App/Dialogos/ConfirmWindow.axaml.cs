using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Tai.App.Dialogos;

/// <summary>Una pregunta con dos salidas. Devuelve true al cerrarse si se sigue adelante.</summary>
public partial class ConfirmWindow : Window
{
    internal ConfirmWindow(Confirmation confirmation)
    {
        InitializeComponent();
        DataContext = confirmation;
    }

    private void OnAcceptClick(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);
}
