using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Tai.App.Diagnostico;
using Tai.App.Informes;
using Tai.App.Input;
using Tai.App.Ocr;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.App.ViewModels;

namespace Tai.App;

[SuppressMessage("Design", "CA1001", Justification = "El vigilante del portapapeles se libera en OnClosed.")]
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly AvaloniaClipboard _clipboard;
    private ClipboardWatcher? _clipboardWatcher;
    private ReportWindow? _report;

    internal MainWindow(ReadingEngine engine, SettingsSession settings)
    {
        InitializeComponent();
        _clipboard = new AvaloniaClipboard(this);
        _viewModel = new MainViewModel(engine, settings, _clipboard, DocumentImage.Render, AskReportDataAsync);
        DataContext = _viewModel;

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        Activated += (_, _) => _viewModel.CancelSnip();
    }

    internal MainViewModel ViewModel => _viewModel;

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (OperatingSystem.IsWindows())
        {
            _clipboardWatcher = new ClipboardWatcher(this);
            _clipboardWatcher.Changed += OnClipboardChanged;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (OperatingSystem.IsWindows())
        {
            _clipboardWatcher?.Dispose();
        }

        base.OnClosed(e);
    }

    private async void OnClipboardChanged(object? sender, EventArgs e)
    {
        if (!await _viewModel.TakeSnipFromClipboardAsync())
        {
            return;
        }

        BringToFront();
        await _viewModel.PasteAsync();
    }

    private void OnSnipClick(object? sender, RoutedEventArgs e)
    {
        // Se minimiza para que Tai no tape la ficha mientras se recorta.
        if (_viewModel.StartSnip())
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void OnReportClick(object? sender, RoutedEventArgs e)
    {
        if (_report is null)
        {
            _report = new ReportWindow(_viewModel.Report, _clipboard);
            _report.Closed += (_, _) => _report = null;
            _report.Show(this);
        }

        _report.Activate();
    }

    private async void OnSavePdfClick(object? sender, RoutedEventArgs e) =>
        await DocumentFiles.SavePdfAsync(this, _viewModel.Report);

    // El diálogo sale sobre la ventana desde la que se pidió el informe, sea esta o la del informe.
    private Task<bool> AskReportDataAsync(IReadOnlyList<ReportDatum> data) =>
        new ReportDataWindow(new ReportDataViewModel(data)).ShowDialog<bool>(_report is { IsActive: true } ? _report : this);

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Abrir captura de la ficha",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Imágenes") { Patterns = CaptureSource.FilePatterns }],
        });

        if (files is [{ } file] && file.TryGetLocalPath() is { } path)
        {
            await _viewModel.LoadFileAsync(path);
        }
    }

    private async void OnReportProblemClick(object? sender, RoutedEventArgs e)
    {
        await _viewModel.CopyProblemReportAsync();
        await Launcher.LaunchUriAsync(DiagnosticReport.IssueUrl);
    }

    // Intro en la bienvenida da por escrito el nombre: el campo pierde el foco y la tarjeta se va.
    private void OnWelcomeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            FocusManager?.ClearFocus();
            e.Handled = true;
        }
    }

    // Ctrl+V pega la captura salvo que se esté escribiendo en un campo y lo copiado sea texto.
    private async void OnKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control)
        {
            return;
        }

        e.Handled = true;
        if (FocusManager?.GetFocusedElement() is TextBox field
            && (await _clipboard.HasTextAsync() || !await _clipboard.HasImageAsync()))
        {
            field.Paste();
            return;
        }

        await _viewModel.PasteAsync();
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var accepted = DroppedImage(e) is not null;
        e.DragEffects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        ZonaCaptura.Classes.Set("arrastrando", accepted);
        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e) => ZonaCaptura.Classes.Set("arrastrando", false);

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        ZonaCaptura.Classes.Set("arrastrando", false);
        e.Handled = true;

        if (DroppedImage(e) is { } path)
        {
            Activate();
            await _viewModel.LoadFileAsync(path);
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is [{ } file] && file.TryGetLocalPath() is { } path && CaptureSource.IsSupportedFile(path)
            ? path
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
