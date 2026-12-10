using Tai.Core.Fichas;
using Tai.Core.Ocr;
using Tai.Core.Roles;

namespace Tai.Core.Tests;

public class OcrValuesTests
{
    [Theory]
    [InlineData("6", 6)]
    [InlineData("A 1", 1)]
    [InlineData("A1", 1)]
    [InlineData("O", 0)]
    [InlineData("1O", 10)]
    [InlineData("  23 ", 23)]
    [InlineData("Adams", null)]
    [InlineData("", null)]
    [InlineData("12345", null)]
    [InlineData("arrestos6", 6)]
    [InlineData("(0)", 0)]
    [InlineData("Activos", null)]
    [InlineData("l2", 12)]
    [InlineData("()", null)]
    public void Number(string text, int? expected) => Assert.Equal(expected, OcrValues.Number(text));

    [Theory]
    [InlineData("#KQRT", "#KQRT")]
    [InlineData("# kqrt", "#KQRT")]
    [InlineData("HPLMX", "#PLMX")]
    [InlineData("FHWVRR", "#WVRR")]
    [InlineData("FWVRR", "#WVRR")]
    [InlineData("HAINZE", null)]
    [InlineData("WRTE", "#WRTE")]
    [InlineData("#AB", null)]
    [InlineData("Chamber", null)]
    public void Code(string text, string? expected) => Assert.Equal(expected, OcrValues.Code(text));

    [Theory]
    [InlineData("Masculino", Sex.Male)]
    [InlineData("Mascuiino", Sex.Male)]
    [InlineData("FEMENINO", Sex.Female)]
    [InlineData("Otro", Sex.Unknown)]
    public void Gender(string text, Sex expected) => Assert.Equal(expected, OcrValues.Sex(text));
}

public class TextKeyTests
{
    [Theory]
    [InlineData("Nº de arrestos", "no de arrestos")]
    [InlineData("Identificación", "identificacion")]
    [InlineData("  BOLO   Relacionados ", "bolo relacionados")]
    public void From(string text, string expected) => Assert.Equal(expected, TextKey.From(text));

    [Fact]
    public void A_heading_is_not_taken_for_the_identification_label() =>
        Assert.False(TextKey.Resembles("informacion", "identificacion"));
}

public class ChatTextTests
{
    [Theory]
    [InlineData("Torre  Davis", "Torre Davis")]
    [InlineData("Dario\nFuentes", "Dario Fuentes")]
    [InlineData("//do algo", "do algo")]
    [InlineData(" / /me salta", "me salta")]
    [InlineData("a\u200Bb", "ab")]
    [InlineData(null, "")]
    public void Clean(string? text, string expected) => Assert.Equal(expected, ChatText.Clean(text));

    [Fact]
    public void Cuts_overlong_values() =>
        Assert.Equal(60, ChatText.Clean(new string('x', 500)).Length);

    [Fact]
    public void Does_not_split_a_character_in_two() =>
        Assert.Equal(new string('x', 59), ChatText.Clean(new string('x', 59) + "\U0001F600"));
}

public class InkColumnsTests
{
    [Theory]
    [InlineData("..##.#..", 1, 2, 5)]
    [InlineData("##....##.#", 1, 6, 9)]
    [InlineData("##....##.#", 4, 0, 9)]
    [InlineData("#.......", 1, 0, 0)]
    public void Finds_the_last_group(string columns, int maxGap, int start, int end) =>
        Assert.Equal((start, end), InkColumns.LastGroup(columns.Select(c => c == '#').ToList(), maxGap));

    [Theory]
    [InlineData("##....######.#..", 8, 1, 6, 13)]
    [InlineData("##.##", 3, 1, 0, 4)]
    public void Grows_around_the_centre(string rows, int center, int maxGap, int start, int end) =>
        Assert.Equal((start, end), InkColumns.GroupAround(rows.Select(c => c == '#').ToList(), center, maxGap));

    [Fact]
    public void Nothing_grows_from_an_empty_centre() =>
        Assert.Null(InkColumns.GroupAround([true, false, true], 1, 3));

    [Fact]
    public void An_empty_crop_has_no_group() =>
        Assert.Null(InkColumns.LastGroup([false, false, false], 1));
}

