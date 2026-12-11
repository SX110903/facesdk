using System.Text;
using Avalonia;
using Tai.App.Input;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Fichas;
using Tai.Core.Informes;

namespace Tai.App.Tests;

public class ReportViewModelTests
{
    private static readonly Ficha Marta = new()
    {
        Name = "Marta Ibáñez Cano",
        Code = "#ZT4R",
        Sex = Sex.Female,
        Age = 31,
        Ethnicity = "Caucásica",
        Residence = "Vinewood",
        ActiveByC = 0,
        Bolos = 1,
        Arrests = 3,
    };

    [Fact]
    public Task Takes_its_texts_from_the_ficha() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Report.UseFicha(Marta);

        var report = bench.Report;
        Assert.Equal(TiReport.FirstName(Marta), report.FirstName.Value);
        Assert.Equal(TiReport.LastName(Marta), report.LastName.Value);
        Assert.Equal("#ZT4R", report.Id.Value);
        Assert.Equal("Marta Ibáñez Cano #ZT4R", report.Caption.Value);
        Assert.Equal(TiReport.Observations(Marta), report.Observations.Value);
        Assert.Equal(TiReport.Date(DateTimeOffset.Now), report.Date.Value);
        Assert.Equal("Informe TI Marta Ibáñez Cano #ZT4R.png", report.SuggestedFileName("png"));
        Assert.Equal("Informe TI Marta Ibáñez Cano #ZT4R.pdf", report.SuggestedFileName("pdf"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Another_capture_forgets_the_match_of_the_previous_person() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.Ticket = "Extraordinario / 0147";
        bench.Report.Match = "96";
        bench.Report.RolesLink = "https://ejemplo.test/roles";

        // Lo escrito antes de la primera captura es de esa persona y se queda.
        bench.Report.UseCapture(SampleCapture.Png(), null);
        Assert.Equal("96", bench.Report.Match);

        bench.Report.UseCapture(SampleCapture.Png(), null);

        Assert.Equal("Extraordinario / 0147", bench.Report.Ticket);
        Assert.Equal("", bench.Report.Match);
        Assert.Equal("", bench.Report.RolesLink);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Clearing_starts_another_case_and_keeps_who_signs() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var report = bench.Report;
        report.Agent = "Ana Ruiz [1234]";
        report.UseFicha(Marta);
        await report.UsePhotoAsync(() => Task.FromResult<byte[]?>(SampleCapture.Png()));
        report.Ticket = "Extraordinario / 0147";
        report.Match = "96";
        report.Reason = "Otro motivo";
        report.AdditionalObservations = "Segundo fotograma revisado.";
        report.Observations.Value = "Notas a mano.";
        Assert.True(report.HasPhoto);

        report.Clear();

        Assert.Equal("Ana Ruiz [1234]", report.Agent);
        Assert.Equal("", report.Ticket);
        Assert.Equal("", report.Match);
        Assert.Equal(TiReport.Reason, report.Reason);
        Assert.Equal("", report.FirstName.Value);
        Assert.Equal("", report.Id.Value);
        Assert.Equal("", report.Observations.Value);
        Assert.Equal("", report.AdditionalObservations);
        Assert.False(report.HasPhoto);

        report.UseFicha(Marta);

        Assert.Equal(TiReport.Observations(Marta), report.Observations.Value);
    });

