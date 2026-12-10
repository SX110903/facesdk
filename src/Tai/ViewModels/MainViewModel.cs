using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tai.Core.Fichas;
using Tai.Core.Ocr;
using Tai.Core.Roles;
using Tai.Input;
using Tai.Ocr;
using Tai.Settings;

namespace Tai.ViewModels;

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

    private readonly CaptureReader _reader;
    private readonly SettingsSession _settings;
    private CancellationTokenSource? _currentRead;
    private DateTime? _snipDeadline;
    private bool _filling;

    private ImageSource? _preview;
    private bool _isReading;
    private bool _photoMissing;
    private string _status = "Pega una captura de la Ficha Gubernamental con Ctrl+V, recórtala o arrástrala aquí.";
    private StatusKind _statusKind;

    public MainViewModel(
        ITextRecognizer recognizer,
        SettingsSession settings,
        Func<ReportViewModel, BitmapSource> renderReport,
        string? startupProblem = null)
    {
        _reader = new CaptureReader(recognizer);
        _settings = settings;
        Report = new ReportViewModel(settings, renderReport, ShowStatus);
        Report.UseFicha(CurrentFicha());

        foreach (var field in Fields)
        {
            field.Edited += (_, _) => Regenerate();
        }

        Gender.Edited += (_, _) =>
        {
            Notify(nameof(IsMale));
            Notify(nameof(IsFemale));
        };

        var lines = new RoleGenerator(Template).Generate(CurrentFicha());
        Lines = new ObservableCollection<RoleLineViewModel>(
            lines.Select((line, i) => new RoleLineViewModel(i + 1, line, OnCopyFailed)));

        PasteCommand = new DelegateCommand(() => _ = PasteAsync(), () => !IsReading);
        CopyLineCommand = new DelegateCommand(CopyLine);

        if (startupProblem is not null)
        {
            ShowStatus(startupProblem, StatusKind.Error);
        }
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

    public ICommand PasteCommand { get; }

    public ICommand CopyLineCommand { get; }

    public bool PhotoMissing
    {
        get => _photoMissing;
        set
        {
            if (Set(ref _photoMissing, value))
            {
                Regenerate();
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

    public ImageSource? Preview
    {
        get => _preview;
        private set
        {
            if (Set(ref _preview, value))
            {
                Notify(nameof(HasPreview));
            }
        }
    }

    public bool HasPreview => Preview is not null;

    public bool IsReading
    {
        get => _isReading;
        private set
        {
            if (Set(ref _isReading, value))
            {
                CommandManager.InvalidateRequerySuggested();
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
        private set => Set(ref _statusKind, value);
    }

    private RoleTemplate Template => _settings.Current.Template;

    private IEnumerable<EditableField> Fields =>
        [Name, Code, Gender, Age, Ethnicity, Residence, ActiveByC, Bolos, Arrests];

    public Task LoadFileAsync(string path) => ReadAsync(() => CaptureSource.FromFile(path));

    public Task PasteAsync() => ReadAsync(() =>
        CaptureSource.FromClipboard()
        ?? throw new InvalidCaptureException("No hay ninguna imagen en el portapapeles. Haz la captura con Win+Mayús+S o con el botón Recortar."));

    /// <summary>Abre el recorte de pantalla de Windows y queda a la espera de la imagen.</summary>
    public bool StartSnip()
    {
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
        ShowStatus("Selecciona la ficha en la pantalla. Tai la leerá en cuanto la recortes.", StatusKind.Info);
        return true;
    }

    /// <summary>
    /// Se llama cada vez que cambia el portapapeles. Solo cuenta si se pulsó Recortar hace poco
    /// y lo que ha llegado es una imagen; así Tai no lee nada que el usuario no le haya dado.
    /// </summary>
    public bool TakeSnipFromClipboard()
    {
        if (_snipDeadline is not { } deadline || DateTime.UtcNow > deadline || !CaptureSource.ClipboardHasImage())
        {
            return false;
        }

        _snipDeadline = null;
        return true;
    }

    /// <summary>Si el usuario vuelve a Tai sin recortar, deja de esperar la imagen.</summary>
    public void CancelSnip() => _snipDeadline = null;

    private async Task ReadAsync(Func<byte[]> loadImage)
    {
        // Se carga antes de cancelar la lectura en curso: si esta imagen no vale, aquella sigue.
        if (Load(loadImage) is not { } capture)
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
            var reading = await Task.Run(() => _reader.ReadAsync(capture.Image, read.Token), read.Token);
            if (_currentRead == read)
            {
                Report.UseCapture(capture.Image, reading.Photo);
                Fill(reading, clock.Elapsed);
            }
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested)
        {
            // Llegó otra captura antes de terminar esta.
        }
        catch (OcrUnavailableException e) when (_currentRead == read)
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

    private (byte[] Image, ImageSource Preview)? Load(Func<byte[]> loadImage)
    {
        try
        {
            var image = loadImage();
            return (image, ToPreview(image));
        }
        catch (InvalidCaptureException e)
        {
            ShowStatus(e.Message, StatusKind.Error);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException
                                   or FormatException or ExternalException)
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

        Regenerate();

        var seconds = elapsed.TotalSeconds.ToString("0.0", CultureInfo.GetCultureInfo("es-ES"));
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

        CommandManager.InvalidateRequerySuggested();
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
        if (int.TryParse(parameter as string, out var number) && number >= 1 && number <= Lines.Count)
        {
            Lines[number - 1].Copy();
        }
    }

    private void OnCopyFailed() =>
        ShowStatus("Otro programa tiene ocupado el portapapeles. Vuelve a copiar en un momento.", StatusKind.Warning);

    private void ShowStatus(string message, StatusKind kind)
    {
        Status = message;
        StatusKind = kind;
    }

    private static string NormalizeCode(string text)
    {
        var code = text.Trim().ToUpperInvariant();
        return code.Length == 0 || code.StartsWith("#", StringComparison.Ordinal) ? code : "#" + code;
    }

    private static int? Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string Text(int? number) => number?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static BitmapImage ToPreview(byte[] image)
    {
        var preview = new BitmapImage();
        using (var stream = new MemoryStream(image))
        {
            preview.BeginInit();
            preview.CacheOption = BitmapCacheOption.OnLoad;
            if (CaptureSource.SizeOf(image).Width > PreviewWidth)
            {
                preview.DecodePixelWidth = PreviewWidth;
            }

            preview.StreamSource = stream;
            preview.EndInit();
        }

        preview.Freeze();
        return preview;
    }
}
