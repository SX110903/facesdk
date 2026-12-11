using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using Tai.App.Diagnostico;
using Tai.App.Dialogos;
using Tai.App.Input;
using Tai.App.Ocr;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.App.ViewModels;

internal enum StatusKind
{
    Info,
    Success,
    Warning,
    Error,
}

internal sealed class MainViewModel : Observable
{
    private const string Male = "Masculino";
    private const string Female = "Femenino";
    private const int PreviewWidth = 900;
    private static readonly TimeSpan SnipTimeout = TimeSpan.FromMinutes(2);

    private static readonly Confirmation DiscardWork = new(
        "¿Empezar otro documento?",
        "Lo que has escrito y todavía no has copiado ni guardado se va a perder.",
        "Empezar otro",
        "Seguir con este");

    private readonly ReadingEngine _engine;
    private readonly SettingsSession _settings;
    private readonly IClipboardAccess _clipboard;
    private readonly IDialogs _dialogs;
    private readonly bool[] _copied = new bool[4];
    private readonly HashSet<ExportableDocument> _wentOut = [];
    private CancellationTokenSource? _currentRead;
    private DateTime? _snipDeadline;
    private bool _filling;
    private bool _fieldsTyped;
    private bool _isWarrantNeeded;

    private Bitmap? _preview;
    private bool _isReading;
    private bool _photoMissing;
    private bool _showTemplate;
    private bool _welcomeDismissed;
    private string _status;
    private StatusKind _statusKind;

    public MainViewModel(
        ReadingEngine engine,
        SettingsSession settings,
        IClipboardAccess clipboard,
        Func<ExportableDocument, Bitmap> render,
        IDialogs dialogs)
    {
        _engine = engine;
        _settings = settings;
        _clipboard = clipboard;
        _dialogs = dialogs;
        _status = Welcome;

        Report = new ReportViewModel(settings, clipboard, render, ShowStatus, CompleteReportAsync);
        Report.UseFicha(CurrentFicha());
        Report.PropertyChanged += OnReportChanged;
        Warrant = new WarrantRequestViewModel(settings, clipboard, render, ShowStatus, CompleteWarrantAsync, Report);
        Warrant.PropertyChanged += OnWarrantChanged;

        PasteCommand = new DelegateCommand(PasteAsync, () => !IsReading);
        CopyLineCommand = new DelegateCommand(CopyLine);
        DismissWelcomeCommand = new DelegateCommand(() => WelcomeDismissed = true);
        SaveBothCommand = new DelegateCommand(SaveBothAsync);
        NewDocumentCommand = new DelegateCommand(StartOverAsync, () => CanStartOver);

        foreach (var document in new ExportableDocument[] { Report, Warrant })
        {
            document.Edited += (_, _) => OnWorkChanged();
            document.Exported += OnDocumentWentOut;
        }

        foreach (var field in Fields)
        {
            field.Edited += OnFieldEdited;
        }

        Gender.Edited += (_, _) =>
        {
            Notify(nameof(IsMale));
            Notify(nameof(IsFemale));
        };

        var lines = new RoleGenerator(Template).Generate(CurrentFicha());
        Lines = new ObservableCollection<RoleLineViewModel>(
            lines.Select((line, i) => new RoleLineViewModel(i + 1, line, clipboard, OnCopyFailed)));
        foreach (var line in Lines)
        {
            line.Copied += OnLineCopied;
        }

        UpdateNext();

        EngineCheck = CheckEngineAsync();
    }

    public EditableField Name { get; } = new("Nombre");

    public EditableField Code { get; } = new("Código");

    public EditableField Gender { get; } = new("Género");

    public EditableField Age { get; } = new("Edad");

    public EditableField Ethnicity { get; } = new("Raza");

    public EditableField Residence { get; } = new("Residencia");

    public EditableField ActiveByC { get; } = new("ByC activos");

    public EditableField Bolos { get; } = new("BOLO");

    public EditableField Arrests { get; } = new("Arrestos");

    public bool IsMale
    {
        get => Gender.Value == Male;
        set
        {
            if (value)
            {
                Gender.Value = Male;
            }
        }
    }

