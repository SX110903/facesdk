using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Tai.App.Input;
using Tai.App.Platform;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>
/// La ventana de un documento: su hoja, que se edita tal como va a salir, y los botones para
/// copiarla o guardarla. Es la misma para el informe y para la solicitud.
/// </summary>
public partial class DocumentWindow : Window
{
    private readonly ExportableDocument _document;
    private readonly IClipboardAccess _clipboard;

    internal DocumentWindow(ExportableDocument document, IClipboardAccess clipboard)
    {
        InitializeComponent();
        _document = document;
        _clipboard = clipboard;
        DataContext = document;
        Hoja.Child = DocumentPage.For(document);

        if (Screens.Primary is { } screen)
        {
            Height = Math.Min(Height, (screen.WorkingArea.Height / screen.Scaling) - 40);
        }

        // Pegar o arrastrar una imagen solo tiene sentido en el documento que lleva foto.
        if (document is IPhotoHolder)
        {
            DragDrop.SetAllowDrop(this, true);
            AddHandler(DragDrop.DragOverEvent, OnDragOver);
            AddHandler(DragDrop.DropEvent, OnDrop);
            AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        }
    }

    private async void OnSavePngClick(object? sender, RoutedEventArgs e) => await DocumentFiles.SavePngAsync(this, _document);

    private async void OnSavePdfClick(object? sender, RoutedEventArgs e) => await DocumentFiles.SavePdfAsync(this, _document);

    // Ctrl+V con una imagen copiada cambia la foto; con texto, pega en el campo como siempre.
    private async void OnKeyDownTunnel(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control || _document is not IPhotoHolder holder)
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

        await holder.UsePhotoAsync(_clipboard.GetImageAsync);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DroppedImage(e) is not null ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DroppedImage(e) is { } path && _document is IPhotoHolder holder)
        {
            await holder.UsePhotoAsync(() => Task.FromResult<byte[]?>(CaptureSource.FromFile(path)));
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.DataTransfer.TryGetFiles() is [{ } file] && file.TryGetLocalPath() is { } path && CaptureSource.IsSupportedFile(path)
            ? path
            : null;
}
