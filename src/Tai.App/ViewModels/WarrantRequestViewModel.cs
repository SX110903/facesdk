using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.Core.Fichas;
using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.App.ViewModels;

/// <summary>
/// La Solicitud de Orden de Busca y Captura, con la plantilla de fiscalia-documento. Acompaña a
/// un Informe TI y toma de él el nombre y el código, para que los dos documentos digan siempre lo
/// mismo. El fiscal, el tribunal y el lugar se recuerdan; la causa, los hechos y los delitos son
/// de cada caso y se conservan al cambiar de ficha, porque una causa puede tener varios buscados.
/// </summary>
internal sealed class WarrantRequestViewModel : ExportableDocument
{
    private static readonly Wording Phrases = new(
        Hint: "Haz clic en cualquier texto de la solicitud para cambiarlo.",
        Copied: "Solicitud copiada como imagen. Pégala con Ctrl+V donde la entregues.",
        CopiedIncomplete: "Solicitud copiada, pero le falta {0}. Pégala con Ctrl+V.",
        Pending: "La solicitud se generará cuando tenga todos los datos.",
        SaveTitle: "Guardar la solicitud");

    private readonly SettingsSession _settings;
    private readonly ReportViewModel _recognition;
    private readonly EvidenceViewModel _recognitionEvidence = new(WarrantRequest.RecognitionKind, isRecognition: true);

    private string _caseNumber = string.Empty;
    private string _legalBasis = WarrantRequest.LegalBasis;
    private string _alias = string.Empty;
    private string _birthDate = string.Empty;
    private string _nationality = string.Empty;
    private string _facts = string.Empty;
    private bool _detention = true;
    private bool _homeSearch;
    private bool _alerts;

    public WarrantRequestViewModel(
        SettingsSession settings,
        IClipboardAccess clipboard,
        Func<ExportableDocument, Bitmap> render,
        Action<string, StatusKind> showStatus,
        Func<Task<bool>> complete,
        ReportViewModel recognition)
        : base(clipboard, render, showStatus, complete, Phrases)
    {
        _settings = settings;
        _recognition = recognition;

        Evidence.Add(_recognitionEvidence);
        Evidence.CollectionChanged += OnEvidenceChanged;
        _recognitionEvidence.PropertyChanged += OnEvidenceItemChanged;
        _recognitionEvidence.Edited += OnEvidenceEdited;
        Charges.Changed += (_, _) => MarkEdited();
        foreach (var text in new[] { Date, SignDate, FullName, Identification, LastAddress })
        {
            text.Edited += (_, _) => MarkEdited();
        }

        foreach (var text in new[] { FullName, Identification })
        {
            text.PropertyChanged += (_, _) => NotifyAgreement();
        }

        EvidenceKinds = [.. WarrantRequest.EvidenceKinds.Select(kind => new EvidenceKindOption(kind, Evidence))];
        NumberEvidence();

        AddEvidenceCommand = new DelegateCommand(() => Evidence.Add(new EvidenceViewModel(string.Empty)));
        RemoveEvidenceCommand = new DelegateCommand(parameter =>
        {
            if (parameter is EvidenceViewModel { CanRemove: true } evidence)
            {
                Evidence.Remove(evidence);
            }
        });

        recognition.PropertyChanged += (_, _) => FollowRecognition();
        foreach (var text in new[] { recognition.Date, recognition.FirstName, recognition.LastName, recognition.Id })
        {
            text.PropertyChanged += (_, _) => FollowRecognition();
        }

        FollowRecognition();
        ResetDates();
    }

    public override string Title => "Solicitud de Orden de Busca y Captura";

    public static IReadOnlyList<string> EvidenceKindNames => WarrantRequest.EvidenceKinds;

    public string Prosecutor
    {
        get => _settings.Current.Prosecutor;
        set => Remember(_settings.Current with { Prosecutor = value ?? string.Empty }, nameof(Prosecutor));
    }

    public string Court
    {
        get => _settings.Current.Court;
        set => Remember(_settings.Current with { Court = value ?? string.Empty }, nameof(Court));
    }

