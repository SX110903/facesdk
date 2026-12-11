using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using Tai.App.Informes;
using Tai.App.Input;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.Core.Fichas;
using Tai.Core.Informes;
using Tai.Core.Ocr;

namespace Tai.App.ViewModels;

/// <summary>
/// El Informe Técnico TI, con la plantilla de fiscalia-documento. Lo que dice la ficha se rellena
/// solo, quién firma y quién lo pide se recuerdan de una vez para otra, y por cada caso basta con
/// el ticket y el porcentaje. Todo lo demás lleva el valor de la web y se puede cambiar. Antes de
/// generarlo se pide lo que falte, para que nunca salga con huecos.
/// </summary>
internal sealed class ReportViewModel : Observable
{
    private readonly SettingsSession _settings;
    private readonly IClipboardAccess _clipboard;
    private readonly Func<ReportViewModel, Bitmap> _render;
    private readonly Action<string, StatusKind> _showStatus;
    private readonly Func<Task<bool>> _complete;

    private string _ticket = string.Empty;
    private string _match = string.Empty;
    private string _rolesLink = string.Empty;
    private string _resolverDepartment = TiReport.ResolverDepartment;
    private string _relatedInvestigation = TiReport.RelatedInvestigation;
    private string _reason = TiReport.Reason;
    private string _study = TiReport.Study;
    private string _studyPlace = TiReport.StudyPlace;
    private string _resources = TiReport.Resources;
    private string _feedback = "Haz clic en cualquier texto del informe para cambiarlo.";
    private Bitmap? _fichaPhoto;
    private Bitmap? _pastedPhoto;
    private Bitmap? _lastCopied;
    private bool _photoLoaded = true;
    private bool _newCapture = true;

    public ReportViewModel(
        SettingsSession settings,
        IClipboardAccess clipboard,
        Func<ReportViewModel, Bitmap> render,
        Action<string, StatusKind> showStatus,
        Func<Task<bool>> complete)
    {
        _settings = settings;
        _clipboard = clipboard;
        _render = render;
        _showStatus = showStatus;
        _complete = complete;
        Date.Reset(TiReport.Date(DateTimeOffset.Now));
        CopyCommand = new DelegateCommand(CopyAsync);
    }

    public string Agent
    {
        get => _settings.Current.Agent;
        set => Remember(_settings.Current with { Agent = value ?? string.Empty }, nameof(Agent));
    }

    public string Requester
    {
        get => _settings.Current.Requester;
        set => Remember(_settings.Current with { Requester = value ?? string.Empty }, nameof(Requester));
    }

    public string RequesterDepartment
    {
        get => _settings.Current.RequesterDepartment;
        set => Remember(_settings.Current with { RequesterDepartment = value ?? string.Empty }, nameof(RequesterDepartment));
    }

    public bool NeedsAgent => Agent.Trim().Length == 0;

    public string Ticket
    {
        get => _ticket;
        set => Set(ref _ticket, value ?? string.Empty);
    }

    public string Match
    {
        get => _match;
        set => Set(ref _match, value ?? string.Empty);
    }

    public string RolesLink
    {
        get => _rolesLink;
        set => Set(ref _rolesLink, value ?? string.Empty);
    }

    public string ResolverDepartment
    {
        get => _resolverDepartment;
        set => Set(ref _resolverDepartment, value ?? string.Empty);
    }

    public string RelatedInvestigation
    {
        get => _relatedInvestigation;
        set => Set(ref _relatedInvestigation, value ?? string.Empty);
    }

    public string Reason
    {
        get => _reason;
        set => Set(ref _reason, value ?? string.Empty);
    }

    public string Study
    {
        get => _study;
        set => Set(ref _study, value ?? string.Empty);
    }

    public string StudyPlace
    {
        get => _studyPlace;
        set => Set(ref _studyPlace, value ?? string.Empty);
    }

    public string Resources
    {
        get => _resources;
        set => Set(ref _resources, value ?? string.Empty);
    }

    public DerivedText Date { get; } = new();

    public DerivedText FirstName { get; } = new();

    public DerivedText LastName { get; } = new();

    public DerivedText Id { get; } = new();

    public DerivedText Caption { get; } = new();

    public DerivedText Observations { get; } = new();

    /// <summary>La foto pegada a mano manda; si no, la de la ficha, salvo que la ficha no la cargue.</summary>
    public Bitmap? Photo => _pastedPhoto ?? (_photoLoaded ? _fichaPhoto : null);

    public bool HasPhoto => Photo is not null;

    /// <summary>Lo último que ha pasado al copiar o guardar, para la ventana del informe.</summary>
    public string Feedback
    {
        get => _feedback;
        private set => Set(ref _feedback, value);
    }

    public ICommand CopyCommand { get; }

