using Avalonia;
using Avalonia.Controls;

namespace Tai.App.Informes;

/// <summary>El informe tal como queda: se edita en la ventana del informe y se dibuja igual en la imagen.</summary>
public partial class ReportPage : Border
{
    public static readonly StyledProperty<bool> IsExportProperty =
        AvaloniaProperty.Register<ReportPage, bool>(nameof(IsExport));

    public ReportPage() => InitializeComponent();

    /// <summary>En la imagen no salen las pistas de los campos vacíos.</summary>
    public bool IsExport
    {
        get => GetValue(IsExportProperty);
        set => SetValue(IsExportProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsExportProperty)
        {
            PseudoClasses.Set(":exportar", change.GetNewValue<bool>());
        }
    }
}
