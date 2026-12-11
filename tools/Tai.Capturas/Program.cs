using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Tai.App.Dialogos;
using Tai.App.Informes;
using Tai.App.Ocr;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Penal;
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
    // Lo que tardan en acabar las transiciones de color de los botones y los campos.
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(350);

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
            Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
            await CaptureStartAsync(Path.Combine(scratch, "nuevo.json"), Path.Combine(output, "tai-inicio.png")).ConfigureAwait(true);

            var settingsPath = Path.Combine(scratch, "ajustes.json");
            new SettingsStore(settingsPath).Save(UserSettings.Default with { Agent = "Ana Ruiz [1234]", Requester = "Luis Vega" });

            await CaptureReadAsync(settingsPath, sample, output, dark: false).ConfigureAwait(true);
            await CaptureReportDataAsync(settingsPath, sample, Path.Combine(output, "datos-informe.png")).ConfigureAwait(true);
            await CaptureWarrantAsync(settingsPath, sample, output, dark: false).ConfigureAwait(true);
            await CaptureFinishedAsync(settingsPath, sample, Path.Combine(output, "tai-terminado.png"), Path.Combine(output, "pregunta.png")).ConfigureAwait(true);

            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
            await CaptureReadAsync(settingsPath, sample, output, dark: true).ConfigureAwait(true);
            await CaptureWarrantAsync(settingsPath, sample, output, dark: true).ConfigureAwait(true);
            return 0;
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    // La primera vez: sin captura y con la tarjeta que pide el nombre del agente.
    private static async Task CaptureStartAsync(string settingsPath, string imagePath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();
        await SaveAsync(window, imagePath).ConfigureAwait(true);
        window.Close();
    }

    private static async Task CaptureReadAsync(string settingsPath, string sample, string output, bool dark)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();

        var main = window.ViewModel;
        await main.LoadFileAsync(sample).ConfigureAwait(true);
        FillReport(main.Report);
        await main.Lines[0].CopyAsync().ConfigureAwait(true);
        await SaveAsync(window, Path.Combine(output, dark ? "tai-oscuro.png" : "tai-ficha.png")).ConfigureAwait(true);
        window.Columna.ScrollToEnd();
        await SaveAsync(window, Path.Combine(output, dark ? "tarjeta-informe-oscuro.png" : "tarjeta-informe.png")).ConfigureAwait(true);

        if (!dark)
        {
            var report = new DocumentWindow(main.Report, new NoClipboard());
            report.Show();
            await SaveAsync(report, Path.Combine(output, "ventana-informe.png")).ConfigureAwait(true);
            report.Close();
            SaveDocument(main.Report, Path.Combine(output, "informe-ti.png"));
        }

        window.Close();
    }

    private static void FillReport(ReportViewModel report)
    {
        report.Ticket = "4821";
        report.Match = "97 %";
        report.Date.Value = "11/12/2026 10:30 UTC";
        report.AdditionalObservations = "La cámara corporal muestra el mismo distintivo en la chaqueta que el fotograma analizado.";
    }

    // La imagen que se copia o se guarda, a tamaño de pantalla para la documentación.
    private static void SaveDocument(ExportableDocument document, string path)
    {
        using var full = DocumentImage.Render(document);
        using var png = new MemoryStream();
        full.Save(png);
        png.Position = 0;
        using var half = Bitmap.DecodeToWidth(png, full.PixelSize.Width / 2);
        half.Save(path);
        Console.WriteLine($"{path} ({half.PixelSize.Width} x {half.PixelSize.Height} px)");
    }

    // Lo que pregunta Tai al pedir el informe sin haber escrito el ticket ni la coincidencia.
    private static async Task CaptureReportDataAsync(string settingsPath, string sample, string imagePath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();
        await window.ViewModel.LoadFileAsync(sample).ConfigureAwait(true);

        var dialog = new MissingDataWindow(MissingDataViewModel.ForReport(window.ViewModel.MissingReportData()));
        dialog.Show();
        await SaveAsync(dialog, imagePath).ConfigureAwait(true);
        dialog.Close();
        window.Close();
    }

    // Con la casilla de la busca y captura marcada y la columna bajada hasta la tarjeta de la solicitud.
    // Sin más prueba que el informe, la tarjeta enseña el aviso de que hace falta otra.
    private static async Task CaptureWarrantAsync(string settingsPath, string sample, string output, bool dark)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath))) { Height = 1560 };
        window.Show();

        var main = window.ViewModel;
        await main.LoadFileAsync(sample).ConfigureAwait(true);
        FillReport(main.Report);
        main.IsWarrantNeeded = true;

        if (!dark)
        {
            // Lo que pregunta «Guardar los dos PDF…» antes de escribir nada de la causa, con un delito elegido y el buscador a medias.
            var missing = MissingDataViewModel.ForBoth(main.MissingDataForBoth());
            var charges = missing.Data.OfType<ChargesDatum>().Single().Charges;
            charges.Add(PenalCode.Find("8.7")!);
            charges.Search = "robo";
            var dialog = new MissingDataWindow(missing);
            dialog.Show();
            await SaveAsync(dialog, Path.Combine(output, "datos-documentos.png")).ConfigureAwait(true);
            dialog.Close();
        }

        var warrant = main.Warrant;
        warrant.Prosecutor = "Elena Soto";
        warrant.CaseNumber = "SADJ-2026-0101";
        warrant.Date.Value = "11/12/2026";
        warrant.SignDate.Value = warrant.Date.Value;
        warrant.Facts = "La noche del 10/12/2026 dos agentes fueron emboscados en Joshua Road. El autor huyó en un vehículo sin matrícula y no ha sido localizado.";
        warrant.Charges.Add(PenalCode.Find("8.7")!);
        warrant.Charges.Add(PenalCode.Find("9.2")!);
        if (!dark)
        {
            warrant.EvidenceKinds[1].IsChecked = true;
            warrant.Evidence[1].Link = "https://ejemplo.test/video";
            warrant.Evidence[1].Description.Value = "Grabación de la cámara corporal de uno de los agentes: se ve al autor de frente.";
        }

        Dispatcher.UIThread.RunJobs();
        window.Columna.ScrollToEnd();
        await SaveAsync(window, Path.Combine(output, dark ? "tai-solicitud-oscuro.png" : "tai-solicitud.png")).ConfigureAwait(true);

        if (!dark)
        {
            var request = new DocumentWindow(warrant, new NoClipboard());
            request.Show();
            await SaveAsync(request, Path.Combine(output, "ventana-solicitud.png")).ConfigureAwait(true);
            request.Close();
            SaveDocument(warrant, Path.Combine(output, "solicitud-byc.png"));
        }

        window.Close();
    }

    // Con los mensajes copiados y el informe guardado, «Nuevo documento» es el botón protagonista.
    // Y lo que pregunta si queda algo a medias.
    private static async Task CaptureFinishedAsync(string settingsPath, string sample, string imagePath, string questionPath)
    {
        var window = new MainWindow(new ReadingEngine(() => new SampleRecognizer(Dario)), new SettingsSession(new SettingsStore(settingsPath)));
        window.Show();

        var main = window.ViewModel;
        await main.LoadFileAsync(sample).ConfigureAwait(true);
        FillReport(main.Report);
        foreach (var line in main.Lines)
        {
            await line.CopyAsync().ConfigureAwait(true);
        }

        await main.Report.SavePdfAsync(() => Task.FromResult<Stream>(new MemoryStream()), main.Report.SuggestedFileName("pdf")).ConfigureAwait(true);
        await SaveAsync(window, imagePath).ConfigureAwait(true);

        // Con algo escrito después de guardar, «Nuevo documento» pregunta antes de tirarlo.
        main.Report.Ticket = "4822";
        var asking = main.StartOverAsync();
        Dispatcher.UIThread.RunJobs();
        var question = window.OwnedWindows.OfType<ConfirmWindow>().Single();
        await SaveAsync(question, questionPath).ConfigureAwait(true);
        question.Close();
        await asking.ConfigureAwait(true);
        window.Close();
    }

    private static async Task SaveAsync(Window window, string path)
    {
        await Task.Delay(Settle).ConfigureAwait(true);
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("La ventana no ha dibujado nada: " + path);
        frame.Save(path);
        Console.WriteLine($"{path} ({frame.PixelSize.Width} x {frame.PixelSize.Height} px)");
    }
}
