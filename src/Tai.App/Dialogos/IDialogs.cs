using Tai.App.ViewModels;

namespace Tai.App.Dialogos;

/// <summary>
/// Lo que los modelos necesitan preguntarle a quien usa Tai. La ventana lo cumple con sus
/// diálogos y los tests con respuestas preparadas.
/// </summary>
internal interface IDialogs
{
    /// <summary>Pide de una vez los datos que faltan. False si el usuario lo deja para luego.</summary>
    Task<bool> AskMissingDataAsync(MissingDataViewModel data);

    /// <summary>Una pregunta antes de algo que conviene pensar dos veces. True si se sigue adelante.</summary>
    Task<bool> ConfirmAsync(Confirmation confirmation);

    /// <summary>La carpeta donde dejar los documentos, o null si no se elige ninguna.</summary>
    Task<OutputFolder?> PickFolderAsync(string title);
}
