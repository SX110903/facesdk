using SkiaSharp;
using Tai.Core.Ocr;
using Tai.Ocr.Images;

namespace Tai.Ocr.Tests;

/// <summary>
/// De la imagen que se le da a Tesseract depende cada dato leído: un píxel distinto en un número
/// pequeño cambia la lectura. Para ir más rápido solo se amplía lo que hace falta y por franjas;
/// aquí se comprueba que sale exactamente lo mismo que ampliándolo todo de una vez.
/// </summary>
public class OcrImageTests
{
    // docs/img/ficha-ejemplo.png mide 1185 x 460.
    private static readonly Box Page = new(0, 0, 1185, 460);
    private static readonly Box Corner = new(0, 0, 8, 8);

    private static readonly byte[] Capture = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "ficha-ejemplo.png"));

    [Fact]
    public void A_page_is_enlarged_like_skia_enlarges_a_whole_bitmap()
    {
        using var codec = SKCodec.Create(new SKMemoryStream(Capture));
        using var capture = SKBitmap.Decode(codec, codec.Info.WithColorType(SKColorType.Bgra8888).WithAlphaType(SKAlphaType.Premul));
        using var enlarged = new Pixels(capture.Resize(capture.Info.WithSize(capture.Width * 2, capture.Height * 2), SKFilterQuality.High));

        var page = OcrImage.Prepare(Capture, ImagePreparation.Original);

        Assert.Equal((enlarged.Width, enlarged.Height), (page.Width, page.Height));
        Assert.True(enlarged.ToGray().AsSpan().SequenceEqual(page.Gray), "La página ampliada por franjas no es la que da Skia de una vez.");
    }

    [Fact]
    public void A_composite_does_not_depend_on_how_the_capture_is_cut()
    {
        Box[] quarters = [new(0, 0, 500, 200), new(500, 0, 685, 200), new(0, 200, 500, 260), new(500, 200, 685, 260)];

        var whole = OcrImage.Compose(Capture, new Composite([new CompositePiece(Page, Page)], Page.Width, Page.Height));
        var inQuarters = OcrImage.Compose(Capture, new Composite(quarters.Select(q => new CompositePiece(q, q)), Page.Width, Page.Height));

        Assert.Equal((whole.Width, whole.Height), (inQuarters.Width, inQuarters.Height));
        Assert.True(whole.Gray.AsSpan().SequenceEqual(inQuarters.Gray), "La composición cambia según en cuántos trozos se corte la captura.");
    }

    [Fact]
    public void The_number_of_a_row_is_cut_out_the_same_when_only_its_piece_is_enlarged()
    {
        // El 6 de «Nº de arrestos», con el borde izquierdo del recorte partiéndolo por la mitad:
        // así el margen que se deja alrededor del número cae fuera del recorte.
        var number = new CompositePiece(new Box(1068, 386, 20, 22), new Box(1220, 100, 20, 22), FitToInk: true);
        var around = new Box(1210, 90, 40, 42);

        var withEverything = OcrImage.Compose(Capture, new Composite([new CompositePiece(Page, Page), number], 1300, Page.Height));
        var withItsPieceOnly = OcrImage.Compose(Capture, new Composite([new CompositePiece(Corner, Corner), number], 1300, Page.Height));

        var expected = Cut(withEverything, around);
        Assert.True(expected.Distinct().Count() > 2, "En el recorte tendría que estar el número.");
        Assert.Equal(expected, Cut(withItsPieceOnly, around));
    }

    [Fact]
    public void What_sticks_out_of_the_capture_is_left_as_background()
    {
        var stickingOut = new Composite(
            [
                new CompositePiece(new Box(-20, -10, 120, 80), new Box(0, 0, 120, 80)),
                new CompositePiece(new Box(-500, -500, 100, 100), new Box(0, 0, 100, 100)),
            ],
            120,
            80);
        var inside = new Composite([new CompositePiece(new Box(0, 0, 100, 70), new Box(20, 10, 100, 70))], 120, 80);

        var composed = OcrImage.Compose(Capture, stickingOut);

        Assert.Equal((360, 240), (composed.Width, composed.Height));
        Assert.Equal(OcrImage.Compose(Capture, inside).Gray, composed.Gray);
    }

    private static byte[] Cut(PreparedImage image, Box box)
    {
        var area = Area.Of(box, image.Scale);
        return Enumerable.Range(area.Y, area.Height)
            .SelectMany(y => new ArraySegment<byte>(image.Gray, (y * image.Width) + area.X, area.Width))
            .ToArray();
    }
}
