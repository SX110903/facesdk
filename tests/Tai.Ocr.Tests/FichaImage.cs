using SkiaSharp;

namespace Tai.Ocr.Tests;

/// <summary>
/// Dibuja una Ficha Gubernamental como la del MDC, con las medidas de docs/img/ficha-ejemplo.png
/// y datos inventados. Scale la amplía o reduce entera, como una captura hecha con otro zoom.
/// </summary>
internal sealed record FichaImage
{
    private static readonly SKColor Background = new(18, 18, 18);
    private static readonly SKColor Panel = new(30, 30, 30);
    private static readonly SKColor Text = new(235, 235, 235);
    private static readonly SKColor Amber = new(255, 193, 7);
    private static readonly SKColor Red = new(231, 76, 60);
    private static readonly SKColor Alert = new(200, 40, 30);

    public string Name { get; init; } = "Iker Soto";
    public string Code { get; init; } = "#KQRT";
    public string Gender { get; init; } = "Masculino";
    public string Residence { get; init; } = "Chamber";
    public string Age { get; init; } = "23";
    public string Ethnicity { get; init; } = "Afroamericano";
    public string ActiveByC { get; init; } = "1";
    public string Bolos { get; init; } = "0";
    public string Arrests { get; init; } = "2";
    public bool AlertIcons { get; init; }
    public bool BrokenPhoto { get; init; }
    public double Scale { get; init; } = 1;

