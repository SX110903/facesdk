using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Tai.App.Informes;
using Tai.App.Ocr;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Tests;
using MainWindow = Tai.App.MainWindow;
using TaiApp = Tai.App.App;

namespace Tai.Capturas;

/// <summary>
/// Genera las capturas de pantalla de la documentación sin abrir ninguna ventana: la app de
/// verdad dibujada con Skia, con la ficha de ejemplo pública y datos inventados.
/// Uso: Tai.Capturas [carpeta de salida] [captura de ejemplo].
/// </summary>
internal static class Program
{
    private static readonly MdcCapture Dario = new()
    {
        Name = "Dario Fuentes",
        Caption = "#PLMX",
        Identification = "#PLMX",
        Gender = "Masculino",
        Residence = "Adams",
        Age = "21",
        Ethnicity = "Caucásica",
        ActiveByC = "0",
        Bolos = "0",
        Arrests = "6",
    };

    public static int Main(string[] args)
    {
        var output = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine("docs", "img"));
        var sample = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine("docs", "img", "ficha-ejemplo.png"));
        if (!File.Exists(sample))
        {
            Console.Error.WriteLine("No encuentro la captura de ejemplo: " + sample);
            return 2;
        }

        Directory.CreateDirectory(output);
        using var session = HeadlessUnitTestSession.StartNew(typeof(Program));
        return session.Dispatch(() => CaptureAllAsync(output, sample), CancellationToken.None).GetAwaiter().GetResult();
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TaiApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont()
        .With(new FontManagerOptions { DefaultFamilyName = TaiApp.FontFamilyName });

    private static async Task<int> CaptureAllAsync(string output, string sample)
    {
        var scratch = Path.Combine(Path.GetTempPath(), "Tai.Capturas", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            await CaptureStartAsync(Path.Combine(scratch, "nuevo.json"), Path.Combine(output, "tai-inicio.png")).ConfigureAwait(true);

            var settingsPath = Path.Combine(scratch, "ajustes.json");
            new SettingsStore(settingsPath).Save(UserSettings.Default with { Agent = "Ana Ruiz [1234]", Requester = "Luis Vega" });

            Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
            await CaptureReadAsync(settingsPath, sample, Path.Combine(output, "tai-ficha.png"), Path.Combine(output, "ventana-informe.png"), Path.Combine(output, "informe-ti.png")).ConfigureAwait(true);
            await CaptureReportDataAsync(settingsPath, sample, Path.Combine(output, "datos-informe.png")).ConfigureAwait(true);

            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
            await CaptureReadAsync(settingsPath, sample, Path.Combine(output, "tai-oscuro.png"), reportWindowPath: null, reportImagePath: null).ConfigureAwait(true);
            return 0;
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    // La primera vez: sin captura y con la tarjeta que pide el nombre del agente.
    private static Task CaptureStartAsync(string settingsPath, string imagePath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();
        Save(window, imagePath);
        window.Close();
        return Task.CompletedTask;
    }

    private static async Task CaptureReadAsync(string settingsPath, string sample, string imagePath, string? reportWindowPath, string? reportImagePath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();

        var main = window.ViewModel;
        await main.LoadFileAsync(sample).ConfigureAwait(true);
        main.Report.Ticket = "4821";
        main.Report.Match = "97 %";
        await main.Lines[0].CopyAsync().ConfigureAwait(true);
        Save(window, imagePath);

        if (reportWindowPath is not null)
        {
            var report = new ReportWindow(main.Report, new NoClipboard());
            report.Show();
            Save(report, reportWindowPath);
            report.Close();
        }

        if (reportImagePath is not null)
        {
            // La imagen que se copia o se guarda, a tamaño de pantalla para la documentación.
            using var full = DocumentImage.Render(main.Report);
            using var png = new MemoryStream();
            full.Save(png);
            png.Position = 0;
            using var half = Bitmap.DecodeToWidth(png, full.PixelSize.Width / 2);
            half.Save(reportImagePath);
            Console.WriteLine($"{reportImagePath} ({half.PixelSize.Width} x {half.PixelSize.Height} px)");
        }

        window.Close();
    }

    // Lo que pregunta Tai al pedir el informe sin haber escrito el ticket ni la coincidencia.
    private static async Task CaptureReportDataAsync(string settingsPath, string sample, string imagePath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();
        await window.ViewModel.LoadFileAsync(sample).ConfigureAwait(true);

        var dialog = new ReportDataWindow(new ReportDataViewModel(window.ViewModel.MissingReportData()));
        dialog.Show();
        Save(dialog, imagePath);
        dialog.Close();
        window.Close();
    }

    private static void Save(Avalonia.Controls.Window window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("La ventana no ha dibujado nada: " + path);
        frame.Save(path);
        Console.WriteLine($"{path} ({frame.PixelSize.Width} x {frame.PixelSize.Height} px)");
    }
}
