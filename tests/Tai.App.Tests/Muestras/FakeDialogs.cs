using Tai.App.Dialogos;
using Tai.App.ViewModels;

namespace Tai.App.Tests.Muestras;

/// <summary>
/// Hace de quien usa Tai ante sus diálogos: apunta lo que se le pregunta y responde lo que el
/// test haya preparado. De entrada lo acepta todo sin rellenar nada y no elige carpeta.
/// </summary>
internal sealed class FakeDialogs : IDialogs
{
    public List<MissingDataViewModel> Asked { get; } = [];

    public List<Confirmation> Confirmations { get; } = [];

    public List<string> FolderTitles { get; } = [];

    /// <summary>Lo que se hace con los datos que se piden: rellenarlos y aceptar, o false para dejarlo.</summary>
    public Func<MissingDataViewModel, bool> Fill { get; set; } = _ => true;

    public Func<Confirmation, bool> Answer { get; set; } = _ => true;

    /// <summary>La carpeta que se elige al guardar. Null es cerrar el selector sin elegir ninguna.</summary>
    public string? Folder { get; set; }

    public Task<bool> AskMissingDataAsync(MissingDataViewModel data)
    {
        Asked.Add(data);
        return Task.FromResult(Fill(data));
    }

    public Task<bool> ConfirmAsync(Confirmation confirmation)
    {
        Confirmations.Add(confirmation);
        return Task.FromResult(Answer(confirmation));
    }

    public Task<OutputFolder?> PickFolderAsync(string title)
    {
        FolderTitles.Add(title);
        return Task.FromResult(Folder is { } folder
            ? new OutputFolder(Path.GetFileName(folder), name => Task.FromResult<Stream>(File.Create(Path.Combine(folder, name))))
            : null);
    }
}
