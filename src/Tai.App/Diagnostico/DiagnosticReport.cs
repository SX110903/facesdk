using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Tai.App.Informes;
using Tai.App.Input;
using Tai.App.Ocr;
using Tai.App.Platform;
using Tai.App.Settings;
using Tai.App.ViewModels;
using Tai.Core.Fichas;
using Tai.Core.Ocr;
using Tai.Core.Roles;

namespace Tai.App.Diagnostico;

/// <summary>
/// <c>Tai --diagnostico informe.txt [captura.png]</c>. Escribe en un archivo lo necesario para
/// reportar un fallo y, si se le da una captura, lo que lee de ella y el informe TI que saldría,
/// en un PNG al lado. En CI sirve de prueba de humo: si termina con 0, la ventana, el motor de
/// lectura y el dibujo del informe se han podido cargar, y deja escrito cuánto ha tardado cada
/// cosa y la memoria que ocupa Tai en ese sistema. El mismo resumen del entorno es lo que copia
/// el botón «Informar de un problema».
/// </summary>
internal static class DiagnosticReport
{
    public const string Flag = "--diagnostico";

    public static string Version { get; } = typeof(DiagnosticReport).Assembly.GetName().Version?.ToString(3) ?? "desconocida";

    public static Uri IssueUrl { get; } = new(
        "https://github.com/SX110903/facesdk/issues/new?template=error.yml&title="
        + Uri.EscapeDataString($"Problema con Tai {Version}"));

    public static bool TryParse(IReadOnlyList<string> args, out string reportPath, out string? imagePath)
    {
        reportPath = string.Empty;
        imagePath = null;
        if (args.Count < 2 || args[0] != Flag)
        {
            return false;
        }

        reportPath = args[1];
        imagePath = args.Count > 2 ? args[2] : null;
        return true;
    }

    /// <summary>Solo el entorno y el último estado: nada de la ficha ni de la captura.</summary>
    public static string Summary(ReadingEngine engine, string lastStatus)
    {
        var report = new StringBuilder();
        AppendEnvironment(report);
        report.AppendLine("Motor de lectura: " + engine.Status);
        report.AppendLine("Último estado: " + lastStatus);
        return report.ToString();
    }

    public static async Task<int> RunAsync(string reportPath, string? imagePath, ReadingEngine engine, Func<Task> checkMainWindow)
    {
        var report = new StringBuilder();
        var exitCode = 0;

        try
        {
            AppendEnvironment(report);
            report.AppendLine($"Arranque: {Milliseconds(SinceProcessStart())}");

            var clock = Stopwatch.StartNew();
            await checkMainWindow().ConfigureAwait(true);
            report.AppendLine($"Ventana principal: OK ({Milliseconds(clock.Elapsed)})");

            ITextRecognizer? recognizer;
            try
            {
                recognizer = await engine.GetAsync().ConfigureAwait(true);
                report.AppendLine("Motor de lectura: listo");
            }
            catch (EngineUnavailableException e)
            {
                recognizer = null;
                report.AppendLine("Motor de lectura: no disponible. " + e.Message);
            }

            if (imagePath is not null)
            {
                if (recognizer is null)
                {
                    report.AppendLine("Sin motor de lectura no se puede leer la captura de prueba.");
                }
                else
                {
                    await ReadSampleAsync(imagePath, Path.ChangeExtension(reportPath, ".png"), recognizer, report).ConfigureAwait(true);
                }
            }

            report.AppendLine($"Memoria: {Environment.WorkingSet / (1024 * 1024)} MB");
        }
        catch (Exception e)
        {
            // Aquí se quiere cualquier fallo, sea cual sea, por escrito y con código 1.
            report.AppendLine("ERROR: " + e);
            exitCode = 1;
        }

        await File.WriteAllTextAsync(reportPath, report.ToString()).ConfigureAwait(true);
        return exitCode;
    }

    private static void AppendEnvironment(StringBuilder report)
    {
        report.AppendLine($"Tai {Version}");
        report.AppendLine($"Sistema: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        report.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");
    }

    private static async Task ReadSampleAsync(string imagePath, string reportImagePath, ITextRecognizer recognizer, StringBuilder report)
    {
        var image = CaptureSource.FromFile(imagePath);
        var clock = Stopwatch.StartNew();
        var reading = await Task.Run(() => new CaptureReader(recognizer).ReadAsync(image)).ConfigureAwait(true);
        report.AppendLine($"Lectura en {Milliseconds(clock.Elapsed)}: {reading.Ficha}");

        foreach (var note in reading.Notes)
        {
            report.AppendLine("Aviso: " + note.Message);
        }

        foreach (var line in new RoleGenerator().Generate(reading.Ficha))
        {
            report.AppendLine(line.ChatMessage);
        }

        // Ajustes aparte para no tocar los del usuario: el informe sale sin agente ni solicitante.
        var settings = new SettingsSession(new SettingsStore(Path.Combine(Path.GetTempPath(), "Tai", "diagnostico.json")));
        var tiReport = new ReportViewModel(settings, new NoClipboard(), DocumentImage.Render, (_, _) => { }, () => Task.FromResult(true));
        tiReport.UseCapture(image, reading.Photo);
        tiReport.UseFicha(reading.Ficha);

        clock.Restart();
        using var rendered = DocumentImage.Render(tiReport);
        var drawing = clock.Elapsed;
        rendered.Save(reportImagePath);
        report.AppendLine($"Informe TI: {Path.GetFileName(reportImagePath)} ({rendered.PixelSize.Width} x {rendered.PixelSize.Height} px), dibujado en {Milliseconds(drawing)}");
    }

    // Desde que el sistema creó el proceso: cuenta también lo que tarda en cargarse .NET.
    private static TimeSpan SinceProcessStart()
    {
        using var process = Process.GetCurrentProcess();
        return DateTime.Now - process.StartTime;
    }

    private static string Milliseconds(TimeSpan time) => ((long)time.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) + " ms";
}
