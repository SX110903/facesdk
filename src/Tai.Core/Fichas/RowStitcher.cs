using Tai.Core.Ocr;

namespace Tai.Core.Fichas;

/// <summary>Una fila de la tabla cuyo número no se leyó: dónde está la etiqueta y dónde debería estar el valor.</summary>
internal sealed record RetryRow(FichaField Field, Box Label, Box Value);

/// <summary>
/// Segunda lectura de los números sueltos de la tabla (ByC, BOLO, arrestos). En la captura
/// están lejos de su etiqueta y el OCR suele ignorar un dígito solo. Aquí se recorta cada
/// etiqueta y el hueco de su valor y se pegan juntos, una fila debajo de otra.
/// </summary>
internal static class RowStitcher
{
    public static Composite Compose(IReadOnlyList<RetryRow> rows)
    {
        var margin = rows.Max(r => r.Label.Height);
        var pieces = new List<CompositePiece>();
        var y = margin;
        var width = 0.0;

        foreach (var row in rows)
        {
            var label = new Box(margin, y, row.Label.Width, row.Label.Height);
            var value = new Box(label.Right + row.Label.Height * 0.5, y, row.Value.Width, row.Value.Height);

            pieces.Add(new CompositePiece(row.Label, label));
            pieces.Add(new CompositePiece(row.Value, value));

            width = Math.Max(width, value.Right);
            y += Math.Max(label.Height, value.Height) + row.Label.Height;
        }

        return new Composite(pieces, width + margin, y);
    }

    public static Dictionary<FichaField, int> ReadNumbers(OcrPage page, Composite composite, IReadOnlyList<RetryRow> rows)
    {
        var numbers = new Dictionary<FichaField, int>();

        for (var i = 0; i < rows.Count; i++)
        {
            var label = composite.Pieces[2 * i].Target;
            var value = composite.Pieces[(2 * i) + 1].Target;

            var text = string.Join(" ", page.Words
                .Where(w => w.Bounds.CenterY >= value.Y && w.Bounds.CenterY <= value.Bottom)
                .Where(w => w.Bounds.Right > label.Right)
                .OrderBy(w => w.Bounds.X)
                .Select(w => w.Text));

            if (OcrValues.Number(text) is { } number && (rows[i].Field != FichaField.Age || FichaReader.IsCredibleAge(number)))
            {
                numbers[rows[i].Field] = number;
            }
        }

        return numbers;
    }
}
