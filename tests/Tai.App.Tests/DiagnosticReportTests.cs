using Tai.App.Diagnostico;
using Tai.App.Ocr;
using Tai.App.Tests.Muestras;
using Tai.Core.Tests;

namespace Tai.App.Tests;

public class DiagnosticReportTests
{
    [Fact]
    public void Recognizes_the_command_line_flag()
    {
        Assert.True(DiagnosticReport.TryParse(["--diagnostico", "informe.txt", "captura.png"], out var report, out var image));
        Assert.Equal("informe.txt", report);
        Assert.Equal("captura.png", image);

        Assert.True(DiagnosticReport.TryParse(["--diagnostico", "informe.txt"], out _, out image));
        Assert.Null(image);

        Assert.False(DiagnosticReport.TryParse([], out _, out _));
        Assert.False(DiagnosticReport.TryParse(["--diagnostico"], out _, out _));
        Assert.False(DiagnosticReport.TryParse(["captura.png"], out _, out _));
    }

    [Fact]
    public void The_issue_link_carries_the_version_in_the_title()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", DiagnosticReport.Version);
        Assert.StartsWith("https://github.com/SX110903/facesdk/issues/new?template=error.yml&title=", DiagnosticReport.IssueUrl.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString("Problema con Tai " + DiagnosticReport.Version), DiagnosticReport.IssueUrl.AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public void The_summary_has_the_environment_and_the_engine_state_only()
    {
        var summary = DiagnosticReport.Summary(new ReadingEngine(MissingEngine.Load), "Leída en 0,4 s.");

        var lines = summary.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal("Tai " + DiagnosticReport.Version, lines[0]);
        Assert.StartsWith("Sistema: ", lines[1], StringComparison.Ordinal);
        Assert.StartsWith(".NET: ", lines[2], StringComparison.Ordinal);
        Assert.Equal("Motor de lectura: sin cargar", lines[3]);
        Assert.Equal("Último estado: Leída en 0,4 s.", lines[4]);
        Assert.Equal(5, lines.Length);
    }

    [Fact]
    public Task Reads_the_sample_and_renders_the_report() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var reportPath = Path.Combine(bench.Directory, "informe.txt");

        var exitCode = await DiagnosticReport.RunAsync(reportPath, bench.CapturePath(), bench.Engine, () => Task.CompletedTask);

        Assert.Equal(0, exitCode);
        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Contains("Ventana principal: OK", report, StringComparison.Ordinal);
        Assert.Contains("Motor de lectura: listo", report, StringComparison.Ordinal);
        Assert.Contains("Lectura en ", report, StringComparison.Ordinal);
        Assert.Contains("Iker Soto", report, StringComparison.Ordinal);
        Assert.Contains("/do La Ficha Gubernamental mostraría: Iker Soto, #KQRT", report, StringComparison.Ordinal);
        Assert.Contains("Informe TI: informe.png (1588 x ", report, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(bench.Directory, "informe.png")));
        Assert.Equal('T', report[0]);
    });

    [Fact]
    public Task Says_how_long_each_step_took_and_the_memory_in_use() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var reportPath = Path.Combine(bench.Directory, "informe.txt");

        await DiagnosticReport.RunAsync(reportPath, bench.CapturePath(), bench.Engine, () => Task.CompletedTask);

        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Matches(@"Arranque: \d+ ms", report);
        Assert.Matches(@"Ventana principal: OK \(\d+ ms\)", report);
        Assert.Matches(@"Lectura en \d+ ms: ", report);
        Assert.Matches(@"Informe TI: informe\.png \(\d+ x \d+ px\), dibujado en \d+ ms", report);
        Assert.Matches(@"Memoria: \d+ MB", report);
    });

    [Fact]
    public Task Without_an_engine_it_still_finishes_well() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithoutEngine();
        var reportPath = Path.Combine(bench.Directory, "informe.txt");

        var exitCode = await DiagnosticReport.RunAsync(reportPath, bench.CapturePath(), bench.Engine, () => Task.CompletedTask);

        Assert.Equal(0, exitCode);
        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Contains("Motor de lectura: no disponible. El motor de lectura no está disponible en esta instalación.", report, StringComparison.Ordinal);
        Assert.Contains("Sin motor de lectura no se puede leer la captura de prueba.", report, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(bench.Directory, "informe.png")));
    });

    [Fact]
    public Task A_window_that_fails_to_load_gives_exit_code_1() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var reportPath = Path.Combine(bench.Directory, "informe.txt");

        var exitCode = await DiagnosticReport.RunAsync(reportPath, null, bench.Engine, () => throw new InvalidOperationException("tema roto"));

        Assert.Equal(1, exitCode);
        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Contains("ERROR: System.InvalidOperationException: tema roto", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Ventana principal: OK", report, StringComparison.Ordinal);
    });

    [Fact]
    public Task Notes_from_the_reading_are_written_as_warnings() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture(new MdcCapture { Gender = "Xyz" });
        var reportPath = Path.Combine(bench.Directory, "informe.txt");

        await DiagnosticReport.RunAsync(reportPath, bench.CapturePath(), bench.Engine, () => Task.CompletedTask);

        Assert.Contains("Aviso: ", await File.ReadAllTextAsync(reportPath), StringComparison.Ordinal);
    });
}
