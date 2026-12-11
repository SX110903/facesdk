using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>El diálogo de guardar el informe, el mismo desde la ventana principal que desde la del informe.</summary>
internal static class ReportFiles
{
    private static readonly FilePickerFileType Png =
        new("Imagen PNG") { Patterns = ["*.png"], MimeTypes = ["image/png"] };

    private static readonly FilePickerFileType Pdf =
        new("Documento PDF") { Patterns = ["*.pdf"], MimeTypes = ["application/pdf"] };

    public static Task SavePngAsync(TopLevel owner, ReportViewModel report) =>
        SaveAsync(owner, report, Png, WellKnownFolder.Pictures, report.SavePngAsync);

    public static Task SavePdfAsync(TopLevel owner, ReportViewModel report) =>
        SaveAsync(owner, report, Pdf, WellKnownFolder.Documents, report.SavePdfAsync);

    private static async Task SaveAsync(
        TopLevel owner,
        ReportViewModel report,
        FilePickerFileType type,
        WellKnownFolder folder,
        Func<Func<Task<Stream>>, string, Task> save)
    {
        if (!await report.CompleteAsync())
        {
            return;
        }

        var extension = type.Patterns![0].TrimStart('*', '.');
        var storage = owner.StorageProvider;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar el informe",
            SuggestedFileName = report.SuggestedFileName(extension),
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