    /// <summary>El nombre que se propone al guardar, con la extensión del formato elegido.</summary>
    public string SuggestedFileName(string extension)
    {
        var name = $"Informe TI {Caption.Value}".Trim();
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Where(c => !invalid.Contains(c)).ToArray()) + "." + extension;
    }

    /// <summary>Una captura nueva: se recorta su foto y los datos de la ficha vuelven a mandar.</summary>
    public void UseCapture(byte[] capture, Box? photo)
    {
        var fichaPhoto = photo is { } box ? TryCrop(capture, box) : null;
        ReplacePhotos(fichaPhoto, null);
        _newCapture = true;
        Date.Reset(TiReport.Date(DateTimeOffset.Now));
    }

    public void UseFicha(Ficha ficha)
    {
        Action<DerivedText, string> apply = _newCapture ? (text, value) => text.Reset(value) : (text, value) => text.Follow(value);
        _newCapture = false;

        apply(FirstName, TiReport.FirstName(ficha));
        apply(LastName, TiReport.LastName(ficha));
        apply(Id, ficha.Code);
        apply(Caption, TiReport.Caption(ficha));
        apply(Observations, TiReport.Observations(ficha));

        _photoLoaded = ficha.PhotoLoaded;
        NotifyPhoto();
    }

    /// <summary>Otra foto en lugar de la recortada de la ficha, del portapapeles o de un archivo.</summary>
    public async Task UsePhotoAsync(Func<Task<byte[]?>> load)
    {
        try
        {
            if (await load().ConfigureAwait(true) is not { } image)
            {
                return;
            }

            using var stream = new MemoryStream(image, writable: false);
            ReplacePhotos(_fichaPhoto, new Bitmap(stream));
            Tell("Foto cambiada.", StatusKind.Success);
        }
        catch (InvalidCaptureException e)
        {
            Tell(e.Message, StatusKind.Error);
        }
        catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException or ExternalException)
        {
            Tell("Esa imagen no se puede usar como foto. Prueba con un PNG o un JPG.", StatusKind.Error);
        }
    }

    /// <summary>Pide lo que le falte al informe. False si el usuario lo deja para luego.</summary>
    public async Task<bool> CompleteAsync()
    {
        if (await _complete().ConfigureAwait(true))
        {
            return true;
        }

        Tell("El informe se generará cuando tenga todos los datos.", StatusKind.Info);
        return false;
    }

    public Task SavePngAsync(Func<Task<Stream>> open, string shownName) =>
        SaveAsync(open, shownName, "PNG", (image, destination) => image.Save(destination));

    public Task SavePdfAsync(Func<Task<Stream>> open, string shownName) =>
        SaveAsync(open, shownName, "PDF", ReportPdf.Write);

    private async Task SaveAsync(Func<Task<Stream>> open, string shownName, string format, Action<Bitmap, Stream> write)
    {
        try
        {
            using var image = Render();
            using var destination = await open().ConfigureAwait(true);
            write(image, destination);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell($"No he podido guardar el {format}: " + e.Message, StatusKind.Error);
            return;
        }

        var missing = Missing();
        Tell(
            missing.Length > 0 ? $"{format} guardado, pero le falta {missing}." : $"{format} guardado: " + shownName,
            missing.Length > 0 ? StatusKind.Warning : StatusKind.Success);
    }

    public async Task CopyAsync()
    {
        if (!await CompleteAsync().ConfigureAwait(true))
        {
            return;
        }

        var image = Render();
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
            missing.Length > 0
                ? $"Informe copiado, pero le falta {missing}. Pégalo con Ctrl+V."
                : "Informe copiado como imagen. Pégalo con Ctrl+V donde lo entregues.",
            missing.Length > 0 ? StatusKind.Warning : StatusKind.Success);
    }

    // La hora del informe es la de generarlo, salvo que el usuario la haya escrito a mano.
    private Bitmap Render()
    {
        Date.Follow(TiReport.Date(DateTimeOffset.Now));
        return _render(this);
    }

    private string Missing()
    {
        var missing = new List<string>();
        AddIfEmpty(Agent, "el agente resolutor");
        AddIfEmpty(Ticket, "el ticket");
        AddIfEmpty(Match, "la coincidencia");
        AddIfEmpty(Id.Value, "el ID");

        return missing.Count switch
        {
            0 => "",
            1 => missing[0],
            _ => string.Join(", ", missing.Take(missing.Count - 1)) + " y " + missing[^1],
        };

        void AddIfEmpty(string value, string name)
        {
            if (value.Trim().Length == 0)
            {
                missing.Add(name);
            }
        }
    }

    private void Remember(UserSettings changed, string property)
    {
        if (changed == _settings.Current)
        {
            return;
        }

        if (!_settings.Update(_ => changed))
        {
            Tell("No he podido guardar tus datos; se usarán hasta que cierres Tai.", StatusKind.Warning);
        }

        Notify(property);
        Notify(nameof(NeedsAgent));
    }

    private void Tell(string message, StatusKind kind)
    {
        Feedback = message;
        _showStatus(message, kind);
    }

    // Las fotos anteriores se liberan al cambiarlas; las que siguen en uso se conservan.
    private void ReplacePhotos(Bitmap? fichaPhoto, Bitmap? pastedPhoto)
    {
        if (_fichaPhoto != fichaPhoto)
        {
            _fichaPhoto?.Dispose();
            _fichaPhoto = fichaPhoto;
        }

        if (_pastedPhoto != pastedPhoto)
        {
            _pastedPhoto?.Dispose();
            _pastedPhoto = pastedPhoto;
        }

        NotifyPhoto();
    }

    private void NotifyPhoto()
    {
        Notify(nameof(Photo));
        Notify(nameof(HasPhoto));
    }

    private static Bitmap? TryCrop(byte[] capture, Box photo)
    {
        try
        {
            return FacePhoto.Crop(capture, photo);
        }
        catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException)
        {
            return null;
        }
    }
}