    [Fact]
    public Task Keeps_what_the_user_typed_until_the_next_capture() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);

        bench.Report.LastName.Value = "Ibáñez";
        bench.Report.UseFicha(Marta with { Name = "Marta Ibáñez" });

        Assert.Equal("Ibáñez", bench.Report.LastName.Value);
        Assert.Equal("Marta Ibáñez #ZT4R", bench.Report.Caption.Value);

        bench.Report.UseCapture(SampleCapture.Png(), null);
        bench.Report.UseFicha(Marta);

        Assert.Equal(TiReport.LastName(Marta), bench.Report.LastName.Value);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Remembers_who_signs_and_who_asks() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Requester = "Luis Vega";
        bench.Report.RequesterDepartment = "Fiscalía";

        var saved = bench.Store.Load();
        Assert.Equal("Ana Ruiz [1234]", saved.Agent);
        Assert.Equal("Luis Vega", saved.Requester);
        Assert.Equal("Fiscalía", saved.RequesterDepartment);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Copies_the_report_as_an_image_and_says_what_is_missing() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);

        await bench.Report.CopyAsync();

        Assert.NotNull(bench.Clipboard.Image);
        Assert.Equal("Informe copiado, pero le falta el agente resolutor, el ticket y la coincidencia. Pégalo con Ctrl+V.", bench.Report.Feedback);
        Assert.Equal(StatusKind.Warning, bench.Main.StatusKind);
    });

    [Fact]
    public Task A_complete_report_is_copied_without_warnings() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97 %";

        await bench.Report.CopyAsync();

        Assert.Equal("Informe copiado como imagen. Pégalo con Ctrl+V donde lo entregues.", bench.Report.Feedback);
        Assert.Equal(StatusKind.Success, bench.Main.StatusKind);
    });

    [Fact]
    public Task Saves_the_png_through_the_stream_it_is_given() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97 %";
        using var destination = new MemoryStream();

        await bench.Report.SavePngAsync(() => Task.FromResult<Stream>(new NonClosingStream(destination)), "informe.png");

        Assert.StartsWith("PNG guardado: informe.png", bench.Report.Feedback, StringComparison.Ordinal);
        Assert.Equal((8, 8), CaptureSource.SizeOf(destination.ToArray()));
    });

    [Fact]
    public Task Saves_the_pdf_through_the_stream_it_is_given() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97 %";
        using var destination = new MemoryStream();

        await bench.Report.SavePdfAsync(() => Task.FromResult<Stream>(new NonClosingStream(destination)), "informe.pdf");

        Assert.Equal("PDF guardado: informe.pdf", bench.Report.Feedback);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(destination.ToArray(), 0, 5));
    });

    [Fact]
    public Task Warns_when_the_saved_report_lacks_data() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);
        bench.Report.Agent = "Ana Ruiz [1234]";

        await bench.Report.SavePdfAsync(() => Task.FromResult<Stream>(new MemoryStream()), "informe.pdf");

        Assert.Equal("PDF guardado, pero le falta el ticket y la coincidencia.", bench.Report.Feedback);
        Assert.Equal(StatusKind.Warning, bench.Main.StatusKind);
    });

    [Fact]
    public Task Takes_the_photo_of_the_ficha_from_the_capture() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync();

        Assert.True(bench.Report.HasPhoto);
        Assert.InRange(bench.Report.Photo!.PixelSize.Width, 150, 260);
    });

    [Fact]
    public Task Keeps_the_whole_photo_when_it_is_taller_than_wide() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.ReadSampleAsync(photoHeight: 310);

        Assert.Equal(new PixelSize(SampleCapture.PhotoWidth, 310), bench.Report.Photo!.PixelSize);
    });

    [Fact]
    public Task Asks_for_what_is_missing_and_waits_if_it_is_left_for_later() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Dialogs.Fill = _ => false;

        await bench.Report.CopyAsync();

        Assert.Null(bench.Clipboard.Image);
        var asked = Assert.Single(bench.Dialogs.Asked);
        Assert.Equal(["Agente resolutor", "Solicitante", "Ticket", "Coincidencia (%)"], asked.Labels());
        Assert.Equal("Generar el informe", asked.Accept);
        Assert.Equal("El informe se generará cuando tenga todos los datos.", bench.Report.Feedback);
        Assert.Equal(StatusKind.Info, bench.Main.StatusKind);
    });

    [Fact]
    public Task Copies_once_the_missing_data_is_filled_in() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Requester = "Luis Vega";
        bench.Dialogs.Fill = missing =>
        {
            Assert.Equal(["Ticket", "Coincidencia (%)"], missing.Labels());
            missing.Text("Ticket").Value = " 4821 ";
            missing.Text("Coincidencia (%)").Value = "97";
            return true;
        };

        await bench.Report.CopyAsync();

        Assert.NotNull(bench.Clipboard.Image);
        Assert.Equal("4821", bench.Report.Ticket);
        Assert.Equal("97", bench.Report.Match);
        Assert.Equal("Informe copiado como imagen. Pégalo con Ctrl+V donde lo entregues.", bench.Report.Feedback);
    });

    [Fact]
    public Task Dates_the_report_with_the_time_it_is_generated() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(Marta);

        await bench.Report.CopyAsync();

        Assert.Matches(@"^\d{2}/\d{2}/\d{4} \d{2}:\d{2} UTC$", bench.Report.Date.Value);
        Assert.Equal(TiReport.Date(DateTimeOffset.Now)[..10], bench.Report.Date.Value[..10]);
    });

    [Fact]
    public Task Hides_the_photo_when_the_ficha_does_not_load_it() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();

        bench.Main.PhotoMissing = true;

        Assert.False(bench.Report.HasPhoto);
    });

    [Fact]
    public Task Accepts_another_photo_and_rejects_what_is_not_an_image() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();

        await bench.Report.UsePhotoAsync(() => Task.FromResult<byte[]?>(SampleCapture.Png()));
        Assert.True(bench.Report.HasPhoto);
        Assert.Equal("Foto cambiada.", bench.Report.Feedback);

        await bench.Report.UsePhotoAsync(() => Task.FromResult<byte[]?>([1, 2, 3, 4]));
        Assert.Equal(StatusKind.Error, bench.Main.StatusKind);
        Assert.True(bench.Report.HasPhoto);
    });

    [Fact]
    public Task Knows_when_something_typed_has_not_gone_out_yet() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var report = bench.Report;
        var edits = 0;
        report.Edited += (_, _) => edits++;
        report.UseFicha(Marta);
        report.UseCapture(SampleCapture.Png(), null);
        Assert.False(report.HasPendingEdits);
        Assert.Equal(0, edits);

        report.Ticket = "4821";
        Assert.True(report.HasPendingEdits);
        Assert.Equal(1, edits);

        await report.CopyAsync();
        Assert.False(report.HasPendingEdits);

        report.Observations.Value = "Notas a mano.";
        Assert.True(report.HasPendingEdits);

        await report.SavePngAsync(() => Task.FromResult<Stream>(new MemoryStream()), "informe.png");
        Assert.False(report.HasPendingEdits);

        await report.UsePhotoAsync(() => Task.FromResult<byte[]?>(SampleCapture.Png()));
        Assert.True(report.HasPendingEdits);

        report.Clear();
        Assert.False(report.HasPendingEdits);
    });

    [Fact]
    public Task What_another_capture_forgets_is_not_something_typed() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        await bench.ReadSampleAsync();
        bench.Report.Ticket = "4821";
        bench.Report.Match = "97";
        bench.Report.RolesLink = "https://ejemplo.test/roles";
        await bench.Report.CopyAsync();

        await bench.ReadSampleAsync();

        Assert.Equal("", bench.Report.Match);
        Assert.Equal("", bench.Report.RolesLink);
        Assert.False(bench.Report.HasPendingEdits);
    });

    [Fact]
    public Task A_copy_that_fails_leaves_the_work_pending() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.Ticket = "4821";
        bench.Clipboard.Busy = true;

        await bench.Report.CopyAsync();

        Assert.True(bench.Report.HasPendingEdits);
    });

    [Fact]
    public Task Who_signs_is_remembered_and_is_not_work_of_the_case() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        bench.Report.Agent = "Ana Ruiz [1234]";
        bench.Report.Requester = "Luis Vega";

        Assert.False(bench.Report.HasPendingEdits);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Clearing_brings_back_the_hint_of_its_window() => Ui.RunAsync(async () =>
    {
        using var bench = Workbench.WithCapture();
        var hint = bench.Report.Feedback;
        await bench.Report.CopyAsync();
        Assert.NotEqual(hint, bench.Report.Feedback);

        bench.Report.Clear();

        Assert.Equal(hint, bench.Report.Feedback);
    });

    /// <summary>Deja leer el contenido después de que el informe cierre el flujo que se le dio.</summary>
    private sealed class NonClosingStream(MemoryStream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => inner.CanWrite;

        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
    }
}