    public bool IsFemale
    {
        get => Gender.Value == Female;
        set
        {
            if (value)
            {
                Gender.Value = Female;
            }
        }
    }

    public ObservableCollection<RoleLineViewModel> Lines { get; }

    public ReportViewModel Report { get; }

    public WarrantRequestViewModel Warrant { get; }

    public DelegateCommand PasteCommand { get; }

    public ICommand CopyLineCommand { get; }

    public ICommand DismissWelcomeCommand { get; }

    public ICommand SaveBothCommand { get; }

    public DelegateCommand NewDocumentCommand { get; }

    /// <summary>La comprobación del motor que arranca con la ventana; los tests la esperan.</summary>
    public Task EngineCheck { get; }

    /// <summary>El recorte de pantalla es cosa de Windows (ms-screenclip:).</summary>
    public static bool CanSnip => OperatingSystem.IsWindows();

    public bool PhotoMissing
    {
        get => _photoMissing;
        set
        {
            if (Set(ref _photoMissing, value))
            {
                // Con foto o sin ella el informe es otro: el que hubiera salido ya no vale.
                _wentOut.Clear();
                Regenerate();
                OnWorkChanged();
            }
        }
    }

    /// <summary>La casilla «Es para una Búsqueda y Captura»: además del informe se prepara la solicitud.</summary>
    public bool IsWarrantNeeded
    {
        get => _isWarrantNeeded;
        set
        {
            if (Set(ref _isWarrantNeeded, value))
            {
                FollowCase();
                OnWorkChanged();
            }
        }
    }

    public string Program
    {
        get => Template.Program;
        set => ChangeTemplate(new RoleTemplate(value, Template.Scope));
    }

    public string Scope
    {
        get => Template.Scope;
        set => ChangeTemplate(new RoleTemplate(Template.Program, value));
    }

    public bool ShowTemplate
    {
        get => _showTemplate;
        set => Set(ref _showTemplate, value);
    }

    /// <summary>La tarjeta de bienvenida pide el agente resolutor una sola vez; se va al rellenarlo o al descartarla.</summary>
    public bool ShowWelcome => Report.NeedsAgent && !_welcomeDismissed;

    public bool WelcomeDismissed
    {
        get => _welcomeDismissed;
        private set
        {
            if (Set(ref _welcomeDismissed, value))
            {
                Notify(nameof(ShowWelcome));
            }
        }
    }

    public Bitmap? Preview
    {
        get => _preview;
        private set
        {
            var previous = _preview;
            if (Set(ref _preview, value))
            {
                previous?.Dispose();
                Notify(nameof(HasPreview));
                Notify(nameof(SnipIsPrimary));
                Notify(nameof(PasteIsPrimary));
                OnWorkChanged();
            }
        }
    }

    public bool HasPreview => Preview is not null;

    // Un solo botón protagonista por paso: capturar hasta que hay imagen, luego copiar o guardar
    // y, cuando el documento ya ha salido, empezar otro.
    public bool SnipIsPrimary => CanSnip && !HasPreview;

    public bool PasteIsPrimary => !CanSnip && !HasPreview;

    public bool ReportIsPrimary => !IsWarrantNeeded && !NewDocumentIsPrimary;

    public bool SaveBothIsPrimary => IsWarrantNeeded && !NewDocumentIsPrimary;

    public bool NewDocumentIsPrimary => IsFinished && !HasPendingWork;