    public string SignPlace
    {
        get => _settings.Current.SignPlace;
        set => Remember(_settings.Current with { SignPlace = value ?? string.Empty }, nameof(SignPlace));
    }

    public bool NeedsProsecutor => Prosecutor.Trim().Length == 0;

    public string CaseNumber
    {
        get => _caseNumber;
        set => SetCaseData(ref _caseNumber, value ?? string.Empty);
    }

    public string LegalBasis
    {
        get => _legalBasis;
        set => SetCaseData(ref _legalBasis, value ?? string.Empty);
    }

    public string Alias
    {
        get => _alias;
        set => SetCaseData(ref _alias, value ?? string.Empty);
    }

    public string BirthDate
    {
        get => _birthDate;
        set => SetCaseData(ref _birthDate, value ?? string.Empty);
    }

    public string Nationality
    {
        get => _nationality;
        set => SetCaseData(ref _nationality, value ?? string.Empty);
    }

    public string Facts
    {
        get => _facts;
        set => SetCaseData(ref _facts, value ?? string.Empty);
    }

    /// <summary>Detención y puesta a disposición del tribunal: lo que se pide siempre.</summary>
    public bool Detention
    {
        get => _detention;
        set => SetCaseData(ref _detention, value);
    }

    /// <summary>Autorización de allanamiento para localizar a la persona.</summary>
    public bool HomeSearch
    {
        get => _homeSearch;
        set => SetCaseData(ref _homeSearch, value);
    }

    /// <summary>Emisión de alertas a las unidades policiales.</summary>
    public bool Alerts
    {
        get => _alerts;
        set => SetCaseData(ref _alerts, value);
    }

    public DerivedText Date { get; } = new();

    public DerivedText SignDate { get; } = new();

    public DerivedText FullName { get; } = new();

    public DerivedText Identification { get; } = new();

    public DerivedText LastAddress { get; } = new();

    public ChargeSelection Charges { get; } = new();

    /// <summary>Las pruebas, con el Informe TI siempre en primer lugar.</summary>
    public ObservableCollection<EvidenceViewModel> Evidence { get; } = [];

    public IReadOnlyList<EvidenceKindOption> EvidenceKinds { get; }

    /// <summary>
    /// El reconocimiento facial da un parecido y no vale como prueba única: mientras no haya otra
    /// prueba detallada, la solicitud va coja y conviene avisarlo.
    /// </summary>
    public bool NeedsCorroboration => !Evidence.Any(item => !item.IsRecognition && !item.IsBlank);

    /// <summary>A quién nombra la solicitud: «Marta Ibáñez Cano #ZT4R».</summary>
    public string Person => $"{FullName.Value.Trim()} {Identification.Value.Trim()}".Trim();

    /// <summary>A quién nombra el informe que la acompaña.</summary>
    public string RecognitionPerson => $"{RecognitionName} {_recognition.Id.Value.Trim()}".Trim();

    /// <summary>
    /// La solicitud y el informe nombran a la misma persona. Dejan de hacerlo cuando el nombre o
    /// el código se cambian a mano en uno de los dos, y entonces ya no queda claro a quién se busca.
    /// </summary>
    public bool AgreesWithRecognition =>
        string.Equals(Person, RecognitionPerson, StringComparison.OrdinalIgnoreCase);

    public ICommand AddEvidenceCommand { get; }

    public ICommand RemoveEvidenceCommand { get; }

    private string RecognitionName => $"{_recognition.FirstName.Value} {_recognition.LastName.Value}".Trim();

    public override string SuggestedFileName(string extension) =>
        FileName($"Solicitud de Busca y Captura {FullName.Value} {Identification.Value}", extension);

    /// <summary>El último domicilio conocido es la residencia de la ficha mientras no se escriba otro.</summary>
    public void UseFicha(Ficha ficha) => LastAddress.Follow(ChatText.Clean(ficha.Residence));

