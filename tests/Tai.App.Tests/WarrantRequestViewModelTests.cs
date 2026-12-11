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

    [Fact]
    public Task Lists_what_the_request_is_missing_in_the_order_it_is_asked() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        Assert.Equal(
            ["Número de causa", "Fiscal solicitante", "Motivo y hechos", "Delitos", "Ticket", "Coincidencia (%)", "Nombre", "Código"],
            bench.Main.MissingWarrantData().Select(datum => datum.Label));

        await bench.ReadSampleAsync();
        bench.Warrant.Prosecutor = "Elena Soto";
        bench.Report.Ticket = "4821";

        Assert.Equal(
            ["Número de causa", "Motivo y hechos", "Delitos", "Coincidencia (%)"],
            bench.Main.MissingWarrantData().Select(datum => datum.Label));
    });

    [Fact]
    public Task Copying_asks_for_what_the_request_lacks_and_waits_if_it_is_left_for_later() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Dialogs.Fill = _ => false;

        await bench.Warrant.CopyAsync();

        var asked = Assert.Single(bench.Dialogs.Asked);
        Assert.Equal("Generar la solicitud", asked.Accept);
        Assert.Equal(
            ["Número de causa", "Fiscal solicitante", "Motivo y hechos", "Delitos", "Ticket", "Coincidencia (%)"],
            asked.Labels());
        Assert.Null(bench.Clipboard.Image);
        Assert.Equal("La solicitud se generará cuando tenga todos los datos.", bench.Warrant.Feedback);
        Assert.Equal(StatusKind.Info, bench.Main.StatusKind);
    });

    [Fact]
    public Task Copies_once_what_it_lacked_is_filled_in() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        bench.Dialogs.Fill = missing =>
        {
            missing.Text("Número de causa").Value = "SADJ-2026-0101";
            missing.Text("Fiscal solicitante").Value = "Elena Soto";
            missing.Text("Motivo y hechos").Value = "Emboscada a dos agentes en Joshua Road.";
            missing.Charges().Add(PenalCode.Find("8.7")!);
            return true;
        };

        await bench.Warrant.CopyAsync();

        Assert.NotNull(bench.Clipboard.Image);
        Assert.Equal("SADJ-2026-0101", bench.Warrant.CaseNumber);
        Assert.Equal("Elena Soto", bench.Store.Load().Prosecutor);
        Assert.Equal("Emboscada a dos agentes en Joshua Road.", bench.Warrant.Facts);
        Assert.Single(bench.Warrant.Charges.Chosen);
        Assert.Equal("Solicitud copiada como imagen. Pégala con Ctrl+V donde la entregues.", bench.Warrant.Feedback);
    });

    [Fact]
    public Task The_person_asked_for_the_request_enters_through_the_ficha() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var missing = MissingDataViewModel.ForWarrant(bench.Main.MissingWarrantData());

        missing.Text("Nombre").Value = "Marta Ibáñez Cano";
        missing.Text("Código").Value = "zt4r";
        missing.Apply();

        Assert.Equal("Marta Ibáñez Cano", bench.Main.Name.Value);
        Assert.Equal("Marta", bench.Report.FirstName.Value);
        Assert.Equal("#ZT4R", bench.Report.Id.Value);
        Assert.Equal("Marta Ibáñez Cano", bench.Warrant.FullName.Value);
        Assert.Equal("#ZT4R", bench.Warrant.Identification.Value);
        Assert.True(bench.Warrant.AgreesWithRecognition);
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_name_erased_in_the_request_is_asked_again_and_goes_straight_to_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Warrant.FullName.Value = "";

        var missing = MissingDataViewModel.ForWarrant(bench.Main.MissingWarrantData());
        Assert.Contains("Nombre", missing.Labels());
        Assert.DoesNotContain("Código", missing.Labels());

        missing.Text("Nombre").Value = "Iker Soto Ruiz";
        missing.Apply();

        Assert.Equal("Iker Soto Ruiz", bench.Warrant.FullName.Value);
        Assert.Equal("Iker Soto", bench.Main.Name.Value);
    });

    [Fact]
    public Task Notices_when_it_stops_naming_the_person_of_the_report() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        var warrant = bench.Warrant;
        var announced = new List<string?>();
        warrant.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
        Assert.True(warrant.AgreesWithRecognition);
        Assert.Equal("Iker Soto #KQRT", warrant.Person);
        Assert.Equal("Iker Soto #KQRT", warrant.RecognitionPerson);

        warrant.FullName.Value = "Iker Sotelo";

        Assert.False(warrant.AgreesWithRecognition);
        Assert.Equal("Iker Sotelo #KQRT", warrant.Person);
        Assert.Contains(nameof(WarrantRequestViewModel.AgreesWithRecognition), announced);

        warrant.FullName.Value = "IKER SOTO";
        Assert.True(warrant.AgreesWithRecognition);

        announced.Clear();
        bench.Report.Id.Value = "#KQRX";

        Assert.True(warrant.AgreesWithRecognition);
        Assert.Equal("#KQRX", warrant.Identification.Value);
        Assert.Contains(nameof(WarrantRequestViewModel.RecognitionPerson), announced);
    });

    [Fact]
    public Task Another_capture_makes_both_documents_agree_again() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Warrant.Identification.Value = "#OTRO";
        Assert.False(bench.Warrant.AgreesWithRecognition);

        await bench.ReadSampleAsync();

        Assert.True(bench.Warrant.AgreesWithRecognition);
    });

    [Fact]
    public Task Knows_when_something_typed_has_not_gone_out_yet() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;
        var edits = 0;
        warrant.Edited += (_, _) => edits++;
        Assert.False(warrant.HasPendingEdits);

        warrant.CaseNumber = "SADJ-2026-0101";
        Assert.True(warrant.HasPendingEdits);
        Assert.Equal(1, edits);

        await warrant.CopyAsync();
        Assert.False(warrant.HasPendingEdits);

        warrant.Charges.Add(PenalCode.Find("8.7")!);
        Assert.True(warrant.HasPendingEdits);

        await warrant.SavePdfAsync(() => Task.FromResult<Stream>(new MemoryStream()), "solicitud.pdf");
        Assert.False(warrant.HasPendingEdits);

        warrant.EvidenceKinds[0].IsChecked = true;
        Assert.True(warrant.HasPendingEdits);

        await warrant.CopyAsync();
        warrant.Evidence[1].Link = "https://ejemplo.test/foto";
        Assert.True(warrant.HasPendingEdits);

        await warrant.CopyAsync();
        warrant.LastAddress.Value = "Calle Alta 3, Vinewood";
        Assert.True(warrant.HasPendingEdits);

        warrant.Clear();
        Assert.False(warrant.HasPendingEdits);
    });

    [Fact]
    public Task What_comes_from_the_ficha_is_not_something_typed() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync();
        bench.Report.Ticket = "4821";
        await bench.Report.CopyAsync();
        await bench.ReadSampleAsync();

        Assert.False(bench.Warrant.HasPendingEdits);
        Assert.False(bench.Report.HasPendingEdits);
    });

    [Fact]
    public Task What_another_capture_forgets_is_not_something_typed_either() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Warrant.Alias = "El Largo";
        bench.Warrant.BirthDate = "04/02/1999";
        bench.Warrant.Nationality = "Estadounidense";
        await bench.Warrant.CopyAsync();

        await bench.ReadSampleAsync();

        Assert.Equal("", bench.Warrant.Alias);
        Assert.False(bench.Warrant.HasPendingEdits);
    });
}
