using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Tai.App.Input;
using Tai.App.Platform;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

public partial class ReportWindow : Window
{
    private readonly ReportViewModel _report;
    private readonly IClipboardAccess _clipboard;

    internal ReportWindow(ReportViewModel report, IClipboardAccess clipboard)
    {
        InitializeComponent();
        _report = report;
        _clipboard = clipboard;
        DataContext = report;

        if (Screens.Primary is { } screen)
        {
            Height = Math.Min(Height, (screen.WorkingArea.Height / screen.Scaling) - 40);
        }

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var pictures = await StorageProvider.TryGetWellKnownFolderAsync(WellKnownFolder.Pictures);
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar el informe",
            SuggestedFileName = _report.SuggestedFileName,
            SuggestedStartLocation = pictures,
            DefaultExtension = "png",
            FileTypeChoices = [new FilePickerFileType("Imagen PNG") { Patterns = ["*.png"], MimeTypes = ["image/png"] }],
        });

        if (file is not null)
        {
            await _report.SaveAsync(file.OpenWriteAsync, file.Name);
        }
    }

    // Ctrl+V con una imagen copiada cambia la foto; con texto, pega en el campo como siempre.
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

        await _report.UsePhotoAsync(_clipboard.GetImageAsync);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DroppedImage(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DroppedImage(e) is { } path)
        {
            await _report.UsePhotoAsync(() => Task.FromResult<byte[]?>(CaptureSource.FromFile(path)));
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is [{ } file] && file.TryGetLocalPath() is { } path && CaptureSource.IsSupportedFile(path)
            ? path
            : null;
}
