using System.Globalization;
using System.Text;

namespace Tai.Core.Ocr;

/// <summary>
/// Forma comparable de un texto leído por OCR: minúsculas, sin tildes y solo letras y
/// dígitos separados por un espacio. "Nº de arrestos" y "N° de Arrestos" quedan casi iguales.
/// </summary>
internal static class TextKey
{
    public static string From(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormKD);
        var key = new StringBuilder(decomposed.Length);
        var pendingSpace = false;

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (!char.IsLetterOrDigit(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace && key.Length > 0)
            {
                key.Append(' ');
            }

            pendingSpace = false;
            key.Append(char.ToLowerInvariant(c));
        }

        return key.ToString();
    }

    /// <summary>Compara dos claves admitiendo algunos errores típicos del OCR.</summary>
    public static bool Resembles(string key, string expected)
    {
        if (key.Length == 0)
        {
            return false;
        }

        var tolerance = expected.Length switch
        {
            <= 3 => 0,
            <= 6 => 1,
            <= 10 => 2,
            _ => 3,
        };

        return Math.Abs(key.Length - expected.Length) <= tolerance
            && Distance(key, expected) <= tolerance;
    }

    /// <summary>Distancia de Levenshtein.</summary>
    public static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
