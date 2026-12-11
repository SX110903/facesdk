using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Fichas;
using Tai.Core.Informes;
using Tai.Core.Penal;

namespace Tai.App.Tests;

public class WarrantRequestViewModelTests
{
    private static readonly Ficha Marta = new()
    {
        Name = "Marta Ibáñez Cano",
        Code = "#ZT4R",
        Sex = Sex.Female,
        Age = 31,
        Ethnicity = "Caucásica",
        Residence = "Vinewood",
    };

    [Fact]
    public Task Starts_like_the_web_form() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;

        Assert.Equal("Solicitud de Orden de Busca y Captura", warrant.Title);
        Assert.Equal(WarrantRequest.LegalBasis, warrant.LegalBasis);
        Assert.Equal(WarrantRequest.Court, warrant.Court);
        Assert.Equal(WarrantRequest.SignPlace, warrant.SignPlace);
        Assert.Equal("", warrant.Prosecutor);
        Assert.True(warrant.NeedsProsecutor);
        Assert.True(warrant.Detention);
        Assert.False(warrant.HomeSearch);
        Assert.False(warrant.Alerts);
        Assert.Empty(warrant.Charges.Chosen);
        Assert.Equal(WarrantRequest.SignDate(DateTimeOffset.Now), warrant.Date.Value);
        Assert.Equal(warrant.Date.Value, warrant.SignDate.Value);
        Assert.Equal(WarrantRequest.EvidenceKinds, warrant.EvidenceKinds.Select(kind => kind.Name));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Takes_the_person_from_the_report_so_both_documents_agree() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Warrant.UseFicha(Marta);

        Assert.Equal("Marta Ibáñez Cano", bench.Warrant.FullName.Value);
        Assert.Equal("#ZT4R", bench.Warrant.Identification.Value);
        Assert.Equal("Vinewood", bench.Warrant.LastAddress.Value);

        bench.Report.LastName.Value = "Ibáñez";
        bench.Report.Id.Value = "#ZT4X";

        Assert.Equal("Marta Ibáñez", bench.Warrant.FullName.Value);
        Assert.Equal("#ZT4X", bench.Warrant.Identification.Value);
        Assert.Equal("Solicitud de Busca y Captura Marta Ibáñez #ZT4X.pdf", bench.Warrant.SuggestedFileName("pdf"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task What_is_typed_in_the_request_stays_until_another_capture() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Warrant.UseFicha(Marta);

        bench.Warrant.FullName.Value = "Marta I. Cano";
        bench.Warrant.LastAddress.Value = "Calle Alta 3, Vinewood";
        bench.Report.FirstName.Value = "Martina";
        bench.Warrant.UseFicha(Marta with { Residence = "Mirror Park" });

        Assert.Equal("Marta I. Cano", bench.Warrant.FullName.Value);
        Assert.Equal("Calle Alta 3, Vinewood", bench.Warrant.LastAddress.Value);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_first_evidence_is_the_report_and_follows_it() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Report.Ticket = "Extraordinario / 0147";
        bench.Report.Match = "96";

        var evidence = Assert.Single(bench.Warrant.Evidence);
        Assert.True(evidence.IsRecognition);
        Assert.False(evidence.CanRemove);
        Assert.Equal(1, evidence.Number);
        Assert.Equal(WarrantRequest.RecognitionKind, evidence.Heading);
        Assert.Equal(
            WarrantRequest.RecognitionSummary("Extraordinario / 0147", bench.Report.Date.Value, "96", "Marta Ibáñez Cano", "#ZT4R"),
            evidence.Description.Value);

        bench.Warrant.RemoveEvidenceCommand.Execute(evidence);

        Assert.Single(bench.Warrant.Evidence);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Ticking_a_kind_adds_an_evidence_to_detail_and_unticking_removes_it() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;
        var video = warrant.EvidenceKinds.Single(kind => kind.Name == "Video de identificación");
        var announced = new List<string?>();
        video.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        video.IsChecked = true;

        Assert.Equal(2, warrant.Evidence.Count);
        Assert.Equal("Video de identificación", warrant.Evidence[1].Kind);
        Assert.Equal(2, warrant.Evidence[1].Number);
        Assert.True(video.IsChecked);
        Assert.Contains(nameof(EvidenceKindOption.IsChecked), announced);

        video.IsChecked = false;

        Assert.Single(warrant.Evidence);
        Assert.False(video.IsChecked);
        return Task.CompletedTask;
    });

    [Fact]
    public Task An_evidence_added_by_hand_ticks_its_kind_once_chosen() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;

        warrant.AddEvidenceCommand.Execute(null);
        var added = warrant.Evidence[1];
        Assert.Equal("Prueba 2", added.Heading);
        Assert.True(added.IsBlank);

        added.Kind = "Testimonios";

        Assert.Equal("Testimonios", added.Heading);
        Assert.True(warrant.EvidenceKinds.Single(kind => kind.Name == "Testimonios").IsChecked);

        warrant.RemoveEvidenceCommand.Execute(added);

