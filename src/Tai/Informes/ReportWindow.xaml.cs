using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Tai.Input;
using Tai.Interop;
using Tai.ViewModels;

namespace Tai.Informes;

public partial class ReportWindow : Window
{
    private readonly ReportViewModel _report;

    internal ReportWindow(ReportViewModel report)
    {
        InitializeComponent();
        _report = report;
        DataContext = report;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 40);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.UseDarkTitleBar(this);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Guardar el informe",
            Filter = "Imagen PNG|*.png",
            FileName = _report.SuggestedFileName,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };

        if (dialog.ShowDialog(this) == true)
        {
            _report.Save(dialog.FileName);
        }
    }

    // Ctrl+V con una imagen copiada cambia la foto; con texto, pega en el campo como siempre.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        if (e.OriginalSource is TextBox && (CaptureSource.ClipboardHasText() || !CaptureSource.ClipboardHasImage()))
        {
            return;
        }

        e.Handled = true;
        _report.UsePhoto(CaptureSource.FromClipboard);
    }

    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedImage(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DroppedImage(e) is { } path)
        {
            _report.UsePhoto(() => CaptureSource.FromFile(path));
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && CaptureSource.IsSupportedFile(files[0])
            ? files[0]
            : null;
}
