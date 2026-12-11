using System.Text;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Penal;

namespace Tai.App.Tests;

public class SaveBothDocumentsTests
{
    private const string ReportFile = "Informe TI Iker Soto #KQRT.pdf";
    private const string WarrantFile = "Solicitud de Busca y Captura Iker Soto #KQRT.pdf";

    [Fact]
    public Task Asks_once_for_everything_both_documents_lack() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.IsWarrantNeeded = true;
        bench.Dialogs.Fill = _ => false;

        await bench.Main.SaveBothAsync();

        var asked = Assert.Single(bench.Dialogs.Asked);
        Assert.Equal(
            ["Agente resolutor", "Solicitante", "Ticket", "Coincidencia (%)", "Número de causa", "Fiscal solicitante", "Motivo y hechos", "Delitos"],
            asked.Labels());
        Assert.Equal("Generar los dos documentos", asked.Accept);
        Assert.True(asked.Text("Motivo y hechos").IsLong);
        Assert.False(asked.Text("Ticket").IsLong);
        Assert.Empty(bench.Dialogs.FolderTitles);
        Assert.Equal("Los dos documentos se generarán cuando tengan todos los datos.", bench.Main.Status);
        Assert.Equal(StatusKind.Info, bench.Main.StatusKind);
    });

    [Fact]
    public Task Without_a_ficha_it_asks_who_is_wanted_only_once() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        var labels = bench.Main.MissingDataForBoth().Select(datum => datum.Label).ToList();

        Assert.Equal(
            [
                "Agente resolutor", "Solicitante", "Ticket", "Coincidencia (%)",
                "Número de causa", "Fiscal solicitante", "Motivo y hechos", "Delitos",
                "Nombre", "Código", "Género", "Edad", "Raza", "Residencia", "ByC activos", "BOLO", "Arrestos",
            ],
            labels);
        return Task.CompletedTask;
    });

    [Fact]
    public Task What_is_typed_in_the_dialog_only_counts_if_it_is_accepted() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.IsWarrantNeeded = true;
        bench.Dialogs.Folder = bench.Directory;
        bench.Dialogs.Fill = missing =>
        {
            FillIn(missing);
            return false;
        };

        await bench.Main.SaveBothAsync();

        Assert.Equal("", bench.Report.Ticket);
        Assert.Equal("", bench.Report.Agent);
        Assert.Equal("", bench.Warrant.CaseNumber);
        Assert.Equal("", bench.Warrant.Prosecutor);
        Assert.Equal("", bench.Warrant.Facts);
        Assert.Empty(bench.Warrant.Charges.Chosen);
        Assert.Empty(Directory.GetFiles(bench.Directory, "*.pdf"));
    });

    [Fact]
    public Task Saves_the_report_and_the_request_in_the_chosen_folder() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.IsWarrantNeeded = true;
        var folder = Directory.CreateDirectory(Path.Combine(bench.Directory, "Causa 0101")).FullName;
        bench.Dialogs.Folder = folder;
        bench.Dialogs.Fill = missing =>
        {
            FillIn(missing);
            return true;
        };

        await bench.Main.SaveBothAsync();

        Assert.Equal(["Carpeta para el informe y la solicitud"], bench.Dialogs.FolderTitles);
        Assert.Equal(
            [ReportFile, WarrantFile],
            Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("%PDF-", Head(Path.Combine(folder, ReportFile)));
        Assert.Equal("%PDF-", Head(Path.Combine(folder, WarrantFile)));

        Assert.Equal("4821", bench.Report.Ticket);
        Assert.Equal("97", bench.Report.Match);
        Assert.Equal("SADJ-2026-0101", bench.Warrant.CaseNumber);
        Assert.Equal("Emboscada a dos agentes en Joshua Road.", bench.Warrant.Facts);
        Assert.Equal("Código Penal, Art. 8.7", Assert.Single(bench.Warrant.Charges.Chosen).Article);
        var stored = bench.Store.Load();
        Assert.Equal("Ana Ruiz [1234]", stored.Agent);
        Assert.Equal("Luis Vega", stored.Requester);
        Assert.Equal("Elena Soto", stored.Prosecutor);
    });

    [Fact]
    public Task Each_pdf_is_the_page_of_its_own_document() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync(renderReports: true);

        await bench.Main.SaveBothAsync();

        var report = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(Path.Combine(bench.Dialogs.Folder!, ReportFile)));
        var warrant = Encoding.Latin1.GetString(await File.ReadAllBytesAsync(Path.Combine(bench.Dialogs.Folder!, WarrantFile)));
        Assert.All([report, warrant], pdf =>
        {
            Assert.Contains("/Count 1", pdf, StringComparison.Ordinal);
            Assert.Contains("/MediaBox [0 0 596 ", pdf, StringComparison.Ordinal);
        });
        Assert.Contains("(Solicitud de Orden de Busca y Captura)", warrant, StringComparison.Ordinal);
        Assert.DoesNotContain("(Solicitud de Orden de Busca y Captura)", report, StringComparison.Ordinal);
    });

    [Fact]
    public Task Does_not_ask_anything_when_nothing_is_missing() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();

        await bench.Main.SaveBothAsync();

        Assert.Empty(bench.Dialogs.Asked);
        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.True(File.Exists(Path.Combine(bench.Dialogs.Folder!, ReportFile)));
        Assert.True(File.Exists(Path.Combine(bench.Dialogs.Folder!, WarrantFile)));
    });

    [Fact]
    public Task Warns_when_only_the_recognition_backs_the_request() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();

        await bench.Main.SaveBothAsync();

        Assert.Equal(StatusKind.Warning, bench.Main.StatusKind);
        Assert.StartsWith("Guardados los dos PDF en «Causa 0101».", bench.Main.Status, StringComparison.Ordinal);
        Assert.Contains("solo se apoya en el reconocimiento facial", bench.Main.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task Names_the_folder_and_the_files_when_the_request_has_more_evidence() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        bench.Warrant.EvidenceKinds[1].IsChecked = true;
        bench.Warrant.Evidence[1].Description.Value = "Grabación de la cámara corporal del agente.";

        await bench.Main.SaveBothAsync();

        Assert.Equal(StatusKind.Success, bench.Main.StatusKind);
        Assert.Equal($"Guardados en «Causa 0101»: {ReportFile} y {WarrantFile}.", bench.Main.Status);
    });

    [Fact]
    public Task Replaces_what_was_saved_before_with_the_same_name() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        var previous = Path.Combine(bench.Dialogs.Folder!, ReportFile);
        await File.WriteAllTextAsync(previous, new string('x', 50_000));

        await bench.Main.SaveBothAsync();

        Assert.Equal("%PDF-", Head(previous));
        Assert.InRange(new FileInfo(previous).Length, 1, 49_999);
    });

    [Fact]
    public Task Asks_before_saving_two_documents_that_name_different_people() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        bench.Warrant.FullName.Value = "Iker Sotelo";
        bench.Dialogs.Answer = _ => false;

        await bench.Main.SaveBothAsync();

        var question = Assert.Single(bench.Dialogs.Confirmations);
        Assert.Equal("El informe y la solicitud no nombran a la misma persona", question.Title);
        Assert.Contains("«Iker Soto #KQRT»", question.Message, StringComparison.Ordinal);
        Assert.Contains("«Iker Sotelo #KQRT»", question.Message, StringComparison.Ordinal);
        Assert.Equal("Guardar de todos modos", question.Accept);
        Assert.Equal("Revisar", question.Cancel);
        Assert.Empty(bench.Dialogs.FolderTitles);
        Assert.Empty(Directory.GetFiles(bench.Dialogs.Folder!));
        Assert.Equal(StatusKind.Info, bench.Main.StatusKind);
        Assert.StartsWith("Revisa el nombre y el código", bench.Main.Status, StringComparison.Ordinal);

        bench.Dialogs.Answer = _ => true;
        await bench.Main.SaveBothAsync();

        Assert.Equal(2, Directory.GetFiles(bench.Dialogs.Folder!).Length);
    });

    [Fact]
    public Task A_different_code_is_also_a_different_person() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        bench.Warrant.Identification.Value = "#KQRX";
        bench.Dialogs.Answer = _ => false;

        await bench.Main.SaveBothAsync();

        Assert.Single(bench.Dialogs.Confirmations);
        Assert.Empty(Directory.GetFiles(bench.Dialogs.Folder!));
    });

    [Fact]
    public Task Closing_the_folder_picker_saves_nothing_and_says_nothing() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        var folder = bench.Dialogs.Folder!;
        bench.Dialogs.Folder = null;
        var status = bench.Main.Status;

        await bench.Main.SaveBothAsync();

        Assert.Single(bench.Dialogs.FolderTitles);
        Assert.Empty(Directory.GetFiles(folder));
        Assert.Equal(status, bench.Main.Status);
    });

    [Fact]
    public Task If_the_request_cannot_be_written_it_says_only_the_report_was_saved() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();
        var folder = bench.Dialogs.Folder!;

        // Una carpeta con el nombre del archivo impide crearlo.
        Directory.CreateDirectory(Path.Combine(folder, WarrantFile));

        await bench.Main.SaveBothAsync();

        Assert.True(File.Exists(Path.Combine(folder, ReportFile)));
        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.StartsWith("Solo se ha guardado el informe. No he podido guardar el PDF:", bench.Main.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task The_command_of_the_button_does_the_same() => Ui.RunAsync(async () =>
    {
        using var bench = await ReadyAsync();

        bench.Main.SaveBothCommand.Execute(null);
        await Task.Yield();

        Assert.Equal(2, Directory.GetFiles(bench.Dialogs.Folder!).Length);
    });

    // Una ficha leída y todo lo que piden los dos documentos, con una carpeta donde guardarlos.
    private static async Task<Workbench> ReadyAsync(bool renderReports = false)
    {
        var bench = Workbench.WithCapture(renderReports: renderReports);
        await bench.ReadSampleAsync();
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Requester = "Luis Vega";
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.Prosecutor = "Elena Soto";
        bench.Warrant.CaseNumber = "SADJ-2026-0101";
        bench.Warrant.Facts = "Emboscada a dos agentes en Joshua Road.";
        bench.Warrant.Charges.Add(PenalCode.Find("8.7")!);
        bench.Dialogs.Folder = Directory.CreateDirectory(Path.Combine(bench.Directory, "Causa 0101")).FullName;
        return bench;
    }

    private static void FillIn(MissingDataViewModel missing)
    {
        missing.Text("Agente resolutor").Value = "Ana Ruiz [1234]";
        missing.Text("Solicitante").Value = "Luis Vega";
        missing.Text("Ticket").Value = "4821";
        missing.Text("Coincidencia (%)").Value = "97";
        missing.Text("Número de causa").Value = "SADJ-2026-0101";
        missing.Text("Fiscal solicitante").Value = "Elena Soto";
        missing.Text("Motivo y hechos").Value = "Emboscada a dos agentes en Joshua Road.";
        missing.Charges().Add(PenalCode.Find("8.7")!);
        Assert.True(missing.IsComplete);
    }

    private static string Head(string path)
    {
        using var file = File.OpenRead(path);
        var head = new byte[5];
        file.ReadExactly(head);
        return Encoding.ASCII.GetString(head);
    }
}
