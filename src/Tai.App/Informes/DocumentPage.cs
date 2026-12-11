using Avalonia;
using Avalonia.Controls;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>
/// La hoja de un documento tal como queda: se edita en su ventana y se dibuja igual en la imagen.
/// Es un Border y no un UserControl a propósito, porque un control con plantilla solo la
/// encuentra dentro de una ventana y la hoja también se dibuja suelta.
/// </summary>
public class DocumentPage : Border
{
    public static readonly StyledProperty<bool> IsExportProperty =
        AvaloniaProperty.Register<DocumentPage, bool>(nameof(IsExport));

    /// <summary>En la imagen no salen las pistas de los campos vacíos ni lo que solo sirve en pantalla.</summary>
    public bool IsExport
    {
        get => GetValue(IsExportProperty);
        set => SetValue(IsExportProperty, value);
    }

    /// <summary>La hoja que le corresponde a cada documento, ya enlazada con él.</summary>
    internal static DocumentPage For(ExportableDocument document) => document switch
    {
        ReportViewModel => new ReportPage { DataContext = document },
        WarrantRequestViewModel => new WarrantPage { DataContext = document },
        _ => throw new NotSupportedException("No hay hoja para " + document.GetType().Name),
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsExportProperty)
        {
            PseudoClasses.Set(":exportar", change.GetNewValue<bool>());
        }
    }
}
