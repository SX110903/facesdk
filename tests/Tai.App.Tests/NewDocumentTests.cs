using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Informes;
using Tai.Core.Penal;
using Tai.Core.Roles;

namespace Tai.App.Tests;

public class NewDocumentTests
{
    [Fact]
    public Task Is_disabled_while_there_is_nothing_to_clear() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var command = bench.Main.NewDocumentCommand;
        var announced = 0;
        command.CanExecuteChanged += (_, _) => announced++;
        Assert.False(command.CanExecute(null));

        await bench.ReadSampleAsync();

        Assert.True(command.CanExecute(null));
        Assert.True(announced > 0);
    });

    [Fact]
    public Task Something_typed_without_a_capture_is_already_something_to_clear() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Report.Ticket = "4821";

        Assert.True(bench.Main.NewDocumentCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Anything_it_would_undo_is_something_to_clear() => Ui.RunAsync(() =>
    {
        var changes = new Action<MainViewModel>[]
        {
            main => main.IsWarrantNeeded = true,
            main => main.PhotoMissing = true,
            main => main.Age.Value = "31",
        };

        foreach (var change in changes)
        {
            using var bench = Workbench.WithCapture();
            var button = new BoundButton(bench.Main);

            change(bench.Main);

            Assert.True(button.IsEnabled);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Fields_typed_by_hand_can_still_be_cleared_once_a_message_has_carried_them() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Main.Code.Value = "#ZT4R";
        bench.Main.IsFemale = true;

        await bench.Main.Lines[0].CopyAsync();

        Assert.True(bench.Main.NewDocumentCommand.CanExecute(null));
        await bench.Main.StartOverAsync();
        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Main.Code.Value);
    });

    [Fact]
    public Task Leaves_tai_as_freshly_opened() => Ui.RunAsync(async () =>
    {
        using var fresh = Workbench.WithCapture();
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        await bench.ReadSampleAsync();
        await main.Lines[0].CopyAsync();
        main.PhotoMissing = true;
        main.IsWarrantNeeded = true;
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        bench.Report.Reason = "Otro motivo";
        bench.Warrant.CaseNumber = "SADJ-2026-0101";
        bench.Warrant.Facts = "Emboscada a dos agentes en Joshua Road.";
        bench.Warrant.Charges.Add(PenalCode.Find("8.7")!);
        bench.Warrant.EvidenceKinds[0].IsChecked = true;
        await bench.Report.CopyAsync();

        await main.StartOverAsync();

        Assert.All(
            new[] { main.Name, main.Code, main.Gender, main.Age, main.Ethnicity, main.Residence, main.ActiveByC, main.Bolos, main.Arrests },
            field => Assert.Equal("", field.Value));
        Assert.False(main.IsMale);
        Assert.False(main.IsFemale);
        Assert.False(main.PhotoMissing);
        Assert.False(main.HasPreview);
        Assert.Null(main.Preview);
        Assert.False(main.IsReading);
        Assert.False(main.IsWarrantNeeded);
        Assert.Equal(
            fresh.Main.Lines.Select(line => (line.Text, line.IsReady, line.IsNext)),
            main.Lines.Select(line => (line.Text, line.IsReady, line.IsNext)));

        Assert.Equal("", bench.Report.Ticket);
        Assert.Equal("", bench.Report.Match);
        Assert.Equal(TiReport.Reason, bench.Report.Reason);
        Assert.Equal(TiReport.RelatedInvestigation, bench.Report.RelatedInvestigation);
        Assert.Equal(fresh.Report.Observations.Value, bench.Report.Observations.Value);
        Assert.Equal("", bench.Report.Caption.Value);
        Assert.False(bench.Report.HasPhoto);
        Assert.Equal(fresh.Report.Feedback, bench.Report.Feedback);

        Assert.Equal("", bench.Warrant.CaseNumber);
        Assert.Equal("", bench.Warrant.Facts);
        Assert.Empty(bench.Warrant.Charges.Chosen);
        Assert.Single(bench.Warrant.Evidence);
        Assert.Equal("", bench.Warrant.FullName.Value);
        Assert.Equal(fresh.Warrant.Feedback, bench.Warrant.Feedback);

        Assert.Equal(fresh.Main.Status, main.Status);
        Assert.Equal(StatusKind.Info, main.StatusKind);
        Assert.False(main.NewDocumentCommand.CanExecute(null));
        Assert.False(main.NewDocumentIsPrimary);
        Assert.Equal(fresh.Main.SnipIsPrimary, main.SnipIsPrimary);
        Assert.Equal(fresh.Main.PasteIsPrimary, main.PasteIsPrimary);
    });

    [Fact]
    public Task Tells_the_window_once_there_is_nothing_left_to_clear() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        await bench.ReadSampleAsync();
        await bench.Report.CopyAsync();
        var button = new BoundButton(main);
        Assert.True(button.IsEnabled);
        Assert.True(button.IsHighlighted);

        await main.StartOverAsync();

        Assert.False(button.IsEnabled);
        Assert.False(button.IsHighlighted);
    });

    [Fact]
    public Task The_messages_start_again_from_the_first() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        await bench.Main.Lines[0].CopyAsync();
        await bench.Main.StartOverAsync();

        bench.Main.Code.Value = "#ZT4R";
        bench.Main.IsFemale = true;

        Assert.True(bench.Main.Lines[0].IsNext);
    });

    [Fact]
    public Task A_capture_still_being_read_does_not_come_back_afterwards() => Ui.RunAsync(async () =>
    {
        using var fresh = Workbench.WithCapture();
        using var bench = Workbench.WithCapture();
        var read = new TaskCompletionSource();
        bench.Recognizer!.Gate = read.Task;
        var reading = bench.ReadSampleAsync();
        Assert.True(bench.Main.IsReading);

        await bench.Main.StartOverAsync();
        read.SetResult();
        await reading;

        Assert.False(bench.Main.IsReading);
        Assert.False(bench.Main.HasPreview);
        Assert.Equal("", bench.Main.Name.Value);
        Assert.Equal(fresh.Main.Status, bench.Main.Status);
        Assert.False(bench.Main.NewDocumentCommand.CanExecute(null));
    });

    [Fact]
    public Task Keeps_what_is_remembered_from_one_time_to_the_next() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Requester = "Luis Vega";
        bench.Report.RequesterDepartment = "Fiscalía";
        bench.Warrant.Prosecutor = "Elena Soto";
        bench.Warrant.Court = "Tribunal de Paleto";
        bench.Warrant.SignPlace = "Paleto Bay";
        bench.Main.Program = "CaraMatch";
        bench.Main.Scope = "nacional";
        bench.Main.DismissWelcomeCommand.Execute(null);

        await bench.Main.StartOverAsync();

        Assert.Equal("Ana Ruiz [1234]", bench.Report.Agent);
        Assert.Equal("Luis Vega", bench.Report.Requester);
        Assert.Equal("Fiscalía", bench.Report.RequesterDepartment);
        Assert.Equal("Elena Soto", bench.Warrant.Prosecutor);
        Assert.Equal("Tribunal de Paleto", bench.Warrant.Court);
        Assert.Equal("Paleto Bay", bench.Warrant.SignPlace);
        Assert.Equal(new RoleTemplate("CaraMatch", "nacional"), bench.Store.Load().Template);
        Assert.Contains("CaraMatch", bench.Main.Lines[1].Text, StringComparison.Ordinal);
        Assert.False(bench.Main.ShowWelcome);
    });

    [Fact]
    public Task Asks_before_throwing_away_what_never_went_out() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Ticket = "4821";
        bench.Dialogs.Answer = _ => false;

        await bench.Main.StartOverAsync();

        var question = Assert.Single(bench.Dialogs.Confirmations);
        Assert.Equal("¿Empezar otro documento?", question.Title);
        Assert.Equal("Lo que has escrito y todavía no has copiado ni guardado se va a perder.", question.Message);
        Assert.Equal("Empezar otro", question.Accept);
        Assert.Equal("Seguir con este", question.Cancel);
        Assert.Equal("4821", bench.Report.Ticket);
        Assert.Equal("Iker Soto", bench.Main.Name.Value);
        Assert.True(bench.Main.HasPreview);

        bench.Dialogs.Answer = _ => true;
        await bench.Main.StartOverAsync();

        Assert.Equal("", bench.Report.Ticket);
        Assert.Equal("", bench.Main.Name.Value);
    });

    [Fact]
    public Task Does_not_ask_when_the_capture_is_all_there_is() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        await bench.Main.StartOverAsync();

        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Main.Name.Value);
    });

    [Fact]
    public Task Does_not_ask_once_what_was_typed_has_gone_out() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        await bench.Report.CopyAsync();

        await bench.Main.StartOverAsync();

        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Report.Ticket);
    });

    [Fact]
    public Task A_field_corrected_by_hand_is_work_until_a_message_carries_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.Name.Value = "Iker Soto Ruiz";
        bench.Dialogs.Answer = _ => false;

        await bench.Main.StartOverAsync();
        Assert.Single(bench.Dialogs.Confirmations);

        await bench.Main.Lines[0].CopyAsync();
        await bench.Main.StartOverAsync();

        Assert.Single(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Main.Name.Value);
    });

    [Fact]
    public Task A_field_corrected_by_hand_goes_out_with_the_report_too() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.Name.Value = "Iker Soto Ruiz";

        await bench.Report.CopyAsync();
        Assert.True(bench.Main.NewDocumentIsPrimary);
        await bench.Main.StartOverAsync();

        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Main.Name.Value);
    });

    [Fact]
    public Task What_was_corrected_in_a_ficha_goes_away_with_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.Name.Value = "Iker Soto Ruiz";

        await bench.ReadSampleAsync();
        await bench.Main.StartOverAsync();

        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.Equal("", bench.Main.Name.Value);
    });

    [Fact]
    public Task A_ticked_box_is_not_something_written() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Main.PhotoMissing = true;
        bench.Main.IsWarrantNeeded = true;

        await bench.Main.StartOverAsync();

        Assert.Empty(bench.Dialogs.Confirmations);
        Assert.False(bench.Main.PhotoMissing);
        Assert.False(bench.Main.IsWarrantNeeded);
    });

    [Fact]
    public Task What_is_typed_in_the_request_is_work_too() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Main.IsWarrantNeeded = true;
        bench.Warrant.Facts = "Emboscada a dos agentes en Joshua Road.";
        bench.Dialogs.Answer = _ => false;

        await bench.Main.StartOverAsync();

        Assert.Single(bench.Dialogs.Confirmations);
        Assert.Equal("Emboscada a dos agentes en Joshua Road.", bench.Warrant.Facts);
        Assert.True(bench.Main.IsWarrantNeeded);
    });

    [Fact]
    public Task Is_the_highlighted_button_once_the_report_has_gone_out() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        await bench.ReadSampleAsync();
        var button = new BoundButton(main);
        var announced = new List<string?>();
        main.PropertyChanged += (_, e) => announced.Add(e.PropertyName);
        Assert.False(button.IsHighlighted);
        Assert.True(main.ReportIsPrimary);

        await bench.Report.CopyAsync();

        Assert.True(button.IsHighlighted);
        Assert.False(main.ReportIsPrimary);
        Assert.Contains(nameof(MainViewModel.ReportIsPrimary), announced);

        bench.Report.Ticket = "4821";

        Assert.False(button.IsHighlighted);
        Assert.True(main.ReportIsPrimary);
    });

    [Fact]
    public Task A_correction_after_the_report_went_out_puts_it_back_to_do() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        await bench.ReadSampleAsync();
        await bench.Report.CopyAsync();
        var button = new BoundButton(main);

        main.Name.Value = "Iker Soto Ruiz";
        Assert.False(button.IsHighlighted);
        Assert.True(main.ReportIsPrimary);

        await main.Lines[0].CopyAsync();
        Assert.False(main.NewDocumentIsPrimary);
        Assert.True(main.ReportIsPrimary);

        await bench.Report.CopyAsync();
        Assert.True(button.IsHighlighted);

        main.PhotoMissing = true;
        Assert.False(button.IsHighlighted);
    });

    [Fact]
    public Task A_capture_that_could_not_be_read_can_be_cleared_too() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithoutEngine();
        var button = new BoundButton(bench.Main);
        Assert.False(button.IsEnabled);

        await bench.ReadSampleAsync();
        Assert.True(bench.Main.HasPreview);
        Assert.True(button.IsEnabled);

        await bench.Main.StartOverAsync();
        Assert.False(bench.Main.HasPreview);
        Assert.False(button.IsEnabled);
    });

    [Fact]
    public Task Copying_only_the_messages_does_not_highlight_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        foreach (var line in bench.Main.Lines)
        {
            await line.CopyAsync();
        }

        Assert.False(bench.Main.NewDocumentIsPrimary);
        Assert.True(bench.Main.ReportIsPrimary);
    });

    [Fact]
    public Task For_a_warrant_it_waits_until_both_documents_have_gone_out() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var main = bench.Main;
        await bench.ReadSampleAsync();
        main.IsWarrantNeeded = true;
        bench.Dialogs.Folder = bench.Directory;
        Assert.True(main.SaveBothIsPrimary);
        Assert.False(main.ReportIsPrimary);

        await bench.Report.CopyAsync();

        Assert.False(main.NewDocumentIsPrimary);
        Assert.True(main.SaveBothIsPrimary);

        await main.SaveBothAsync();

        Assert.True(main.NewDocumentIsPrimary);
        Assert.False(main.SaveBothIsPrimary);
    });

    [Fact]
    public Task Another_capture_is_another_job_to_finish() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        await bench.Report.CopyAsync();
        var button = new BoundButton(bench.Main);
        Assert.True(button.IsHighlighted);

        await bench.ReadSampleAsync();

        Assert.False(button.IsHighlighted);
        Assert.True(bench.Main.ReportIsPrimary);
    });

    [Fact]
    public Task The_command_of_the_button_starts_over() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        bench.Main.NewDocumentCommand.Execute(null);
        await Task.Yield();

        Assert.False(bench.Main.HasPreview);
        Assert.Equal("", bench.Main.Name.Value);
    });

    /// <summary>
    /// «Nuevo documento» como lo ve la ventana: activo y destacado según lo último que se le
    /// avisó, que es lo único que llega a un botón enlazado.
    /// </summary>
    private sealed class BoundButton
    {
        public BoundButton(MainViewModel main)
        {
            IsEnabled = main.NewDocumentCommand.CanExecute(null);
            IsHighlighted = main.NewDocumentIsPrimary;
            main.NewDocumentCommand.CanExecuteChanged += (_, _) => IsEnabled = main.NewDocumentCommand.CanExecute(null);
            main.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.NewDocumentIsPrimary))
                {
                    IsHighlighted = main.NewDocumentIsPrimary;
                }
            };
        }

        public bool IsEnabled { get; private set; }

        public bool IsHighlighted { get; private set; }
    }
}
