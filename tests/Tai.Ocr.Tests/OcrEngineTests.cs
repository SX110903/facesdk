using System.Globalization;
using Tai.Core.Fichas;
using Tai.Core.Ocr;

namespace Tai.Ocr.Tests;

public class OcrEngineTests(EngineFixture engine) : IClassFixture<EngineFixture>
{
    // Skia dibuja el texto con DirectWrite en Windows y con FreeType en Linux, y Tesseract no lee
    // igual los dos trazos. En Windows la lectura se comprueba con la captura de ejemplo, un PNG fijo.
    private const string DrawnOnWindows = "Las fichas dibujadas solo se leen igual en Linux.";

    public static bool OnWindows => OperatingSystem.IsWindows();

    [Fact(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    public async Task Reads_every_field_of_a_drawn_ficha()
    {
        var reading = await engine.ReadAsync(new FichaImage().ToPng());

        var expected = new Ficha
        {
            Name = "Iker Soto",
            Code = "#KQRT",
            Sex = Sex.Male,
            Age = 23,
            Ethnicity = "Afroamericano",
            Residence = "Chamber",
            ActiveByC = 1,
            Bolos = 0,
            Arrests = 2,
        };
        Assert.Equal(expected, reading.Ficha);
    }

    [Theory(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    [InlineData("0", "0", "0", false)]
    [InlineData("0", "0", "0", true)]
    [InlineData("1", "1", "1", false)]
    [InlineData("1", "1", "1", true)]
    [InlineData("0", "1", "0", true)]
    [InlineData("1", "0", "6", true)]
    [InlineData("3", "1", "14", false)]
    public async Task Reads_zeros_and_ones_in_the_record(string byc, string bolos, string arrests, bool alertIcons)
    {
        var image = new FichaImage { ActiveByC = byc, Bolos = bolos, Arrests = arrests, AlertIcons = alertIcons };

        var ficha = (await engine.ReadAsync(image.ToPng())).Ficha;

        Assert.Equal((Number(byc), Number(bolos), Number(arrests)), (ficha.ActiveByC, ficha.Bolos, ficha.Arrests));
    }

    [Theory(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    [InlineData(0.85)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public async Task Reads_captures_taken_with_another_zoom(double scale)
    {
        var image = new FichaImage { Name = "Marta Vidal", Code = "#ZBNA", Gender = "Femenino", ActiveByC = "0", Bolos = "2", Arrests = "0", AlertIcons = true, Scale = scale };

        var reading = await engine.ReadAsync(image.ToPng());

        Assert.True(reading.IsComplete, string.Join(" ", reading.Notes.Select(n => n.Message)));
        Assert.Equal("Marta Vidal", reading.Ficha.Name);
        Assert.Equal("#ZBNA", reading.Ficha.Code);
        Assert.Equal(Sex.Female, reading.Ficha.Sex);
        Assert.Equal((0, 2, 0), (reading.Ficha.ActiveByC, reading.Ficha.Bolos, reading.Ficha.Arrests));
    }

    [Fact]
    public async Task Reads_the_example_capture()
    {
        var image = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "ficha-ejemplo.png"), TestContext.Current.CancellationToken);

        var reading = await engine.ReadAsync(image);

        var expected = new Ficha
        {
            Name = "Dario Fuentes",
            Code = "#PLMX",
            Sex = Sex.Male,
            Age = 21,
            Ethnicity = "Caucásica",
            Residence = "Adams",
            ActiveByC = 0,
            Bolos = 0,
            Arrests = 6,
        };
        Assert.Equal(expected, reading.Ficha);
    }

    [Fact(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    public async Task Notices_when_the_photo_does_not_load()
    {
        var reading = await engine.ReadAsync(new FichaImage { BrokenPhoto = true }.ToPng());

        Assert.False(reading.Ficha.PhotoLoaded);
        Assert.Equal("Iker Soto", reading.Ficha.Name);
    }

    [Fact(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    public async Task Returns_positions_in_pixels_of_the_original_image()
    {
        var page = await engine.Recognizer.RecognizeAsync(new FichaImage().ToPng(), ImagePreparation.HighContrast, TestContext.Current.CancellationToken);

        Assert.Equal((1185, 460), (page.Width, page.Height));
        var label = Assert.Single(page.Words, w => w.Text.StartsWith("Residencia", StringComparison.Ordinal));
        Assert.InRange(label.Bounds.X, 430, 446);
        Assert.InRange(label.Bounds.CenterY, 238, 250);
        Assert.InRange(label.Bounds.Height, 9, 15);
    }

    [Fact(SkipWhen = nameof(OnWindows), Skip = DrawnOnWindows)]
    public async Task Reads_a_lone_digit_glued_to_its_label_in_the_composite()
    {
        // La fila de BOLO de la ficha dibujada: la etiqueta y el hueco del valor con el icono.
        var label = new Box(434, 368, 130, 18);
        var value = new Box(1033, 368, 43, 18);
        var composite = new Composite(
            [new CompositePiece(label, new Box(13, 13, 130, 18)), new CompositePiece(value, new Box(148, 13, 43, 18), FitToInk: true)],
            204, 44);
        var image = new FichaImage { Bolos = "0", AlertIcons = true }.ToPng();

        var page = await engine.Recognizer.RecognizeCompositeAsync(image, composite, TestContext.Current.CancellationToken);

        Assert.Equal((204, 44), (page.Width, page.Height));
        var digit = page.Words.OrderBy(w => w.Bounds.X).Last();
        Assert.Matches("^[0Oo]$", digit.Text);
        Assert.InRange(digit.Bounds.X, 140, 170);
    }

    [Fact]
    public async Task Serves_several_readings_at_once()
    {
        var one = new FichaImage { Name = "Hugo Ferrer", Code = "#WRTE", Arrests = "7" }.ToPng();
        var other = new FichaImage { Name = "Marta Vidal", Code = "#ZBNA", Arrests = "4" }.ToPng();

        var readings = await Task.WhenAll(engine.ReadAsync(one), engine.ReadAsync(other), engine.ReadAsync(one));

        Assert.Equal(["Hugo Ferrer", "Marta Vidal", "Hugo Ferrer"], readings.Select(r => r.Ficha.Name));
        Assert.Equal([7, 4, 7], readings.Select(r => r.Ficha.Arrests));
    }

    [Fact]
    public async Task Rejects_data_that_is_not_an_image() =>
        await Assert.ThrowsAsync<InvalidDataException>(() => engine.Recognizer.RecognizeAsync([1, 2, 3], ImagePreparation.Original, TestContext.Current.CancellationToken));

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);
}
