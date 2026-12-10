using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Tai.Core.Fichas;
using Tai.Core.Roles;
using Tai.Informes;
using Tai.Input;
using Tai.Ocr;
using Tai.Settings;
using Tai.ViewModels;

namespace Tai;

/// <summary>
/// <c>Tai.exe --diagnostico informe.txt [captura.png]</c>. Escribe en un archivo lo necesario
/// para reportar un fallo y, si se le da una captura, lo que lee de ella y el informe TI que
/// saldría, en un PNG al lado. En CI sirve de prueba de humo: si termina con 0, la ventana, el
/// OCR y el dibujo del informe se han podido cargar.
/// </summary>
internal static class DiagnosticReport
{
    public const string Flag = "--diagnostico";

    public static int Run(string reportPath, string? imagePath, Action showMainWindow)
    {
        var report = new StringBuilder();
        var exitCode = 0;

        try
        {
            report.AppendLine($"Tai {Assembly.GetExecutingAssembly().GetName().Version}");
            report.AppendLine($"Windows: {WindowsVersion()}");
            report.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");
            report.AppendLine($"Procesador: {RuntimeInformation.ProcessArchitecture}");

            showMainWindow();
            report.AppendLine("Ventana principal: OK");

            var languages = WindowsOcr.InstalledLanguages.Select(l => $"{l.DisplayName} ({l.LanguageTag})").ToList();
            report.AppendLine("Idiomas con OCR: " + (languages.Count > 0 ? string.Join(", ", languages) : "ninguno"));

            if (imagePath is not null)
            {
                ReadSample(imagePath, Path.ChangeExtension(reportPath, ".png"), report);
            }
        }
        catch (Exception e)
        {
            // Aquí se quiere cualquier fallo, sea cual sea, por escrito y con código 1.
            report.AppendLine("ERROR: " + e);
            exitCode = 1;
        }

        File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
        return exitCode;
    }

    private static void ReadSample(string imagePath, string reportImagePath, StringBuilder report)
    {
        var ocr = new WindowsOcr();
        report.AppendLine($"Idioma usado: {ocr.LanguageName}");

        if (!ocr.IsAvailable)
        {
            report.AppendLine("Sin idioma de OCR no se puede leer la captura de prueba.");
            return;
        }

        var image = CaptureSource.FromFile(imagePath);
        var clock = Stopwatch.StartNew();
        var reading = Task.Run(() => new CaptureReader(ocr).ReadAsync(image)).GetAwaiter().GetResult();
        report.AppendLine($"Lectura en {clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)} ms: {reading.Ficha}");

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
        var tiReport = new ReportViewModel(settings, ReportImage.Render, (_, _) => { });
        tiReport.UseCapture(image, reading.Photo);
        tiReport.UseFicha(reading.Ficha);

        var rendered = ReportImage.Render(tiReport);
        PngImage.Save(rendered, reportImagePath);
        report.AppendLine($"Informe TI: {Path.GetFileName(reportImagePath)} ({rendered.PixelWidth} x {rendered.PixelHeight} px)");
    }

    private static string WindowsVersion()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var name = key?.GetValue("ProductName") as string;
        var display = key?.GetValue("DisplayVersion") as string;
        var build = key?.GetValue("CurrentBuild") as string;
        return $"{name} {display} (compilación {build})".Trim();
    }
}