public class RowStitcherTests
{
    [Fact]
    public void Puts_each_number_right_after_its_label()
    {
        var reading = FichaReader.Read(new MdcCapture { ActiveByC = null, Arrests = null }.ToPage());

        var composite = RowStitcher.Compose(reading.RowsToRetry);

        Assert.Equal(4, composite.Pieces.Count);
        Assert.All(composite.Pieces.Where((_, i) => i % 2 == 1), value => Assert.True(value.FitToInk));
        Assert.All(composite.Pieces.Where((_, i) => i % 2 == 0), label => Assert.False(label.FitToInk));
        var (label, number) = (composite.Pieces[0].Target, composite.Pieces[1].Target);
        Assert.InRange(number.X - label.Right, 1, 13);
    }
}

public class FichaReadingTests
{
    [Fact]
    public void Completing_keeps_what_was_already_read()
    {
        var first = new FichaReading(new Ficha { Name = "Iker Soto", Code = "#KQRT" }, [new ReadingNote(FichaField.Code, "dudoso")]);
        var second = new FichaReading(new Ficha { Name = "Otro", Code = "#XXXX", Age = 23, PhotoLoaded = false }, [new ReadingNote(FichaField.Age, "revisar")]);

        var merged = first.CompleteWith(second);

        Assert.Equal("Iker Soto", merged.Ficha.Name);
        Assert.Equal("#KQRT", merged.Ficha.Code);
        Assert.Equal(23, merged.Ficha.Age);
        Assert.False(merged.Ficha.PhotoLoaded);
        Assert.Contains(merged.Notes, n => n.Message == "dudoso");
        Assert.Contains(merged.Notes, n => n.Message == "revisar");
    }

    [Fact]
    public void Flags_what_it_borrows_from_the_other_reading()
    {
        var first = new FichaReading(new Ficha { Name = "Iker Soto" }, []);
        var second = new FichaReading(new Ficha { Bolos = 20 }, []);

        var merged = first.CompleteWith(second);

        Assert.Equal(20, merged.Ficha.Bolos);
        Assert.Contains(FichaField.Bolos, merged.FieldsToReview);
    }
}

public class CaptureReaderTests
{
    [Fact]
    public async Task Reads_once_when_the_first_pass_is_enough()
    {
        var recognizer = new ScriptedRecognizer(new MdcCapture().ToPage(), OcrPage.Empty);

        var reading = await new CaptureReader(recognizer).ReadAsync([1], TestContext.Current.CancellationToken);

        Assert.True(reading.IsComplete);
        Assert.Equal(["HighContrast"], recognizer.Calls);
    }

    [Fact]
    public async Task Fills_the_gaps_with_the_original_image()
    {
        var partial = new MdcCapture { Residence = "" }.ToPage();
        var recognizer = new ScriptedRecognizer(partial, new MdcCapture { Residence = "Adams" }.ToPage());

        var reading = await new CaptureReader(recognizer).ReadAsync([1], TestContext.Current.CancellationToken);

        Assert.Equal("Adams", reading.Ficha.Residence);
        Assert.Equal(["HighContrast", "Original"], recognizer.Calls);
    }

    [Fact]
    public async Task Reads_lone_numbers_again_next_to_their_label()
    {
        var withoutNumbers = new MdcCapture { ActiveByC = null, Bolos = null, Arrests = null }.ToPage();
        var recognizer = new ScriptedRecognizer(withoutNumbers, OcrPage.Empty)
        {
            CompositeText = ["ByC Activos 2", "BOLO Relacionados 0", "Nº de arrestos 14"],
        };

        var reading = await new CaptureReader(recognizer).ReadAsync([1], TestContext.Current.CancellationToken);

        Assert.Equal(["HighContrast", "Composite"], recognizer.Calls);
        Assert.Equal((2, 0, 14), (reading.Ficha.ActiveByC, reading.Ficha.Bolos, reading.Ficha.Arrests));
        Assert.True(reading.IsComplete);
        Assert.Contains(FichaField.Arrests, reading.FieldsToReview);
    }

    /// <summary>Devuelve páginas preparadas. Para la composición escribe cada texto en su fila.</summary>
    private sealed class ScriptedRecognizer(OcrPage first, OcrPage second) : ITextRecognizer
    {
        public List<string> Calls { get; } = [];

        public string[] CompositeText { get; init; } = [];

        public Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken)
        {
            Calls.Add(preparation.ToString());
            return Task.FromResult(Calls.Count == 1 ? first : second);
        }

        public Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken)
        {
            Calls.Add("Composite");
            var page = new PageBuilder();
            for (var row = 0; row < CompositeText.Length; row++)
            {
                var label = composite.Pieces[2 * row].Target;
                page.Text(CompositeText[row], label.X, label.Y + 4, 13);
            }

            return Task.FromResult(page.Build(composite.Width, composite.Height));
        }
    }
}
