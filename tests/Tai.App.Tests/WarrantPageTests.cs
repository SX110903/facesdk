using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Tai.App.Controls;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;
using Tai.App.ViewModels;
using Tai.Core.Fichas;
using Tai.Core.Penal;

namespace Tai.App.Tests;

public class WarrantPageTests
{
    private static readonly Ficha Marta = new()
    {
        Name = "Marta Ibáñez Cano",
        Code = "#ZT4R",
        Sex = Sex.Female,
        Age = 31,
        Residence = "Vinewood",
    };

    private static readonly PenalArticle[] Charged =
        [PenalCode.Find("8.7")!, PenalCode.Find("9.2")!, PenalCode.Find("5.3")!];

    [Fact]
    public Task The_image_is_as_wide_as_the_report_and_grows_with_the_request() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        using var blank = DocumentImage.Render(bench.Warrant);
        using var filled = DocumentImage.Render(Filled(bench));

        Assert.Equal(1588, blank.PixelSize.Width);
        Assert.Equal(1588, filled.PixelSize.Width);
        Assert.Equal(192, filled.Dpi.X);
        Assert.InRange(blank.PixelSize.Height, 4200, 5200);
        Assert.True(filled.PixelSize.Height > blank.PixelSize.Height);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_request_keeps_the_print_margins_and_the_courts_blank_ruling() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var sheet = Sheet.Exported(Filled(bench));

        var position = sheet.Page.Child!.TranslatePoint(default, sheet.Page)!.Value;
        Assert.InRange(position.X, 56, 57);
        Assert.InRange(position.Y, 45, 46);
        var sections = sheet.Seen<Border>().Where(border => border.Classes.Contains("barra")).ToList();
        Assert.Equal(6, sections.Count);
        Assert.All(sections, section => Assert.InRange(section.Bounds.Width, 680, 682));

        var ruling = sheet.Page.FindControl<Border>("Resolucion")!;
        Assert.Contains(ruling.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Text == "RESOLUCIÓN JUDICIAL (USO EXCLUSIVO DEL TRIBUNAL)");
        Assert.Empty(ruling.GetVisualDescendants().OfType<TextBox>());
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_table_has_one_row_per_charge() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var sheet = Sheet.Exported(Filled(bench));