    public bool IsReading
    {
        get => _isReading;
        private set
        {
            if (Set(ref _isReading, value))
            {
                PasteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public StatusKind StatusKind
    {
        get => _statusKind;
        private set
        {
            if (Set(ref _statusKind, value))
            {
                Notify(nameof(IsSuccess));
                Notify(nameof(IsWarning));
                Notify(nameof(IsError));
            }
        }
    }

    public bool IsSuccess => StatusKind == StatusKind.Success;

    public bool IsWarning => StatusKind == StatusKind.Warning;

    public bool IsError => StatusKind == StatusKind.Error;

    private static string Welcome => CanSnip
        ? "Pega una captura de la Ficha Gubernamental con Ctrl+V, recórtala o arrástrala aquí."
        : "Pega una captura de la Ficha Gubernamental con Ctrl+V o arrástrala aquí.";

    private RoleTemplate Template => _settings.Current.Template;

    private IEnumerable<EditableField> Fields =>
        [Name, Code, Gender, Age, Ethnicity, Residence, ActiveByC, Bolos, Arrests];

    // Lo escrito a mano que todavía no ha salido de Tai en un mensaje, una copia o un archivo.
    private bool HasPendingWork => _fieldsTyped || Report.HasPendingEdits || Warrant.HasPendingEdits;

    // Ha salido lo que se quería: el informe y, si es para una busca y captura, también la solicitud.
    private bool IsFinished => _wentOut.Contains(Report) && (!IsWarrantNeeded || _wentOut.Contains(Warrant));

    private bool CanStartOver =>
        HasPreview || IsWarrantNeeded || PhotoMissing || _wentOut.Count > 0 || HasPendingWork
        || Fields.Any(datum => datum.Value.Length > 0);

    public Task LoadFileAsync(string path) => ReadAsync(() => Task.FromResult(CaptureSource.FromFile(path)));

    public Task PasteAsync() => ReadAsync(async () =>
        await _clipboard.GetImageAsync().ConfigureAwait(true)
        ?? throw new InvalidCaptureException(CanSnip
            ? "No hay ninguna imagen en el portapapeles. Haz la captura con Win+Mayús+S o con el botón Recortar."
            : "No hay ninguna imagen en el portapapeles. Copia la captura de la ficha y vuelve a pegar."));

    /// <summary>Abre el recorte de pantalla de Windows y queda a la espera de la imagen.</summary>
    public bool StartSnip()
    {
        if (!CanSnip)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            ShowStatus("No he podido abrir el recorte de Windows. Usa Win+Mayús+S y luego Ctrl+V.", StatusKind.Error);
            return false;
        }

        _snipDeadline = DateTime.UtcNow + SnipTimeout;
        ShowStatus("Selecciona la ficha en la pantalla. La leeré en cuanto la recortes.", StatusKind.Info);
        return true;
    }

    /// <summary>
    /// Se llama cada vez que cambia el portapapeles. Solo cuenta si se pulsó Recortar hace poco
    /// y lo que ha llegado es una imagen; así Tai no lee nada que el usuario no le haya dado.
    /// </summary>
    public async Task<bool> TakeSnipFromClipboardAsync()
    {
        if (_snipDeadline is not { } deadline || DateTime.UtcNow > deadline || !await _clipboard.HasImageAsync().ConfigureAwait(true))
        {
            return false;
        }

        _snipDeadline = null;
        return true;
    }

    /// <summary>Si el usuario vuelve a Tai sin recortar, deja de esperar la imagen.</summary>
    public void CancelSnip() => _snipDeadline = null;

    /// <summary>
    /// «Guardar los dos PDF…»: se pregunta de una vez lo que les falte a los dos documentos, se
    /// elige una carpeta y allí quedan el informe y la solicitud, cada uno con su nombre.
    /// </summary>
    public async Task SaveBothAsync()
    {
        if (!await AskAsync(MissingDataViewModel.ForBoth(MissingDataForBoth())).ConfigureAwait(true))
        {
            ShowStatus("Los dos documentos se generarán cuando tengan todos los datos.", StatusKind.Info);
            return;
        }

        if (!Warrant.AgreesWithRecognition && !await _dialogs.ConfirmAsync(PersonMismatch()).ConfigureAwait(true))
        {
            ShowStatus("Revisa el nombre y el código en el informe y en la solicitud antes de guardarlos.", StatusKind.Info);
            return;
        }

        if (await _dialogs.PickFolderAsync("Carpeta para el informe y la solicitud").ConfigureAwait(true) is not { } folder)
        {
            return;
        }

        var report = Report.SuggestedFileName("pdf");
        var warrant = Warrant.SuggestedFileName("pdf");
        if (!await Report.SavePdfAsync(() => folder.Create(report), report).ConfigureAwait(true))
        {
            return;
        }

        if (!await Warrant.SavePdfAsync(() => folder.Create(warrant), warrant).ConfigureAwait(true))
        {
            ShowStatus("Solo se ha guardado el informe. " + Warrant.Feedback, StatusKind.Error);
            return;
        }

        if (Warrant.NeedsCorroboration)
        {
            ShowStatus(
                $"Guardados los dos PDF en «{folder.Name}». La solicitud solo se apoya en el reconocimiento facial, que no es prueba autónoma: añade otra prueba si la tienes.",
                StatusKind.Warning);
        }
        else
        {
            ShowStatus($"Guardados en «{folder.Name}»: {report} y {warrant}.", StatusKind.Success);
        }
    }

    /// <summary>
    /// «Nuevo documento»: deja Tai como recién abierto para el caso siguiente. Lo que se recuerda
    /// de una vez para otra (quién firma, quién pide, el fiscal, la plantilla) se queda.
    /// </summary>
    public async Task StartOverAsync()
    {
        if (HasPendingWork && !await _dialogs.ConfirmAsync(DiscardWork).ConfigureAwait(true))
        {
            return;
        }

        _currentRead?.Cancel();
        _currentRead = null;
        _snipDeadline = null;
        IsReading = false;
        Preview = null;

        _filling = true;
        try
        {
            foreach (var field in Fields)
            {
                field.Fill(string.Empty, null);
            }

            PhotoMissing = false;
        }
        finally
        {
            _filling = false;
        }

        Array.Clear(_copied);
        IsWarrantNeeded = false;
        Report.Clear();
        Warrant.Clear();
        _fieldsTyped = false;
        _wentOut.Clear();
        Regenerate();
        ShowStatus(Welcome, StatusKind.Info);
        OnWorkChanged();
    }

    /// <summary>
    /// Lo que el informe necesita y aún no tiene, en el orden en que se pregunta: primero lo del
    /// caso, luego lo que no se sacó de la ficha. Vacío cuando se puede generar sin preguntar.
    /// </summary>
    internal IReadOnlyList<MissingDatum> MissingReportData() => Unfilled([.. ReportData(), .. FichaData()]);

    /// <summary>
    /// Lo que le falta a la solicitud: lo suyo, el ticket y la coincidencia del informe que cita
    /// como primera prueba y, si la ficha no lo ha dado, a quién se busca.
    /// </summary>
    internal IReadOnlyList<MissingDatum> MissingWarrantData() =>
        Unfilled([.. WarrantData(), .. RecognitionData(), .. WantedPersonData()]);

    /// <summary>Lo que les falta al informe y a la solicitud cuando se generan juntos.</summary>
    internal IReadOnlyList<MissingDatum> MissingDataForBoth() =>
        Unfilled([.. ReportData(), .. WarrantData(), .. WantedPersonData(), .. FichaData()]);

    /// <summary>Para «Informar de un problema»: el diagnóstico va al portapapeles y el navegador abre el issue.</summary>
    public async Task CopyProblemReportAsync()
    {
        var report = DiagnosticReport.Summary(_engine, Status);
        try
        {
            await _clipboard.SetTextAsync(report).ConfigureAwait(true);
        }
        catch (ExternalException)
        {
            OnCopyFailed();
            return;
        }

        ShowStatus("Diagnóstico copiado. Pégalo en el issue que se abre en el navegador; no lleva datos de la ficha.", StatusKind.Success);
    }

    /// <summary>Un fallo que nadie ha previsto: se cuenta en la barra de estado en vez de cerrar Tai.</summary>
    public void ShowFailure(Exception failure) =>
        ShowStatus("Algo ha fallado: " + failure.Message + " Si vuelve a pasar, usa «Informar de un problema».", StatusKind.Error);

    private async Task CheckEngineAsync()
    {
        try
        {
            await _engine.GetAsync().ConfigureAwait(true);
        }
        catch (EngineUnavailableException e)
        {
            ShowStatus(e.Message, StatusKind.Error);
        }
    }

    private async Task ReadAsync(Func<Task<byte[]>> loadImage)
    {
        // Se carga antes de cancelar la lectura en curso: si esta imagen no vale, aquella sigue.
        if (await LoadAsync(loadImage).ConfigureAwait(true) is not { } capture)
        {
            return;
        }

        _currentRead?.Cancel();
        using var read = new CancellationTokenSource();
        _currentRead = read;

        Preview = capture.Preview;
        IsReading = true;
        ShowStatus("Leyendo la ficha…", StatusKind.Info);

        try
        {
            var clock = Stopwatch.StartNew();
            var recognizer = await _engine.GetAsync().ConfigureAwait(true);
            var reading = await Task.Run(() => new CaptureReader(recognizer).ReadAsync(capture.Image, read.Token), read.Token).ConfigureAwait(true);
            if (_currentRead == read)
            {
                Report.UseCapture(capture.Image, reading.Photo);
                Warrant.UseCapture();
                Fill(reading, clock.Elapsed);
            }
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested)
        {
            // Llegó otra captura antes de terminar esta.
        }
        catch (EngineUnavailableException e) when (_currentRead == read)
        {
            ShowStatus(e.Message, StatusKind.Error);
        }
        catch (Exception e) when (_currentRead == read)
        {
            ShowStatus("No he podido leer la captura: " + e.Message, StatusKind.Error);
        }
        finally
        {
            if (_currentRead == read)
            {
                _currentRead = null;
                IsReading = false;
            }
        }
    }

    private async Task<(byte[] Image, Bitmap Preview)?> LoadAsync(Func<Task<byte[]>> loadImage)
    {
        try
        {
            var image = await loadImage().ConfigureAwait(true);
            return (image, ToPreview(image));
        }
        catch (InvalidCaptureException e)
        {
            ShowStatus(e.Message, StatusKind.Error);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException
                                   or ArgumentException or ExternalException)
        {
            ShowStatus("No he podido abrir esa imagen. Prueba con una captura en PNG o JPG.", StatusKind.Error);
        }

        return null;
    }

    private void Fill(FichaReading reading, TimeSpan elapsed)
    {
        var ficha = reading.Ficha;
        var notes = reading.Notes
            .Where(n => n.Field.HasValue)
            .GroupBy(n => n.Field!.Value)
            .ToDictionary(g => g.Key, g => g.First().Message);

        // Otra ficha es otra persona: lo corregido a mano y lo que ya había salido eran de la anterior.
        _fieldsTyped = false;
        _wentOut.Clear();

        _filling = true;
        try
        {
            Name.Fill(ficha.Name, NoteFor(FichaField.Name));
            Code.Fill(ficha.Code, NoteFor(FichaField.Code));
            Gender.Fill(ficha.Sex switch { Sex.Male => Male, Sex.Female => Female, _ => "" }, NoteFor(FichaField.Sex));
            Age.Fill(Text(ficha.Age), NoteFor(FichaField.Age));
            Ethnicity.Fill(ficha.Ethnicity, NoteFor(FichaField.Ethnicity));
            Residence.Fill(ficha.Residence, NoteFor(FichaField.Residence));
            ActiveByC.Fill(Text(ficha.ActiveByC), NoteFor(FichaField.ActiveByC));
            Bolos.Fill(Text(ficha.Bolos), NoteFor(FichaField.Bolos));
            Arrests.Fill(Text(ficha.Arrests), NoteFor(FichaField.Arrests));
            PhotoMissing = !ficha.PhotoLoaded;
        }
        finally
        {
            _filling = false;
        }

        Array.Clear(_copied);
        Regenerate();
        OnWorkChanged();

        var seconds = Seconds(elapsed);
        if (reading.MissingFields.Count == FichaFields.All.Count)
        {
            ShowStatus("No encuentro una Ficha Gubernamental en la imagen. Recorta solo la ventana del MDC.", StatusKind.Error);
        }
        else if (notes.Count > 0)
        {
            var count = notes.Count == 1 ? "1 campo" : $"{notes.Count} campos";
            ShowStatus($"Leída en {seconds} s. Revisa {count} en ámbar antes de copiar.", StatusKind.Warning);
        }
        else
        {
            ShowStatus($"Leída en {seconds} s. Echa un vistazo a los datos y copia los mensajes.", StatusKind.Success);
        }

        string? NoteFor(FichaField field) => notes.TryGetValue(field, out var note) ? note : null;
    }

    private void Regenerate()
    {
        if (_filling)
        {
            return;
        }

        var ficha = CurrentFicha();
        var lines = new RoleGenerator(Template).Generate(ficha);
        for (var i = 0; i < lines.Count; i++)
        {
            Lines[i].Update(lines[i]);
        }

        Report.UseFicha(ficha);
        Warrant.UseFicha(ficha);
        UpdateNext();
    }

    private Ficha CurrentFicha() => new()
    {
        Name = Name.Value,
        Code = NormalizeCode(Code.Value),
        Sex = Gender.Value switch { Male => Sex.Male, Female => Sex.Female, _ => Sex.Unknown },
        Age = Number(Age.Value),
        Ethnicity = Ethnicity.Value,
        Residence = Residence.Value,
        ActiveByC = Number(ActiveByC.Value),
        Bolos = Number(Bolos.Value),
        Arrests = Number(Arrests.Value),
        PhotoLoaded = !PhotoMissing,
    };

    private void ChangeTemplate(RoleTemplate template)
    {
        if (template == Template)
        {
            return;
        }

        var saved = _settings.Update(current => current with { Template = template });
        Notify(nameof(Program));
        Notify(nameof(Scope));
        Regenerate();

        if (!saved)
        {
            ShowStatus("No he podido guardar la plantilla; se usará hasta que cierres Tai.", StatusKind.Warning);
        }
    }

    private void CopyLine(object? parameter)
    {
        if (int.TryParse(parameter as string, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= 1 && number <= Lines.Count)
        {
            _ = Lines[number - 1].CopyAsync();
        }
    }

    private void OnLineCopied(object? sender, EventArgs e)
    {
        if (sender is RoleLineViewModel line)
        {
            _copied[line.Number - 1] = true;
            _fieldsTyped = false;
            UpdateNext();
        }
    }

    // El protagonista es el primer mensaje listo que aún no se ha copiado desde la última lectura.
    private void UpdateNext()
    {
        var next = Lines.FirstOrDefault(line => line.IsReady && !_copied[line.Number - 1]);
        foreach (var line in Lines)
        {
            line.IsNext = line == next;
        }
    }

    private void OnReportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReportViewModel.NeedsAgent))
        {
            Notify(nameof(ShowWelcome));
        }
    }

