using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Tai.Informes;
using Tai.Input;
using Tai.Interop;
using Tai.ViewModels;

namespace Tai;

[SuppressMessage("Design", "CA1001", Justification = "El vigilante del portapapeles se libera en OnClosed.")]
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private ClipboardWatcher? _clipboard;
    private ReportWindow? _report;

    internal MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.UseDarkTitleBar(this);
        _clipboard = new ClipboardWatcher(this);
        _clipboard.Changed += OnClipboardChanged;
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _viewModel.CancelSnip();
    }

    protected override void OnClosed(EventArgs e)
    {
        _clipboard?.Dispose();
        base.OnClosed(e);
    }

    private async void OnClipboardChanged(object? sender, EventArgs e)
    {
        if (!_viewModel.TakeSnipFromClipboard())
        {
            return;
        }

        BringToFront();
        await _viewModel.PasteAsync();
    }

    private void OnSnipClick(object sender, RoutedEventArgs e)
    {
        // Se minimiza para que Tai no tape la ficha mientras se recorta.
        if (_viewModel.StartSnip())
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void OnReportClick(object sender, RoutedEventArgs e)
    {
        if (_report is null)
        {
            _report = new ReportWindow(_viewModel.Report) { Owner = this };
            _report.Closed += (_, _) => _report = null;
            _report.Show();
        }

        _report.Activate();
    }

    private async void OnOpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Abrir captura de la ficha", Filter = CaptureSource.FileFilter };
        if (dialog.ShowDialog(this) == true)
        {
            await _viewModel.LoadFileAsync(dialog.FileName);
        }
    }

    // Ctrl+V pega la captura salvo que se esté escribiendo en un campo y lo copiado sea texto.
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
        _ = _viewModel.PasteAsync();
    }

    // Se usan los eventos Preview para que los campos de texto no se queden con el archivo.
    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        var accepted = DroppedImage(e) is not null;
        e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        ZonaCaptura.Stroke = (Brush)FindResource(accepted ? "Ambar" : "Borde");
        e.Handled = true;
    }

    private void OnPreviewDragLeave(object sender, DragEventArgs e) =>
        ZonaCaptura.Stroke = (Brush)FindResource("Borde");

    private async void OnPreviewDrop(object sender, DragEventArgs e)
    {
        ZonaCaptura.Stroke = (Brush)FindResource("Borde");
        e.Handled = true;

        if (DroppedImage(e) is { } path)
        {
            Activate();
            await _viewModel.LoadFileAsync(path);
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && CaptureSource.IsSupportedFile(files[0])
            ? files[0]
            : null;

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
    }
}
