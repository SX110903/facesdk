using System.Text.RegularExpressions;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Fichas;
using Tai.Core.Roles;
using Tai.Core.Tests;

namespace Tai.App.Tests;

public class MainViewModelTests
{
    [Fact]
    public Task Fills_the_ficha_from_the_capture() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync();

        var main = bench.Main;
        Assert.Equal("Iker Soto", main.Name.Value);
        Assert.Equal("#KQRT", main.Code.Value);
        Assert.Equal("Masculino", main.Gender.Value);
        Assert.True(main.IsMale);
        Assert.Equal("23", main.Age.Value);
        Assert.Equal("Afroamericano", main.Ethnicity.Value);
        Assert.Equal("Chamber", main.Residence.Value);
        Assert.Equal("1", main.ActiveByC.Value);
        Assert.Equal("0", main.Bolos.Value);
        Assert.Equal("2", main.Arrests.Value);
        Assert.False(main.PhotoMissing);
        Assert.True(main.HasPreview);
        Assert.False(main.IsReading);
        Assert.Equal(StatusKind.Success, main.StatusKind);
    });

    [Fact]
    public Task Tells_the_reading_time_with_a_decimal_comma() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync();

        Assert.Matches(new Regex(@"^Leída en \d+,\d s\. "), bench.Main.Status);
    });

    [Fact]
    public Task Writes_the_four_messages_for_the_ficha_read() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync();

        var expected = new RoleGenerator().Generate(FichaReader.Read(new MdcCapture().ToPage()).Ficha);
        Assert.Equal(expected.Select(l => l.Text), bench.Main.Lines.Select(l => l.Text));
        Assert.Equal(["/me", "/do", "/me", "/do"], bench.Main.Lines.Select(l => l.Command));
        Assert.All(bench.Main.Lines, line => Assert.True(line.IsReady));
    });

    [Fact]
    public Task Highlights_a_doubtful_field_with_its_note() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture(new MdcCapture { Gender = "Xyz" });

        await bench.ReadSampleAsync();

        var main = bench.Main;
        Assert.True(main.Gender.NeedsReview);
        Assert.Contains("Xyz", main.Gender.Note, StringComparison.Ordinal);
        Assert.False(main.Name.NeedsReview);
        Assert.Equal(StatusKind.Warning, main.StatusKind);
        Assert.Contains("Revisa 1 campo", main.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task Editing_a_field_clears_its_note_and_rewrites_the_messages() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture(new MdcCapture { Gender = "Xyz" });
        await bench.ReadSampleAsync();

        bench.Main.IsFemale = true;
        bench.Main.Name.Value = "Lucía Prado";

        var main = bench.Main;
        Assert.False(main.Gender.NeedsReview);
        Assert.Equal("Femenino", main.Gender.Value);
        var expected = new RoleGenerator().Generate(FichaReader.Read(new MdcCapture().ToPage()).Ficha with
        {
            Name = "Lucía Prado",
            Sex = Sex.Female,
        });
        Assert.Equal(expected.Select(l => l.Text), main.Lines.Select(l => l.Text));
        Assert.Equal("Lucía", main.Report.FirstName.Value);
        Assert.Equal("Prado", main.Report.LastName.Value);
    });

    [Fact]
    public Task Copying_a_message_puts_it_in_the_clipboard_and_moves_the_turn_on() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        var main = bench.Main;
        Assert.True(main.Lines[0].IsNext);

        await main.Lines[0].CopyAsync();

        var expected = new RoleGenerator().Generate(FichaReader.Read(new MdcCapture().ToPage()).Ficha);
        Assert.Equal(expected[0].ChatMessage, bench.Clipboard.Text);
        Assert.True(main.Lines[0].JustCopied);
        Assert.False(main.Lines[0].IsNext);
        Assert.True(main.Lines[1].IsNext);
    });

    [Fact]
    public Task The_shortcut_copies_by_number() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        bench.Main.CopyLineCommand.Execute("4");
        await Task.Yield();

        Assert.StartsWith("/do La Ficha Gubernamental mostraría", bench.Clipboard.Text, StringComparison.Ordinal);
    });

    [Fact]
    public Task A_busy_clipboard_is_reported_not_thrown() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Clipboard.Busy = true;

        await bench.Main.Lines[0].CopyAsync();

        Assert.Null(bench.Clipboard.Text);
        Assert.False(bench.Main.Lines[0].JustCopied);
        Assert.Equal(StatusKind.Warning, bench.Main.StatusKind);
        Assert.Contains("portapapeles", bench.Main.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task Messages_wait_for_the_fields_they_need() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        var main = bench.Main;
        Assert.False(main.Lines[0].IsReady);
        Assert.Contains("Falta ", main.Lines[0].MissingHint, StringComparison.Ordinal);
        Assert.True(main.Lines[1].IsReady);
        Assert.Null(main.Lines[1].MissingHint);
        Assert.False(main.Lines[0].CopyCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Without_an_engine_the_error_shows_in_the_status_and_nothing_crashes() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithoutEngine();

        await bench.Main.EngineCheck;
        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.Equal("El motor de lectura no está disponible en esta instalación.", bench.Main.Status);

        await bench.ReadSampleAsync();

        Assert.True(bench.Main.HasPreview);
        Assert.Equal("", bench.Main.Name.Value);
        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.False(bench.Main.IsReading);
    });

    [Fact]
    public Task Pasting_without_an_image_explains_what_to_do() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.Main.PasteAsync();

        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.StartsWith("No hay ninguna imagen en el portapapeles.", bench.Main.Status, StringComparison.Ordinal);
        Assert.False(bench.Main.HasPreview);
    });

    [Fact]
    public Task Pastes_the_image_from_the_clipboard() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Clipboard.ImageToPaste = SampleCapture.Png();

        await bench.Main.PasteAsync();

        Assert.True(bench.Main.HasPreview);
        Assert.Equal("Iker Soto", bench.Main.Name.Value);
    });

    [Fact]
    public Task Rejects_files_that_are_not_images() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var path = Path.Combine(bench.Directory, "notas.txt");
        await File.WriteAllTextAsync(path, "hola");

        await bench.Main.LoadFileAsync(path);

        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.Contains("PNG, JPG, BMP, GIF o WEBP", bench.Main.Status, StringComparison.Ordinal);
        Assert.Equal(0, bench.Recognizer!.Calls);
    });

    [Fact]
    public Task Reports_a_capture_without_a_ficha() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture(new MdcCapture
        {
            Name = "",
            Caption = null,
            Identification = null,
            Gender = "",
            Residence = "",
            Age = "",
            Ethnicity = "",
            ActiveByC = null,
            Bolos = null,
            Arrests = null,
        });

        await bench.ReadSampleAsync();

        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.StartsWith("No encuentro una Ficha Gubernamental", bench.Main.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task The_welcome_card_asks_for_the_agent_once() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        Assert.True(bench.Main.ShowWelcome);

        bench.Report.Agent = "Ana Ruiz [1234]";

        Assert.False(bench.Main.ShowWelcome);
        Assert.False(bench.Report.NeedsAgent);
        Assert.Equal("Ana Ruiz [1234]", bench.Store.Load().Agent);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_welcome_card_can_be_dismissed() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Main.DismissWelcomeCommand.Execute(null);

        Assert.False(bench.Main.ShowWelcome);
        Assert.True(bench.Report.NeedsAgent);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Changing_the_template_rewrites_the_messages_and_is_saved() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Main.Program = "CaraMatch";
        bench.Main.Scope = "nacional";

        Assert.Contains("CaraMatch comenzaría a comparar", bench.Main.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("a nivel nacional", bench.Main.Lines[1].Text, StringComparison.Ordinal);
        Assert.Equal(new RoleTemplate("CaraMatch", "nacional"), bench.Store.Load().Template);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_primary_button_is_capture_first_and_copy_after() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        Assert.Equal(MainViewModel.CanSnip, main.SnipIsPrimary);
        Assert.Equal(!MainViewModel.CanSnip, main.PasteIsPrimary);

        await bench.ReadSampleAsync();

        Assert.False(main.SnipIsPrimary);
        Assert.False(main.PasteIsPrimary);
        Assert.True(main.Lines[0].IsNext);
    });

    [Fact]
    public Task The_problem_report_goes_to_the_clipboard_without_ficha_data() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        await bench.Main.CopyProblemReportAsync();

        var report = bench.Clipboard.Text!;
        Assert.Contains("Motor de lectura: listo", report, StringComparison.Ordinal);
        Assert.Contains("Último estado: Leída en", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Iker", report, StringComparison.Ordinal);
        Assert.DoesNotContain("KQRT", report, StringComparison.Ordinal);
        Assert.Equal(StatusKind.Success, bench.Main.StatusKind);
    });

    [Fact]
    public Task An_unexpected_failure_is_told_in_the_status_bar() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Main.ShowFailure(new InvalidOperationException("se rompió algo"));

        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.Contains("se rompió algo", bench.Main.Status, StringComparison.Ordinal);
        Assert.Contains("Informar de un problema", bench.Main.Status, StringComparison.Ordinal);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Lists_what_the_report_is_missing_in_the_order_it_is_asked() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture(new MdcCapture { Gender = "", Arrests = null });

        var beforeReading = bench.Main.MissingReportData();
        Assert.Equal(
            ["Agente resolutor", "Solicitante", "Ticket", "Coincidencia (%)", "Nombre", "Código", "Género", "Edad", "Raza", "Residencia", "ByC activos", "BOLO", "Arrestos"],
            beforeReading.Select(datum => datum.Label));
        Assert.Equal(["Masculino", "Femenino"], beforeReading.Single(datum => datum.Label == "Género").Choices);

        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        await bench.ReadSampleAsync();

        var afterReading = bench.Main.MissingReportData();
        Assert.Equal(["Solicitante", "Género", "Arrestos"], afterReading.Select(datum => datum.Label));

        afterReading[0].Value = "Luis Vega";
        afterReading[1].Value = "Femenino";
        afterReading[2].Value = "3";
        new ReportDataViewModel(afterReading).Apply();

        Assert.Empty(bench.Main.MissingReportData());
        Assert.True(bench.Main.IsFemale);
        Assert.Equal("Luis Vega", bench.Store.Load().Requester);
        Assert.Contains("femenino", bench.Report.Observations.Value);
        Assert.Contains("3 arrestos", bench.Report.Observations.Value);
    });

    [Fact]
    public Task The_report_data_dialog_knows_when_everything_is_filled_in() => Ui.RunAsync(() =>
    {
        var ticket = new ReportDatum("Ticket", "", "", _ => { });
        var match = new ReportDatum("Coincidencia (%)", "", "", _ => { });
        var dialog = new ReportDataViewModel([ticket, match]);
        var changes = new List<string?>();
        dialog.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Assert.Equal("Al informe le faltan 2 datos", dialog.Title);
        Assert.False(dialog.IsComplete);

        ticket.Value = "4821";
        match.Value = "   ";
        Assert.False(dialog.IsComplete);

        match.Value = "97";
        Assert.True(dialog.IsComplete);
        Assert.Contains(nameof(ReportDataViewModel.IsComplete), changes);
        Assert.Equal("Al informe le falta un dato", new ReportDataViewModel([ticket]).Title);
        return Task.CompletedTask;
    });
}
