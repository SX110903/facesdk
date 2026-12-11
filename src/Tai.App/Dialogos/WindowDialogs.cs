using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Tai.App.ViewModels;

namespace Tai.App.Dialogos;

/// <summary>Los diálogos de verdad, que salen sobre la ventana de Tai que se esté usando.</summary>
internal sealed class WindowDialogs(Window main) : IDialogs
{
    // La ventana desde la que se pidió: la principal o la de un documento que esté abierta delante.
    private Window Owner => main.OwnedWindows.FirstOrDefault(window => window.IsActive) ?? main;

    public Task<bool> AskMissingDataAsync(MissingDataViewModel data) =>
        new MissingDataWindow(data).ShowDialog<bool>(Owner);

    public Task<bool> ConfirmAsync(Confirmation confirmation) =>
        new ConfirmWindow(confirmation).ShowDialog<bool>(Owner);

    public async Task<OutputFolder?> PickFolderAsync(string title)
    {
        var storage = Owner.StorageProvider;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await storage.TryGetWellKnownFolderAsync(WellKnownFolder.Documents),
        });

        return folders is [{ } folder] ? new OutputFolder(folder.Name, name => CreateAsync(folder, name)) : null;
    }

    // Si ya hay un archivo con ese nombre, se sustituye: es el mismo documento, vuelto a generar.
    private static async Task<Stream> CreateAsync(IStorageFolder folder, string name)
    {
        var file = await folder.CreateFileAsync(name)
            ?? throw new IOException($"No se puede crear «{name}» en esa carpeta.");
        return await file.OpenWriteAsync();
    }
}
