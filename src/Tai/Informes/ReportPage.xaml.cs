using System.Windows;
using System.Windows.Controls;

namespace Tai.Informes;

/// <summary>El informe tal como queda: se edita en la ventana del informe y se dibuja igual en la imagen.</summary>
public partial class ReportPage : UserControl
{
    public static readonly DependencyProperty IsExportProperty =
        DependencyProperty.Register(nameof(IsExport), typeof(bool), typeof(ReportPage));

    public ReportPage() => InitializeComponent();

    /// <summary>En la imagen no salen las pistas de los campos vacíos.</summary>
    public bool IsExport
    {
        get => (bool)GetValue(IsExportProperty);
        set => SetValue(IsExportProperty, value);
    }
}
