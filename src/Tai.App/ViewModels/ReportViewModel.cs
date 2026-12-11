using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using Tai.App.Input;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.Core.Fichas;
using Tai.Core.Informes;
using Tai.Core.Ocr;
using Tai.Core.Roles;

namespace Tai.App.ViewModels;

/// <summary>
/// El Informe Técnico TI, con la plantilla de fiscalia-documento. Lo que dice la ficha se rellena
/// solo, quién firma y quién lo pide se recuerdan de una vez para otra, y por cada caso basta con
/// el ticket y el porcentaje. Todo lo demás lleva el valor de la web y se puede cambiar. Antes de
/// generarlo se pide lo que falte, para que nunca salga con huecos.
/// </summary>
internal sealed class ReportViewModel : ExportableDocument, IPhotoHolder
{
    private static readonly Wording Phrases = new(
        Hint: "Haz clic en cualquier texto del informe para cambiarlo.",
        Copied: "Informe copiado como imagen. Pégalo con Ctrl+V donde lo entregues.",
        CopiedIncomplete: "Informe copiado, pero le falta {0}. Pégalo con Ctrl+V.",
        Pending: "El informe se generará cuando tenga todos los datos.",
        SaveTitle: "Guardar el informe");

    private readonly SettingsSession _settings;

    private string _ticket = string.Empty;
    private string _match = string.Empty;
    private string _rolesLink = string.Empty;
    private string _additionalObservations = string.Empty;
    private string _resolverDepartment = TiReport.ResolverDepartment;
    private string _relatedInvestigation = TiReport.RelatedInvestigation;
    private string _reason = TiReport.Reason;
    private string _study = TiReport.Study;
    private string _studyPlace = TiReport.StudyPlace;
    private string _resources = TiReport.Resources;
    private Bitmap? _fichaPhoto;
    private Bitmap? _pastedPhoto;
    private bool _photoLoaded = true;
    private bool _hasCapture;
    private bool _newCapture = true;
    private bool _investigationWritten;

    public ReportViewModel(
        SettingsSession settings,
        IClipboardAccess clipboard,
        Func<ExportableDocument, Bitmap> render,
        Action<string, StatusKind> showStatus,
        Func<Task<bool>> complete)
        : base(clipboard, render, showStatus, complete, Phrases)
    {
        _settings = settings;
        Date.Reset(TiReport.Date(DateTimeOffset.Now));
        foreach (var text in FichaTexts.Append(Date))
        {
            text.Edited += (_, _) => MarkEdited();
        }
    }

    public override string Title => "Informe Técnico TI";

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
        set => SetCaseData(ref _ticket, value ?? string.Empty);
    }

    public string Match
    {
        get => _match;
        set => SetCaseData(ref _match, value ?? string.Empty);
    }

    public string RolesLink
    {
        get => _rolesLink;
        set => SetCaseData(ref _rolesLink, value ?? string.Empty);
    }

    public string AdditionalObservations
    {
        get => _additionalObservations;
        set => SetCaseData(ref _additionalObservations, value ?? string.Empty);
    }

    public string ResolverDepartment
    {
        get => _resolverDepartment;
        set => SetCaseData(ref _resolverDepartment, value ?? string.Empty);
    }

    public string RelatedInvestigation
    {
        get => _relatedInvestigation;
        set
        {
            if (SetCaseData(ref _relatedInvestigation, value ?? string.Empty))
            {
                _investigationWritten = true;
            }
        }
    }

    public string Reason
    {
        get => _reason;
        set => SetCaseData(ref _reason, value ?? string.Empty);
    }

    public string Study
    {
        get => _study;
        set => SetCaseData(ref _study, value ?? string.Empty);
    }

    public string StudyPlace
    {
        get => _studyPlace;
        set => SetCaseData(ref _studyPlace, value ?? string.Empty);
    }

    public string Resources
    {
        get => _resources;
        set => SetCaseData(ref _resources, value ?? string.Empty);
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

    private IEnumerable<DerivedText> FichaTexts => [FirstName, LastName, Id, Caption, Observations];

    public override string SuggestedFileName(string extension) => FileName($"Informe TI {Caption.Value}", extension);

    /// <summary>
    /// Una captura nueva: se recorta su foto y los datos de la ficha vuelven a mandar. Si ya
    /// había otra, la coincidencia y el enlace de los roles eran de esa persona y se van con ella.
    /// </summary>
    public void UseCapture(byte[] capture, Box? photo)
    {
        var fichaPhoto = photo is { } box ? TryCrop(capture, box) : null;
        ReplacePhotos(fichaPhoto, null);
        if (_hasCapture)
        {
            Set(ref _match, string.Empty, nameof(Match));
            Set(ref _rolesLink, string.Empty, nameof(RolesLink));
            Set(ref _additionalObservations, string.Empty, nameof(AdditionalObservations));
        }

        _hasCapture = true;
        _newCapture = true;
        Date.Reset(TiReport.Date(DateTimeOffset.Now));
    }

    /// <summary>
    /// La investigación relacionada es la causa de la busca y captura que acompaña al informe
    /// mientras no se escriba otra cosa a mano. Sin causa vuelve a su valor de partida.
    /// </summary>
    public void UseCase(string caseNumber)
    {
        if (!_investigationWritten)
        {
            var clean = ChatText.Clean(caseNumber);
            Set(ref _relatedInvestigation, clean.Length > 0 ? clean : TiReport.RelatedInvestigation, nameof(RelatedInvestigation));
        }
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
            MarkEdited();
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

    // La hora del informe es la de generarlo, salvo que el usuario la haya escrito a mano.
    protected override void Refresh() => Date.Follow(TiReport.Date(DateTimeOffset.Now));

    protected override void ClearCase()
    {
        Ticket = string.Empty;
        Match = string.Empty;
        RolesLink = string.Empty;
        AdditionalObservations = string.Empty;
        ResolverDepartment = TiReport.ResolverDepartment;
        RelatedInvestigation = TiReport.RelatedInvestigation;
        _investigationWritten = false;
        Reason = TiReport.Reason;
        Study = TiReport.Study;
        StudyPlace = TiReport.StudyPlace;
        Resources = TiReport.Resources;

        ReplacePhotos(null, null);
        _photoLoaded = true;
        _hasCapture = false;
        _newCapture = true;
        foreach (var text in FichaTexts)
        {
            text.Reset(string.Empty);
        }

        Date.Reset(TiReport.Date(DateTimeOffset.Now));
    }

    protected override string Missing()
    {
        var missing = new List<string>();
        AddIfEmpty(Agent, "el agente resolutor");
        AddIfEmpty(Ticket, "el ticket");
        AddIfEmpty(Match, "la coincidencia");
        AddIfEmpty(Id.Value, "el ID");
        return Enumerate(missing);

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
