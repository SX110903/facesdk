using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>El diálogo de guardar un documento, el mismo desde la ventana principal que desde la del documento.</summary>
internal static class DocumentFiles
{
    private static readonly FilePickerFileType Png =
        new("Imagen PNG") { Patterns = ["*.png"], MimeTypes = ["image/png"] };

    private static readonly FilePickerFileType Pdf =
        new("Documento PDF") { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] };

    public static Task SavePngAsync(TopLevel owner, ExportableDocument document) =>
        SaveAsync(owner, document, Png, WellKnownFolder.Pictures, document.SavePngAsync);

    public static Task SavePdfAsync(TopLevel owner, ExportableDocument document) =>
        SaveAsync(owner, document, Pdf, WellKnownFolder.Documents, document.SavePdfAsync);

    private static async Task SaveAsync(
        TopLevel owner,
        ExportableDocument document,
        FilePickerFileType type,
        WellKnownFolder folder,
        Func<Func<Task<Stream>>, string, Task> save)
    {
        if (!await document.CompleteAsync())
        {
            return;
        }

        var extension = type.Patterns![0].TrimStart('*', '.');
        var storage = owner.StorageProvider;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = document.SaveTitle,
            SuggestedFileName = document.SuggestedFileName(extension),
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(folder),
            DefaultExtension = extension,
            FileTypeChoices = [type],
        });

        if (file is not null)
        {
            await save(file.OpenWriteAsync, file.Name);
        }
    }
}
