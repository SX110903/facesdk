using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using Tai.App.Informes;
using Tai.App.Platform;

namespace Tai.App.ViewModels;

/// <summary>
/// Un documento que sale de Tai como imagen: se copia al portapapeles o se guarda en PNG o en PDF.
/// Antes de generarlo pide lo que le falte y después cuenta lo que ha pasado, en la barra de
/// estado y en la ventana del propio documento.
/// </summary>
internal abstract class ExportableDocument : Observable
{
    private readonly IClipboardAccess _clipboard;
    private readonly Func<ExportableDocument, Bitmap> _render;
    private readonly Action<string, StatusKind> _showStatus;
    private readonly Func<Task<bool>> _complete;
    private readonly Wording _wording;
    private string _feedback;
    private Bitmap? _lastCopied;

    protected ExportableDocument(
        IClipboardAccess clipboard,
        Func<ExportableDocument, Bitmap> render,
        Action<string, StatusKind> showStatus,
        Func<Task<bool>> complete,
        Wording wording)
    {
        _clipboard = clipboard;
        _render = render;
        _showStatus = showStatus;
        _complete = complete;
        _wording = wording;
        _feedback = wording.Hint;
        CopyCommand = new DelegateCommand(CopyAsync);
    }

    /// <summary>Se ha copiado o guardado: el documento ya ha salido de Tai.</summary>
    public event EventHandler? Exported;

    /// <summary>El usuario ha escrito o cambiado algo del caso.</summary>
    public event EventHandler? Edited;

    /// <summary>El título con el que queda registrado el PDF.</summary>
    public abstract string Title { get; }

    /// <summary>Lo último que ha pasado al copiar o guardar, para la ventana del documento.</summary>
    public string Feedback
    {
        get => _feedback;
        private set => Set(ref _feedback, value);
    }

    /// <summary>
    /// Hay algo escrito para este caso que todavía no ha salido en una copia ni en un archivo:
    /// lo que se perdería al empezar otro documento.
    /// </summary>
    public bool HasPendingEdits { get; private set; }

    public ICommand CopyCommand { get; }

    /// <summary>El título del diálogo de guardar: «Guardar el informe».</summary>
    public string SaveTitle => _wording.SaveTitle;

    /// <summary>El nombre que se propone al guardar, con la extensión del formato elegido.</summary>
    public abstract string SuggestedFileName(string extension);

    /// <summary>Deja el documento como al abrir Tai para empezar otro caso. Lo que se recuerda entre usos se queda.</summary>
    public void Clear()
    {
        ClearCase();
        HasPendingEdits = false;
        Feedback = _wording.Hint;
    }

    /// <summary>Pide lo que le falte al documento. False si el usuario lo deja para luego.</summary>
    public async Task<bool> CompleteAsync()
    {
        if (await _complete().ConfigureAwait(true))
        {
            return true;
        }

        Tell(_wording.Pending, StatusKind.Info);
        return false;
    }

    public Task<bool> SavePngAsync(Func<Task<Stream>> open, string shownName) =>
        SaveAsync(open, shownName, "PNG", (image, destination) => image.Save(destination));

    public Task<bool> SavePdfAsync(Func<Task<Stream>> open, string shownName) =>
        SaveAsync(open, shownName, "PDF", (image, destination) => DocumentPdf.Write(image, destination, Title));

    public async Task CopyAsync()
    {
        if (!await CompleteAsync().ConfigureAwait(true))
        {
            return;
        }

        var image = RenderNow();
        try
        {
            await _clipboard.SetImageAsync(image).ConfigureAwait(true);
        }
        catch (ExternalException)
        {
            image.Dispose();
            Tell("Otra aplicación tiene ocupado el portapapeles. Vuelve a intentarlo.", StatusKind.Error);
            return;
        }

        // En Linux el portapapeles sirve la imagen desde aquí mientras Tai esté abierto: se guarda hasta la siguiente copia.
        _lastCopied?.Dispose();
        _lastCopied = image;

        var missing = Missing();
        Tell(
            missing.Length > 0 ? string.Format(_wording.CopiedIncomplete, missing) : _wording.Copied,
            missing.Length > 0 ? StatusKind.Warning : StatusKind.Success);
        OnExported();
    }

    /// <summary>Lo que cambia justo antes de dibujar, como la hora del documento.</summary>
    protected virtual void Refresh()
    {
    }

    /// <summary>Lo que le falta, listo para una frase («el ticket y la coincidencia»), o vacío.</summary>
    protected abstract string Missing();

    /// <summary>Borra lo que es de este caso y devuelve a su valor de partida lo que lo tenga.</summary>
    protected abstract void ClearCase();

    /// <summary>Como Set, para lo que escribe el usuario de cada caso: además lo apunta como pendiente de salir.</summary>
    protected bool SetCaseData<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (!Set(ref field, value, property))
        {
            return false;
        }

        MarkEdited();
        return true;
    }

    protected void MarkEdited()
    {
        HasPendingEdits = true;
        Edited?.Invoke(this, EventArgs.Empty);
    }

    protected void Tell(string message, StatusKind kind)
    {
        Feedback = message;
        _showStatus(message, kind);
    }

    protected static string Enumerate(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " y " + names[^1],
    };

    /// <summary>Un nombre de archivo sin los caracteres que el sistema no admite.</summary>
    protected static string FileName(string name, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Trim().Where(c => !invalid.Contains(c)).ToArray()) + "." + extension;
    }

    private async Task<bool> SaveAsync(Func<Task<Stream>> open, string shownName, string format, Action<Bitmap, Stream> write)
    {
        try
        {
            using var image = RenderNow();
            using var destination = await open().ConfigureAwait(true);
            write(image, destination);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell($"No he podido guardar el {format}: " + e.Message, StatusKind.Error);
            return false;
        }

        var missing = Missing();
        Tell(
            missing.Length > 0 ? $"{format} guardado, pero le falta {missing}." : $"{format} guardado: " + shownName,
            missing.Length > 0 ? StatusKind.Warning : StatusKind.Success);
        OnExported();
        return true;
    }

    private void OnExported()
    {
        HasPendingEdits = false;
        Exported?.Invoke(this, EventArgs.Empty);
    }

    private Bitmap RenderNow()
    {
        Refresh();
        return _render(this);
    }

    /// <summary>
    /// Las frases que cambian de un documento a otro. <see cref="CopiedIncomplete"/> lleva un {0}
    /// donde va lo que falta.
    /// </summary>
    protected internal sealed record Wording(string Hint, string Copied, string CopiedIncomplete, string Pending, string SaveTitle);
}
