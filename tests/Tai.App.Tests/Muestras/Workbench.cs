using Avalonia;
using Avalonia.Media.Imaging;
using Tai.App.Informes;
using Tai.App.Ocr;
using Tai.App.Settings;
using Tai.App.ViewModels;
using Tai.Core.Tests;

namespace Tai.App.Tests.Muestras;

/// <summary>
/// Todo lo que necesita un modelo de la ventana para un test: carpeta temporal propia, ajustes
/// en esa carpeta, portapapeles en memoria y un motor que lee la ficha simulada.
/// </summary>
internal sealed class Workbench : IDisposable
{
    private Workbench(string directory, SampleRecognizer? recognizer, bool renderReports)
    {
        Directory = directory;
        Recognizer = recognizer;
        Store = new SettingsStore(Path.Combine(directory, "ajustes.json"));
        Settings = new SettingsSession(Store);
        Engine = recognizer is null ? new ReadingEngine(MissingEngine.Load) : new ReadingEngine(() => recognizer);
        Main = new MainViewModel(Engine, Settings, Clipboard, renderReports ? DocumentImage.Render : TinyImage, data => AskReportData(data));
    }

    public string Directory { get; }

    public SampleRecognizer? Recognizer { get; }

    public SettingsStore Store { get; }

    public SettingsSession Settings { get; }

    public FakeClipboard Clipboard { get; } = new();

    /// <summary>Hace de diálogo de datos del informe. De entrada acepta sin rellenar nada.</summary>
    public Func<IReadOnlyList<ReportDatum>, Task<bool>> AskReportData { get; set; } = _ => Task.FromResult(true);

    public ReadingEngine Engine { get; }

    public MainViewModel Main { get; }

    public ReportViewModel Report => Main.Report;

    public WarrantRequestViewModel Warrant => Main.Warrant;

    /// <summary>Con la ficha simulada como lectura. Hay que crearlo en el hilo de interfaz.</summary>
    public static Workbench WithCapture(MdcCapture? capture = null, bool renderReports = false) =>
        new(NewDirectory(), new SampleRecognizer(capture ?? new MdcCapture()), renderReports);

    /// <summary>Como una instalación sin motor de lectura.</summary>
    public static Workbench WithoutEngine() => new(NewDirectory(), null, renderReports: false);

    public string CapturePath(int photoHeight = 230) => SampleCapture.WriteTo(Directory, photoHeight);

    public Task ReadSampleAsync(int photoHeight = 230) => Main.LoadFileAsync(CapturePath(photoHeight));

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Una carpeta temporal que no se borra no estropea el test.
        }
    }

    // Para los tests que copian un documento sin mirar la imagen: dibujar la hoja entera sería perder tiempo.
    private static RenderTargetBitmap TinyImage(ExportableDocument document) =>
        new RenderTargetBitmap(new PixelSize(8, 8));

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "Tai.App.Tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(path);
        return path;
    }
}