    public byte[] ToPng()
    {
        const int Width = 1185;
        const int Height = 460;

        using var surface = SKSurface.Create(new SKImageInfo((int)(Width * Scale), (int)(Height * Scale)));
        var canvas = surface.Canvas;
        canvas.Scale((float)Scale);
        canvas.Clear(Background);

        using var regular = Typeface("Inter-Regular.otf");
        using var semibold = Typeface("Inter-SemiBold.otf");
        using var paint = new SKPaint { IsAntialias = true };

        DrawFrame(canvas, regular, paint, Width, Height);
        DrawPhoto(canvas, regular, semibold, paint);
        DrawTables(canvas, semibold, paint);

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static void DrawFrame(SKCanvas canvas, SKTypeface regular, SKPaint paint, int width, int height)
    {
        using var title = new SKFont(regular, 15);
        using var heading = new SKFont(regular, 20);

        paint.Color = new SKColor(32, 32, 32);
        canvas.DrawRect(0, 0, width, 26, paint);
        Write(canvas, "Mobile Data Computer", 8, 19, title, Text, paint);

        paint.Color = Amber;
        canvas.DrawRect(6, 44, width - 42, 54, paint);
        paint.Color = new SKColor(70, 90, 140);
        canvas.DrawOval(35, 71, 23, 23, paint);
        Write(canvas, "Ficha Gubernamental", (width - 30) / 2f, 78, heading, new SKColor(40, 40, 40), paint, SKTextAlign.Center);

        paint.Color = new SKColor(40, 40, 40);
        canvas.DrawRect(width - 18, 30, 8, height - 30, paint);
    }

    private void DrawPhoto(SKCanvas canvas, SKTypeface regular, SKTypeface semibold, SKPaint paint)
    {
        const float Left = 88;
        const float Top = 130;
        const float Side = 230;

        using var small = new SKFont(regular, 12);
        using var name = new SKFont(regular, 22);
        using var code = new SKFont(semibold, 11);

        if (BrokenPhoto)
        {
            Write(canvas, "Editar ficha", Left + Side / 2, Top + Side / 2, small, Text, paint, SKTextAlign.Center);
        }
        else
        {
            paint.Color = new SKColor(120, 124, 132);
            canvas.DrawRect(Left, Top, Side, Side, paint);
            paint.Color = new SKColor(70, 72, 78);
            canvas.DrawOval(Left + 115, Top + 80, 35, 40, paint);
            canvas.DrawRoundRect(Left + 45, Top + 130, 140, 100, 50, 50, paint);
            paint.Color = Background;
            canvas.DrawRect(Left, Top + Side, Side, 45, paint);
        }

        Write(canvas, Name, Left + Side / 2, 394, name, Amber, paint, SKTextAlign.Center);
        Write(canvas, Code, Left + Side / 2, 411, code, Text, paint, SKTextAlign.Center);
    }

    private void DrawTables(SKCanvas canvas, SKTypeface semibold, SKPaint paint)
    {
        using var font = new SKFont(semibold, 13);
        using var heading = new SKFont(semibold, 20);

        DrawPanel(canvas, paint, 120, 318, Amber);
        Write(canvas, "Información personal", 425, 172, heading, Amber, paint);
        string[][] personal =
        [
            ["Identificación", Code], ["Télefono", "0"], ["Género", Gender],
            ["Residencia", Residence], ["Edad", Age], ["Raza", Ethnicity],
        ];
        for (var i = 0; i < personal.Length; i++)
        {
            DrawRow(canvas, font, paint, 181 + (i * 18), personal[i][0], personal[i][1], withIcon: false);
        }

        DrawPanel(canvas, paint, 332, 425, Red);
        string[][] record = [["ByC Activos", ActiveByC], ["BOLO Relacionados", Bolos], ["Nº de arrestos", Arrests]];
        for (var i = 0; i < record.Length; i++)
        {
            DrawRow(canvas, font, paint, 353 + (i * 18), record[i][0], record[i][1], withIcon: AlertIcons && i < 2);
        }
    }

    private static void DrawPanel(SKCanvas canvas, SKPaint paint, float top, float bottom, SKColor stripe)
    {
        paint.Color = stripe;
        canvas.DrawRect(393, top, 724, 5, paint);
        paint.Color = Panel;
        canvas.DrawRect(393, top + 5, 724, bottom - top - 5, paint);
    }

    private static void DrawRow(SKCanvas canvas, SKFont font, SKPaint paint, float y, string label, string value, bool withIcon)
    {
        const float LabelX = 438;
        const float ValueRight = 1072;

        // El texto se coloca por su línea base; 13 px de letra tienen la base unos 12 por debajo.
        Write(canvas, label, LabelX, y + 12, font, Text, paint);
        Write(canvas, value, ValueRight, y + 12, font, Text, paint, SKTextAlign.Right);

        if (withIcon)
        {
            // El triángulo rojo de alerta que el MDC pone delante de los ByC y BOLO.
            var x = ValueRight - Width(value, font, paint) - 11;
            paint.Color = Alert;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1.2f;
            using var triangle = new SKPath();
            triangle.MoveTo(x - 6, y + 2);
            triangle.LineTo(x, y + 13);
            triangle.LineTo(x - 12, y + 13);
            triangle.Close();
            canvas.DrawPath(triangle, paint);
            canvas.DrawLine(x - 6, y + 6, x - 6, y + 9, paint);
            paint.Style = SKPaintStyle.Fill;
        }
    }

    private static void Write(SKCanvas canvas, string text, float x, float baseline, SKFont font, SKColor color, SKPaint paint, SKTextAlign align = SKTextAlign.Left)
    {
        paint.Color = color;
        paint.TextAlign = align;
        canvas.DrawText(text, x, baseline, font, paint);
    }

    private static float Width(string text, SKFont font, SKPaint paint)
    {
        paint.Typeface = font.Typeface;
        paint.TextSize = font.Size;
        return paint.MeasureText(text);
    }

    // El MDC usa una sans geométrica muy parecida a Inter. La fuente va con los tests para que
    // la ficha salga igual en cualquier equipo; con la que haya en el sistema el OCR cambia.
    private static SKTypeface Typeface(string file) =>
        SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "Recursos", file))
            ?? throw new FileNotFoundException("Falta la fuente de los tests.", file);
}