    /// <summary>
    /// Otra ficha es otra persona: su nombre, su código, su domicilio y lo que solo se sabía de la
    /// anterior vuelven a empezar. La causa, los hechos, los delitos y las demás pruebas se quedan.
    /// </summary>
    public void UseCapture()
    {
        Set(ref _alias, string.Empty, nameof(Alias));
        Set(ref _birthDate, string.Empty, nameof(BirthDate));
        Set(ref _nationality, string.Empty, nameof(Nationality));
        ForgetPerson();
        FollowRecognition();
    }

    // La fecha es la del día en que se genera, salvo que se haya escrito otra a mano.
    protected override void Refresh()
    {
        var today = WarrantRequest.SignDate(DateTimeOffset.Now);
        Date.Follow(today);
        SignDate.Follow(today);
    }

    protected override void ClearCase()
    {
        CaseNumber = string.Empty;
        LegalBasis = WarrantRequest.LegalBasis;
        Facts = string.Empty;
        Detention = true;
        HomeSearch = false;
        Alerts = false;
        Charges.Clear();
        foreach (var evidence in Evidence.Where(item => item.CanRemove).ToList())
        {
            Evidence.Remove(evidence);
        }

        _recognitionEvidence.Link = string.Empty;
        UseCapture();
        ResetDates();
    }

    protected override string Missing()
    {
        var missing = new List<string>();
        AddIfEmpty(CaseNumber, "el número de causa");
        AddIfEmpty(Prosecutor, "el fiscal solicitante");
        AddIfEmpty(FullName.Value, "el nombre");
        AddIfEmpty(Identification.Value, "el código");
        AddIfEmpty(Facts, "el motivo");
        if (!Charges.HasAny)
        {
            missing.Add("los delitos");
        }

        return Enumerate(missing);

        void AddIfEmpty(string value, string name)
        {
            if (value.Trim().Length == 0)
            {
                missing.Add(name);
            }
        }
    }

    private void ForgetPerson()
    {
        FullName.Reset(string.Empty);
        Identification.Reset(string.Empty);
        LastAddress.Reset(string.Empty);
        _recognitionEvidence.Description.Reset(string.Empty);
    }

    // El nombre y el código son los del informe: así no pueden salir distintos en un documento y en otro.
    private void FollowRecognition()
    {
        var name = RecognitionName;
        FullName.Follow(name);
        Identification.Follow(_recognition.Id.Value);
        _recognitionEvidence.Description.Follow(WarrantRequest.RecognitionSummary(
            _recognition.Ticket, _recognition.Date.Value, _recognition.Match, name, _recognition.Id.Value));
        NotifyAgreement();
    }

    private void NotifyAgreement()
    {
        Notify(nameof(Person));
        Notify(nameof(RecognitionPerson));
        Notify(nameof(AgreesWithRecognition));
    }

    private void ResetDates()
    {
        var today = WarrantRequest.SignDate(DateTimeOffset.Now);
        Date.Reset(today);
        SignDate.Reset(today);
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
        Notify(nameof(NeedsProsecutor));
    }

    private void OnEvidenceChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var removed in e.OldItems?.OfType<EvidenceViewModel>() ?? [])
        {
            removed.PropertyChanged -= OnEvidenceItemChanged;
            removed.Edited -= OnEvidenceEdited;
        }

        foreach (var added in e.NewItems?.OfType<EvidenceViewModel>() ?? [])
        {
            added.PropertyChanged += OnEvidenceItemChanged;
            added.Edited += OnEvidenceEdited;
        }

        NumberEvidence();
        MarkEdited();
    }

    private void OnEvidenceEdited(object? sender, EventArgs e) => MarkEdited();

    private void OnEvidenceItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EvidenceViewModel.Kind) or nameof(EvidenceViewModel.IsBlank))
        {
            RefreshEvidenceState();
        }
    }

    private void NumberEvidence()
    {
        for (var i = 0; i < Evidence.Count; i++)
        {
            Evidence[i].Number = i + 1;
        }

        RefreshEvidenceState();
    }

    private void RefreshEvidenceState()
    {
        foreach (var option in EvidenceKinds)
        {
            option.Refresh();
        }

        Notify(nameof(NeedsCorroboration));
    }
}
