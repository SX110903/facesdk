using Tai.Core.Ocr;

namespace Tai.Core.Tests;

/// <summary>
/// Simula lo que devuelve el OCR de una captura de la Ficha Gubernamental. Las posiciones
/// están sacadas de una captura real de 1185x433; los valores por defecto son inventados.
/// </summary>
internal sealed record MdcCapture
{
    private const double LabelX = 438;
    private const double ValueRight = 1072;
    private const double PhotoCenterX = 204;

    public string Name { get; init; } = "Iker Soto";
    public string? Caption { get; init; } = "#KQRT";
    public string? Identification { get; init; } = "#KQRT";
    public string Gender { get; init; } = "Masculino";
    public string Residence { get; init; } = "Chamber";
    public string Age { get; init; } = "23";
    public string Ethnicity { get; init; } = "Afroamericano";
    public string? ActiveByC { get; init; } = "1";
    public string? Bolos { get; init; } = "0";
    public string? Arrests { get; init; } = "2";
    public bool BrokenPhoto { get; init; }
    public bool AlertIcons { get; init; }

    public string IdentificationLabel { get; init; } = "Identificación";
    public string PhoneLabel { get; init; } = "Télefono";
    public string GenderLabel { get; init; } = "Género";
    public string ArrestsLabel { get; init; } = "Nº de arrestos";

    public OcrPage ToPage()
    {
        var page = new PageBuilder();

        page.Text("Mobile Data Computer", 0, 0, 14);
        page.Text("Ficha Gubernamental", 478, 62, 20);
        page.Text("Información personal", 425, 153, 20);

        if (BrokenPhoto)
        {
            page.Text("Editar ficha", 94, 125, 12);
        }

        page.Centered(Name, PhotoCenterX, 377, 22);
        if (Caption is not null)
        {
            page.Centered(Caption, PhotoCenterX, 402, 10);
        }

        Row(page, 182, IdentificationLabel, Identification);
        Row(page, 200, PhoneLabel, "0");
        Row(page, 218, GenderLabel, Gender);
        Row(page, 236, "Residencia", Residence);
        Row(page, 254, "Edad", Age);
        Row(page, 272, "Raza", Ethnicity);

        Row(page, 354, "ByC Activos", AlertIcons && ActiveByC is not null ? "A " + ActiveByC : ActiveByC);
        Row(page, 372, "BOLO Relacionados", AlertIcons && Bolos is not null ? "A " + Bolos : Bolos);
        Row(page, 390, ArrestsLabel, Arrests);

        return page.Build(1185, 433);
    }

    private static void Row(PageBuilder page, double y, string label, string? value)
    {
        page.Text(label, LabelX, y, 13);
        if (value is not null)
        {
            page.RightAligned(value, ValueRight, y, 13);
        }
    }
}

internal sealed class PageBuilder
{
    private const double CharWidth = 0.55;
    private const double SpaceWidth = 0.35;

    private readonly List<OcrWord> _words = [];

    public PageBuilder Text(string text, double x, double y, double height)
    {
        foreach (var word in text.Split(' '))
        {
            var width = word.Length * height * CharWidth;
            _words.Add(new OcrWord(word, new Box(x, y, width, height)));
            x += width + height * SpaceWidth;
        }

        return this;
    }

    public PageBuilder RightAligned(string text, double right, double y, double height) =>
        Text(text, right - Width(text, height), y, height);

    public PageBuilder Centered(string text, double centerX, double y, double height) =>
        Text(text, centerX - Width(text, height) / 2, y, height);

    public OcrPage Build(double width, double height) => new(_words, width, height);

    private static double Width(string text, double height)
    {
        var words = text.Split(' ');
        return words.Sum(w => w.Length * height * CharWidth) + (words.Length - 1) * height * SpaceWidth;
    }
}
