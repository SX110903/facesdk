using Avalonia.Media;
using Tai.App.Informes;
using Tai.App.Tests.Muestras;
using Tai.Core.Fichas;

namespace Tai.App.Tests;

public class DocumentImageTests
{
    [Fact]
    public Task Renders_the_a4_page_at_double_resolution() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(new Ficha { Name = "Marta Ibáñez", Code = "#ZT4R", Sex = Sex.Female, Age = 31 });

        using var image = DocumentImage.Render(bench.Report);

        Assert.Equal(1588, image.PixelSize.Width);
        Assert.InRange(image.PixelSize.Height, 2000, 3200);
        Assert.Equal(192, image.Dpi.X);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_export_grows_to_fit_the_analysts_additional_notes() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        using var original = DocumentImage.Render(bench.Report);
        bench.Report.AdditionalObservations = "Grabación revisada.\nCoincide la vestimenta.";
        using var withNotes = DocumentImage.Render(bench.Report);
        bench.Report.AdditionalObservations = string.Empty;
        using var withoutNotes = DocumentImage.Render(bench.Report);

        Assert.Equal(original.PixelSize.Width, withNotes.PixelSize.Width);
        Assert.True(withNotes.PixelSize.Height > original.PixelSize.Height);
        Assert.Equal(original.PixelSize, withoutNotes.PixelSize);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Renders_also_an_empty_report() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();

        using var image = DocumentImage.Render(bench.Report);

        Assert.Equal(1588, image.PixelSize.Width);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Renders_the_warrant_request_on_its_own_page() => Ui.RunAsync(() =>
    {
        using var bench = Workbench.WithCapture();
        bench.Report.UseFicha(new Ficha { Name = "Marta Ibáñez", Code = "#ZT4R", Sex = Sex.Female, Age = 31 });

        using var image = DocumentImage.Render(bench.Warrant);

        Assert.Equal(1588, image.PixelSize.Width);
        Assert.Equal(192, image.Dpi.X);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_signature_font_travels_with_the_app() => Ui.RunAsync(() =>
    {
        var typeface = new Typeface(new FontFamily("avares://Tai/Recursos/Fuentes/Caveat.ttf#Caveat"));

        Assert.True(FontManager.Current.TryGetGlyphTypeface(typeface, out var glyphs));
        Assert.Equal("Caveat", glyphs.FamilyName);
        return Task.CompletedTask;
    });
}