        Assert.Single(warrant.Evidence);
        Assert.False(warrant.EvidenceKinds.Single(kind => kind.Name == "Testimonios").IsChecked);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_recognition_alone_needs_something_else_to_back_it() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;
        var announced = new List<string?>();
        warrant.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        Assert.True(warrant.NeedsCorroboration);

        warrant.AddEvidenceCommand.Execute(null);
        Assert.True(warrant.NeedsCorroboration);

        warrant.Evidence[1].Description.Value = "Grabación de la cámara corporal del agente.";

        Assert.False(warrant.NeedsCorroboration);
        Assert.Contains(nameof(WarrantRequestViewModel.NeedsCorroboration), announced);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Another_capture_changes_the_person_and_keeps_the_case() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        var warrant = bench.Warrant;
        warrant.CaseNumber = "SADJ-2026-0101";
        warrant.Facts = "Emboscada a dos agentes en Joshua Road.";
        warrant.Charges.Add(PenalCode.Find("8.7")!);
        warrant.Alias = "El Largo";
        warrant.FullName.Value = "Otro Nombre";
        warrant.EvidenceKinds[1].IsChecked = true;

        await bench.ReadSampleAsync();

        Assert.Equal("SADJ-2026-0101", warrant.CaseNumber);
        Assert.Equal("Emboscada a dos agentes en Joshua Road.", warrant.Facts);
        Assert.Single(warrant.Charges.Chosen);
        Assert.Equal(2, warrant.Evidence.Count);
        Assert.Equal("", warrant.Alias);
        Assert.Equal(bench.Main.Name.Value, warrant.FullName.Value);
        Assert.Equal(bench.Main.Code.Value, warrant.Identification.Value);
        Assert.Equal(bench.Main.Residence.Value, warrant.LastAddress.Value);
    });

    [Fact]
    public Task Clearing_starts_another_case_and_keeps_who_signs() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;
        bench.Report.UseFicha(Marta);
        warrant.UseFicha(Marta);
        warrant.Prosecutor = "Elena Soto";
        warrant.CaseNumber = "SADJ-2026-0101";
        warrant.Facts = "Hechos.";
        warrant.LegalBasis = "Otro fundamento";
        warrant.Detention = false;
        warrant.HomeSearch = true;
        warrant.Alerts = true;
        warrant.Date.Value = "01/01/2026";
        warrant.Charges.Add(PenalCode.Find("8.7")!);
        warrant.AddEvidenceCommand.Execute(null);
        warrant.Evidence[0].Link = "https://ejemplo.test/informe";

        bench.Report.Clear();
        warrant.Clear();

        Assert.Equal("Elena Soto", warrant.Prosecutor);
        Assert.Equal("", warrant.CaseNumber);
        Assert.Equal("", warrant.Facts);
        Assert.Equal(WarrantRequest.LegalBasis, warrant.LegalBasis);
        Assert.True(warrant.Detention);
        Assert.False(warrant.HomeSearch);
        Assert.False(warrant.Alerts);
        Assert.Equal(WarrantRequest.SignDate(DateTimeOffset.Now), warrant.Date.Value);
        Assert.Empty(warrant.Charges.Chosen);
        var evidence = Assert.Single(warrant.Evidence);
        Assert.Equal("", evidence.Link);
        Assert.Equal("", warrant.FullName.Value);
        Assert.Equal("", warrant.Identification.Value);
        Assert.Equal("", warrant.LastAddress.Value);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Remembers_the_prosecutor_the_court_and_the_place() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Warrant.Prosecutor = "Elena Soto";
        bench.Warrant.Court = "Tribunal de Paleto";
        bench.Warrant.SignPlace = "Paleto Bay";

        var stored = bench.Store.Load();
        Assert.Equal("Elena Soto", stored.Prosecutor);
        Assert.Equal("Tribunal de Paleto", stored.Court);
        Assert.Equal("Paleto Bay", stored.SignPlace);
        Assert.False(bench.Warrant.NeedsProsecutor);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Copying_says_what_the_request_still_lacks() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Warrant.Prosecutor = "Elena Soto";
        bench.Warrant.CaseNumber = "SADJ-2026-0101";

        await bench.Warrant.CopyAsync();

        Assert.NotNull(bench.Clipboard.Image);
        Assert.Equal("Solicitud copiada, pero le falta el motivo y los delitos. Pégala con Ctrl+V.", bench.Warrant.Feedback);
        Assert.Equal(StatusKind.Warning, bench.Main.StatusKind);

        bench.Warrant.Facts = "Hechos.";
        bench.Warrant.Charges.Add(PenalCode.Find("8.7")!);
        await bench.Warrant.CopyAsync();

        Assert.Equal("Solicitud copiada como imagen. Pégala con Ctrl+V donde la entregues.", bench.Warrant.Feedback);
        Assert.Equal(StatusKind.Success, bench.Main.StatusKind);
    });

    [Fact]
    public Task The_date_is_the_day_it_is_generated_unless_typed() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Warrant.SignDate.Value = "01/01/2026";

        await bench.Warrant.CopyAsync();

        Assert.Equal(WarrantRequest.SignDate(DateTimeOffset.Now), bench.Warrant.Date.Value);
        Assert.Equal("01/01/2026", bench.Warrant.SignDate.Value);
    });
}
