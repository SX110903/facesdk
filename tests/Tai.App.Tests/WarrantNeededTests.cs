using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Informes;

namespace Tai.App.Tests;

/// <summary>La casilla «Es para una Búsqueda y Captura» y lo que cambia en el informe al marcarla.</summary>
public class WarrantNeededTests
{
    [Fact]
    public Task The_box_starts_unchecked_and_announces_its_changes() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        var announced = new List<string?>();
        main.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
        Assert.False(main.IsWarrantNeeded);
        Assert.False(main.SaveBothIsPrimary);

        main.IsWarrantNeeded = true;

        Assert.Contains(nameof(MainViewModel.IsWarrantNeeded), announced);
        Assert.Contains(nameof(MainViewModel.SaveBothIsPrimary), announced);
        Assert.Contains(nameof(MainViewModel.ReportIsPrimary), announced);
        Assert.True(main.SaveBothIsPrimary);
        Assert.False(main.ReportIsPrimary);
        Assert.True(main.NewDocumentCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_box_is_of_each_case_and_a_new_document_unchecks_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Main.IsWarrantNeeded = true;

        await bench.Main.StartOverAsync();

        Assert.False(bench.Main.IsWarrantNeeded);
        Assert.Empty(bench.Dialogs.Confirmations);
    });

    [Fact]
    public Task Another_capture_keeps_the_box_checked() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.IsWarrantNeeded = true;

        await bench.ReadSampleAsync();

        Assert.True(bench.Main.IsWarrantNeeded);
    });

    [Fact]
    public Task With_the_box_checked_the_report_cites_the_case_as_related_investigation() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var announced = new List<string?>();
        bench.Report.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);

        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.CaseNumber = " SADJ-2026-0101 ";

        Assert.Equal("SADJ-2026-0101", bench.Report.RelatedInvestigation);
        Assert.Contains(nameof(ReportViewModel.RelatedInvestigation), announced);

        bench.Warrant.CaseNumber = "SADJ-2026-0102";
        Assert.Equal("SADJ-2026-0102", bench.Report.RelatedInvestigation);

        bench.Warrant.CaseNumber = "";
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_case_written_before_checking_the_box_is_cited_when_it_is_checked() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Warrant.CaseNumber = "SADJ-2026-0101";
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);

        bench.Main.IsWarrantNeeded = true;
        Assert.Equal("SADJ-2026-0101", bench.Report.RelatedInvestigation);

        bench.Main.IsWarrantNeeded = false;
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_related_investigation_written_by_hand_is_respected() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.RelatedInvestigation = "Operación Alba";

        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.CaseNumber = "SADJ-2026-0101";
        Assert.Equal("Operación Alba", bench.Report.RelatedInvestigation);

        bench.Main.IsWarrantNeeded = false;
        Assert.Equal("Operación Alba", bench.Report.RelatedInvestigation);

        await bench.Main.StartOverAsync();
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);

        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.CaseNumber = "SADJ-2026-0102";
        Assert.Equal("SADJ-2026-0102", bench.Report.RelatedInvestigation);
    });

    [Fact]
    public Task Following_the_case_is_not_something_typed_in_the_report() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.CaseNumber = "SADJ-2026-0101";
        await bench.Warrant.CopyAsync();

        Assert.False(bench.Report.HasPendingEdits);
        Assert.False(bench.Warrant.HasPendingEdits);
    });
}