    private void OnWarrantChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WarrantRequestViewModel.CaseNumber))
        {
            FollowCase();
        }
    }

    // Con la casilla marcada, el informe cita la causa de la solicitud como investigación relacionada.
    private void FollowCase() => Report.UseCase(IsWarrantNeeded ? Warrant.CaseNumber : string.Empty);

    private void OnFieldEdited(object? sender, EventArgs e)
    {
        // Un dato corregido a mano cambia los mensajes y los documentos: lo que hubiera salido ya no vale.
        if (!_filling)
        {
            _fieldsTyped = true;
            _wentOut.Clear();
        }

        Regenerate();
        OnWorkChanged();
    }

    private void OnDocumentWentOut(object? sender, EventArgs e)
    {
        if (sender is ExportableDocument document)
        {
            _wentOut.Add(document);
        }

        // Lo corregido en la ficha ha salido con el documento.
        _fieldsTyped = false;
        OnWorkChanged();
    }

    // Cuánto hay a medias decide qué botón es el protagonista y si queda algo que limpiar.
    private void OnWorkChanged()
    {
        Notify(nameof(ReportIsPrimary));
        Notify(nameof(SaveBothIsPrimary));
        Notify(nameof(NewDocumentIsPrimary));
        NewDocumentCommand.RaiseCanExecuteChanged();
    }

    private Task<bool> CompleteReportAsync() => AskAsync(MissingDataViewModel.ForReport(MissingReportData()));

    private Task<bool> CompleteWarrantAsync() => AskAsync(MissingDataViewModel.ForWarrant(MissingWarrantData()));

    // Lo escrito en el diálogo no toca nada hasta que se acepta; si se deja para luego, no se genera.
    private async Task<bool> AskAsync(MissingDataViewModel missing)
    {
        if (missing.Data.Count == 0)
        {
            return true;
        }

        if (!await _dialogs.AskMissingDataAsync(missing).ConfigureAwait(true))
        {
            return false;
        }

        missing.Apply();
        return true;
    }

    private IEnumerable<MissingDatum> ReportData() =>
    [
        new TextDatum("Agente resolutor", "Nombre [placa]", Report.Agent, value => Report.Agent = value),
        new TextDatum("Solicitante", "Nombre [placa]", Report.Requester, value => Report.Requester = value),
        .. RecognitionData(),
    ];

    private IEnumerable<MissingDatum> RecognitionData() =>
    [
        new TextDatum("Ticket", "Extraordinario / 0147", Report.Ticket, value => Report.Ticket = value),
        new TextDatum("Coincidencia (%)", "De 0 a 100", Report.Match, value => Report.Match = value),
    ];

    private IEnumerable<MissingDatum> WarrantData() =>
    [
        new TextDatum("Número de causa", "Como figura en la causa", Warrant.CaseNumber, value => Warrant.CaseNumber = value),
        new TextDatum("Fiscal solicitante", "Nombre y apellidos", Warrant.Prosecutor, value => Warrant.Prosecutor = value),
        new TextDatum(
            "Motivo y hechos",
            "Qué pasó, cuándo y dónde, y por qué se pide la detención.",
            Warrant.Facts,
            value => Warrant.Facts = value,
            isLong: true),
        new ChargesDatum("Delitos", Warrant.Charges),
    ];

    private IEnumerable<MissingDatum> WantedPersonData() =>
    [
        new TextDatum(Name.Label, HintFor(Name), Warrant.FullName.Value, value => Give(Name, Warrant.FullName, value)),
        new TextDatum(Code.Label, HintFor(Code), Warrant.Identification.Value, value => Give(Code, Warrant.Identification, value)),
    ];

    private IEnumerable<MissingDatum> FichaData() => Fields.Select(field => field == Gender
        ? new TextDatum(field.Label, "", field.Value, value => field.Value = value, [Male, Female])
        : new TextDatum(field.Label, HintFor(field), field.Value, value => field.Value = value));

    private string HintFor(EditableField field) =>
        field == Code ? "#ABCD"
        : field == Age || field == ActiveByC || field == Bolos || field == Arrests ? "Un número"
        : "Como sale en la ficha";

    private Confirmation PersonMismatch() => new(
        "El informe y la solicitud no nombran a la misma persona",
        $"El informe dice «{Warrant.RecognitionPerson}» y la solicitud, «{Warrant.Person}». "
        + "Si el nombre o el código no coinciden de un documento a otro, no queda claro a quién se busca.",
        "Guardar de todos modos",
        "Revisar");

    private void OnCopyFailed() =>
        ShowStatus("Otro programa tiene ocupado el portapapeles. Vuelve a copiar en un momento.", StatusKind.Warning);

    internal void ShowStatus(string message, StatusKind kind)
    {
        Status = message;
        StatusKind = kind;
    }

    // Un dato que piden los dos documentos se pregunta una sola vez: vale el primero que lo pide.
    private static IReadOnlyList<MissingDatum> Unfilled(IEnumerable<MissingDatum> data) =>
        [.. data.Where(datum => !datum.IsFilled).DistinctBy(datum => datum.Label)];

    // El nombre y el código entran por la ficha, de donde los toman los dos documentos. Si la
    // ficha ya los tiene y la solicitud no, es que se borraron en ella a mano: entonces van directos.
    private static void Give(EditableField field, DerivedText text, string value)
    {
        if (field.Value.Trim().Length == 0)
        {
            field.Value = value;
        }

        if (text.Value.Trim().Length == 0)
        {
            text.Value = value;
        }
    }

    private static string NormalizeCode(string text)
    {
        var code = text.Trim().ToUpperInvariant();
        return code.Length == 0 || code.StartsWith('#') ? code : "#" + code;
    }

    private static int? Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string Text(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? "";

    // Sin libicu no hay cultura española que ponga la coma: se pone a mano.
    private static string Seconds(TimeSpan elapsed) =>
        elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');

    private static Bitmap ToPreview(byte[] image)
    {
        using var stream = new MemoryStream(image, writable: false);
        return CaptureSource.SizeOf(image).Width > PreviewWidth
            ? Bitmap.DecodeToWidth(stream, PreviewWidth)
            : new Bitmap(stream);
    }
}
