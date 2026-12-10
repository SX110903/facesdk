using System.Globalization;
using System.Text.RegularExpressions;
using Tai.Core.Ocr;

namespace Tai.Core.Fichas;

/// <summary>Convierte el texto de un valor de la ficha al dato que representa.</summary>
internal static class OcrValues
{
    private static readonly Regex CodePattern = new("^[A-Z0-9]{4}$", RegexOptions.CultureInvariant);

    private static readonly string[] KnownEthnicities =
    [
        "Afroamericana", "Afroamericano", "Asiática", "Asiático", "Caucásica", "Caucásico",
        "Hispana", "Hispano", "Latina", "Latino", "Árabe", "Indígena", "Mestiza", "Mestizo",
    ];

    /// <summary>
    /// Lee el número que hay al final del texto. Delante puede haber basura, como el icono
    /// de alerta que la ficha pone junto a los ByC y BOLO.
    /// </summary>
    public static int? Number(string text)
    {
        var tokens = text.Split([' '], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return null;
        }

        var token = tokens[tokens.Length - 1].TrimStart('(', '[').TrimEnd(')', ']', '.', ',', ':', ';');
        var digits = token.Length <= 3 && token.All(c => AsDigit(c) is not null)
            ? new string(token.Select(c => AsDigit(c)!.Value).ToArray())
            : TrailingDigits(token);

        return digits.Length is > 0 and <= 3 ? int.Parse(digits, CultureInfo.InvariantCulture) : null;
    }

    // "A1" o "arrestos6": solo cuentan los dígitos de verdad. La "s" final de "Adams" no es un cinco.
    private static string TrailingDigits(string token)
    {
        var start = token.Length;
        while (start > 0 && char.IsDigit(token[start - 1]))
        {
            start--;
        }

        return token.Substring(start);
    }

    /// <summary>
    /// Código de personaje con almohadilla ("#PLMX"), o null si el texto no lo parece.
    /// El OCR a veces lee la almohadilla como "H", "4" o "FH", o se la come.
    /// </summary>
    public static string? Code(string text)
    {
        var compact = new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();

        if (compact.StartsWith("#", StringComparison.Ordinal))
        {
            compact = compact.Substring(1);
        }
        else if (compact.Length is 5 or 6 && compact.Take(compact.Length - 4).All(c => "HF4*+".IndexOf(c) >= 0))
        {
            compact = compact.Substring(compact.Length - 4);
        }

        return CodePattern.IsMatch(compact) ? "#" + compact : null;
    }

    public static Sex Sex(string text)
    {
        var key = TextKey.From(text);
        if (TextKey.Resembles(key, "masculino"))
        {
            return Fichas.Sex.Male;
        }

        return TextKey.Resembles(key, "femenino") ? Fichas.Sex.Female : Fichas.Sex.Unknown;
    }

    /// <summary>Devuelve la raza bien escrita si es una conocida; si no, el texto tal cual.</summary>
    public static string Ethnicity(string text)
    {
        var key = TextKey.From(text);
        return KnownEthnicities
            .Select(e => (Spelling: e, Key: TextKey.From(e)))
            .Where(e => TextKey.Resembles(key, e.Key))
            .OrderBy(e => TextKey.Distance(key, e.Key))
            .Select(e => e.Spelling)
            .FirstOrDefault() ?? text.Trim();
    }

    /// <summary>Solo letras, espacios, guiones, apóstrofos y puntos, como un nombre de personaje.</summary>
    public static string Name(string text)
    {
        var kept = text.Where(c => char.IsLetter(c) || c is ' ' or '-' or '\'' or '.').ToArray();
        return string.Join(" ", new string(kept).Split([' '], StringSplitOptions.RemoveEmptyEntries));
    }

    public static bool LooksLikeName(string text)
    {
        var letters = text.Count(char.IsLetter);
        var visible = text.Count(c => !char.IsWhiteSpace(c));
        return letters >= 3 && !text.Any(char.IsDigit) && letters >= visible * 0.8;
    }

    // Letras que el OCR confunde con dígitos cuando el valor es un número.
    private static char? AsDigit(char c) => c switch
    {
        >= '0' and <= '9' => c,
        'O' or 'o' or 'Q' or 'D' => '0',
        'l' or 'I' or 'i' or '|' or '!' => '1',
        'Z' or 'z' => '2',
        'S' or 's' => '5',
        'G' => '6',
        'B' => '8',
        _ => null,
    };
}