        Assert.Equal(["1", "2", "3"], sheet.RowNumbers());
        Assert.Equal(
            Charged.Select(article => new[] { article.Citation, article.Name, article.SeverityName }),
            sheet.ChargeRows());
        return Task.CompletedTask;
    });

    [Fact]
    public Task Without_charges_the_table_keeps_one_blank_row() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        using (var screen = Sheet.OnScreen(bench.Warrant))
        {
            Assert.Equal(["1"], screen.RowNumbers());
            Assert.Contains(screen.Seen<TextBlock>(), text => text.Classes.Contains("aviso"));
        }

        using var image = Sheet.Exported(bench.Warrant);
        Assert.Equal(["1"], image.RowNumbers());
        Assert.Empty(image.ChargeRows());
        Assert.DoesNotContain(image.Seen<TextBlock>(), text => text.Classes.Contains("aviso"));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Each_piece_of_evidence_has_its_card() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var sheet = Sheet.Exported(Filled(bench));

        var cards = sheet.EvidenceCards();
        var kinds = cards.Select(card => card.GetVisualDescendants().OfType<ComboBox>().Single()).ToList();

        Assert.Equal(["Informe Técnico TI", "Video de identificación", "Testimonios"], cards.Select(Heading));
        Assert.Equal(["Informe Técnico TI", "Video de identificación", "Testimonios"], kinds.Select(kind => kind.Text));

        // El tipo del Informe TI es fijo; los demás se eligen o se escriben.
        Assert.Equal([false, true, true], kinds.Select(kind => kind.IsEnabled));
        return Task.CompletedTask;
    });

    [Fact]
    public Task What_only_helps_on_screen_stays_out_of_the_image() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = Filled(bench);

        using (var screen = Sheet.OnScreen(warrant))
        {
            Assert.Single(screen.Seen<ChargeSearch>());
            Assert.Equal(3, screen.Seen<Button>().Count(button => button.Command == warrant.Charges.RemoveCommand));
            Assert.Equal(2, screen.Seen<Button>().Count(button => button.Command == warrant.RemoveEvidenceCommand));
            Assert.Single(screen.Seen<Button>(), button => button.Command == warrant.AddEvidenceCommand);
        }

        using var image = Sheet.Exported(warrant);
        Assert.Empty(image.Seen<ChargeSearch>());
        Assert.DoesNotContain(image.Seen<Control>(), control => control.Classes.Contains("soloPantalla"));

        // De los botones solo quedan las casillas, que son parte del documento.
        Assert.All(image.Seen<Button>(), button => Assert.IsType<CheckBox>(button));
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_image_leaves_the_empty_fields_blank() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Warrant.AddEvidenceCommand.Execute(null);

        using (var screen = Sheet.OnScreen(bench.Warrant))
        {
            Assert.Contains(screen.Hints(), hint => hint == "Nombre y apellidos");
            Assert.Contains(screen.Hints(), hint => hint == "Seleccionar tipo");
        }

        using var image = Sheet.Exported(bench.Warrant);
        Assert.Empty(image.Hints());
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_prosecutor_signs_the_request() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        using (var unsigned = Sheet.OnScreen(bench.Warrant))
        {
            Assert.Equal(["Pendiente de firma", "FISCAL SOLICITANTE"], unsigned.Signature());
        }

        using (var unsigned = Sheet.Exported(bench.Warrant))
        {
            Assert.Equal(["FISCAL SOLICITANTE"], unsigned.Signature());
        }

        bench.Warrant.Prosecutor = "Elena Soto";
        using var signed = Sheet.Exported(bench.Warrant);
        Assert.Equal(["Elena Soto", "FISCAL SOLICITANTE", "Elena Soto"], signed.Signature());
        var signature = signed.Seen<TextBlock>().Single(text => text.Classes.Contains("rubrica"));
        Assert.Equal(36, signature.FontSize);
        bench.Warrant.Prosecutor = "Elena Soto del Castillo";
        Assert.Equal(28, signature.FontSize);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_dark_theme_does_not_reach_the_page() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = Filled(bench);
        warrant.Charges.Search = "robo";

        // El buscador suelto sí cambia con el tema: así se sabe que la comparación de abajo dice algo.
        Assert.NotEqual(
            Frame(new ChargeSearch { DataContext = warrant.Charges }, ThemeVariant.Light),
            Frame(new ChargeSearch { DataContext = warrant.Charges }, ThemeVariant.Dark));
        Assert.Equal(
            Frame(DocumentPage.For(warrant), ThemeVariant.Light),
            Frame(DocumentPage.For(warrant), ThemeVariant.Dark));
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_severity_is_chosen_from_its_list_or_written_by_hand() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = Filled(bench);
        using var sheet = Sheet.OnScreen(warrant);
        var severity = sheet.Seen<ComboBox>().First();
        var written = severity.GetVisualDescendants().OfType<TextBox>().Single();

        Click(severity.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "Flecha"));
        Click(severity.ContainerFromIndex(0)!);

        Assert.Equal(ChargeViewModel.Severities[0], warrant.Charges.Chosen[0].Severity);
        Assert.False(severity.IsDropDownOpen);

        Click(written);
        written.SelectAll();
        sheet.Write("Muy grave");

        Assert.Equal("Muy grave", warrant.Charges.Chosen[0].Severity);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_cross_beside_a_row_removes_that_charge() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = Filled(bench);
        using var sheet = Sheet.OnScreen(warrant);

        Click(sheet.Seen<Button>().Where(button => button.Command == warrant.Charges.RemoveCommand).ElementAt(1));

        Assert.Equal([Charged[0].Citation, Charged[2].Citation], warrant.Charges.Chosen.Select(charge => charge.Article));
        Assert.Equal(["1", "2"], sheet.RowNumbers());
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_search_under_the_table_adds_charges_to_it() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var sheet = Sheet.OnScreen(bench.Warrant);

        Click(sheet.Seen<ChargeSearch>().Single().GetVisualDescendants().OfType<TextBox>().Single());
        sheet.Write("robo");
        sheet.PressEnter();

        var charge = Assert.Single(bench.Warrant.Charges.Chosen);
        Assert.Contains("robo", charge.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([[charge.Article, charge.Name, charge.Severity]], sheet.ChargeRows());

        // La fila en blanco deja su sitio al primer delito.
        Assert.Equal(["1"], sheet.RowNumbers());
        return Task.CompletedTask;
    });

    [Fact]
    public Task Evidence_is_added_and_removed_on_the_page() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        var warrant = bench.Warrant;
        using var sheet = Sheet.OnScreen(warrant);

        Click(sheet.Seen<Button>().Single(button => button.Command == warrant.AddEvidenceCommand));

        Assert.Equal(2, warrant.Evidence.Count);
        Assert.Equal(["Informe Técnico TI", "Prueba 2"], sheet.EvidenceCards().Select(Heading));

        Click(sheet.Seen<Button>().Single(button => button.Command == warrant.RemoveEvidenceCommand));

        Assert.Single(warrant.Evidence);
        Assert.Single(sheet.EvidenceCards());
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_measures_are_ticked_on_the_page() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var sheet = Sheet.OnScreen(bench.Warrant);
        var measures = sheet.Seen<CheckBox>().Take(3).ToList();

        Click(measures[1]);

        Assert.Equal(
            [
                "Detención y puesta a disposición del tribunal",
                "Autorización de allanamiento para localización (opcional)",
                "Emisión de alertas a unidades policiales (opcional)",
            ],
            measures.Select(measure => measure.Content));
        Assert.Equal([true, true, false], [bench.Warrant.Detention, bench.Warrant.HomeSearch, bench.Warrant.Alerts]);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_prosecutor_is_taken_on_leaving_the_field() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Warrant.Prosecutor = "Elena Soto";
        using var sheet = Sheet.OnScreen(bench.Warrant);
        var prosecutor = sheet.Seen<TextBox>().Single(box => box.Text == "Elena Soto");

        Click(prosecutor);
        prosecutor.SelectAll();
        sheet.Write("Elena Soto Vidal");

        // Cada cambio se guarda en los ajustes: no es cosa de hacerlo letra a letra.
        Assert.Equal("Elena Soto", bench.Warrant.Prosecutor);

        Click(sheet.Seen<TextBox>().First());

        Assert.Equal("Elena Soto Vidal", bench.Warrant.Prosecutor);
        Assert.Equal(["Elena Soto Vidal", "FISCAL SOLICITANTE", "Elena Soto Vidal"], sheet.Signature());
        return Task.CompletedTask;
    });

    // La solicitud de ejemplo: la persona de la ficha, tres delitos, tres pruebas y la fiscal que firma.
    private static WarrantRequestViewModel Filled(Workbench bench)
    {
        bench.Report.UseFicha(Marta);
        var warrant = bench.Warrant;
        warrant.UseFicha(Marta);
        warrant.Prosecutor = "Elena Soto";
        warrant.CaseNumber = "SADJ-2026-0101";
        warrant.Facts = "Dos agentes fueron atacados con arma de fuego y la cámara corporal de uno de ellos grabó a la autora.";
        foreach (var article in Charged)
        {
            warrant.Charges.Add(article);
        }

        warrant.EvidenceKinds.Single(kind => kind.Name == "Video de identificación").IsChecked = true;
        warrant.EvidenceKinds.Single(kind => kind.Name == "Testimonios").IsChecked = true;
        return warrant;
    }

    private static string? Heading(Control card) =>
        card.GetVisualDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("rotulo")).Text;

    private static void Click(Visual target)
    {
        var window = TopLevel.GetTopLevel(target)!;
        var centre = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
    }

    // Lo que dibuja la ventana con ese tema. El fondo va en blanco para que solo cuente el contenido.
    private static byte[] Frame(Control content, ThemeVariant theme)
    {
        var window = new Window
        {
            RequestedThemeVariant = theme,
            Width = 900,
            Height = 4000,
            Content = new Border { Background = Brushes.White, Child = new ScrollViewer { Content = content } },
        };
        window.Show();
        try
        {
            using var frame = window.CaptureRenderedFrame()!;
            using var png = new MemoryStream();
            frame.Save(png);
            return png.ToArray();
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>La hoja en una ventana abierta: como se rellena en pantalla o como sale en la imagen.</summary>
    private sealed class Sheet : IDisposable
    {
        private readonly Window _window;

        private Sheet(ExportableDocument document, bool export)
        {
            Page = DocumentPage.For(document);
            Page.IsExport = export;

            // Alta de sobra, para que la hoja entera quede a la vista y se pueda pulsar en cualquier parte.
            _window = new Window { Width = 900, Height = 4000, Content = new ScrollViewer { Content = Page } };
            _window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public DocumentPage Page { get; }

        public static Sheet OnScreen(ExportableDocument document) => new(document, export: false);

        public static Sheet Exported(ExportableDocument document) => new(document, export: true);

        public IEnumerable<T> Seen<T>()
            where T : Visual =>
            Page.GetVisualDescendants().OfType<T>().Where(visual => visual.IsEffectivelyVisible);

        /// <summary>Los números de las filas de la tabla de delitos, la fila en blanco incluida.</summary>
        public IReadOnlyList<string?> RowNumbers() =>
            [.. Seen<Border>().Where(cell => cell.Classes.Contains("numero")).Select(cell => ((TextBlock)cell.Child!).Text)];

        /// <summary>Lo escrito en cada fila de delito: tipificación, delito y gravedad.</summary>
        public IReadOnlyList<string?[]> ChargeRows() =>
            [.. Page.FindControl<ItemsControl>("Delitos")!.GetRealizedContainers()
                .Select(row => row.GetVisualDescendants().OfType<TextBox>().Select(box => box.Text).ToArray())];

        public IReadOnlyList<Control> EvidenceCards() =>
            [.. Page.FindControl<ItemsControl>("Pruebas")!.GetRealizedContainers()];

        /// <summary>Las pistas de los campos vacíos que llegan a verse.</summary>
        public IReadOnlyList<string?> Hints() =>
            [.. Seen<TextBlock>().Where(hint => hint.Name == "Pista" && hint.Opacity > 0).Select(hint => hint.Text)];

        /// <summary>Lo que se lee en el bloque de la firma, de arriba abajo.</summary>
        public IReadOnlyList<string?> Signature() =>
            [.. Page.FindControl<HeaderedContentControl>("Firma")!.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text))
                .Select(text => text.Text)];

        public void Write(string text) => _window.KeyTextInput(text);

        public void PressEnter()
        {
            _window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            _window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        }

        public void Dispose() => _window.Close();
    }
}
