using System.Text;
using Tai.Core.Ocr;

namespace Tai.Core.Penal;

/// <summary>El Código Penal de San Andreas que va dentro de Tai, para elegir los delitos de una solicitud.</summary>
public static class PenalCode
{
    /// <summary>El día en que se copió de la hoja pública del servidor. El código cambia sin aviso.</summary>
    public const string ConsultedOn = "16/11/2026";

    private const string Table = "Tai.Core.Penal.codigo-penal.tsv";
    private static readonly string[] ArticleWords = ["artículo", "articulo", "art.", "art"];

    // La tabla se lee la primera vez que se busca un delito, no al abrir Tai.
    private static readonly Lazy<Entry[]> Entries = new(Load);

    public static IReadOnlyList<PenalArticle> Articles => Array.ConvertAll(Entries.Value, entry => entry.Article);

    public static PenalArticle? Find(string number)
    {
        var wanted = number.Trim();
        return Entries.Value.FirstOrDefault(entry => entry.Article.Number == wanted)?.Article;
    }

    /// <summary>
    /// Los artículos que casan con lo escrito, por número («8.7», «art. 8») o por nombre sin
    /// importar tildes ni mayúsculas, los más parecidos primero.
    /// </summary>
    public static IReadOnlyList<PenalArticle> Search(string text, int limit)
    {
        if (limit <= 0 || string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var found = NumberIn(text) is { } number ? ByNumber(number) : ByName(TextKey.From(text));
        return found.Take(limit).Select(entry => entry.Article).ToList();
    }

    private static IEnumerable<Entry> ByNumber(string number)
    {
        var section = number.TrimEnd('.') + ".";
        return Entries.Value
            .Where(entry => entry.Article.Number == number
                            || entry.Article.Number.StartsWith(number.Contains('.') ? number : section, StringComparison.Ordinal))
            .OrderBy(entry => entry.Article.Number == number ? 0 : 1);
    }

    private static IEnumerable<Entry> ByName(string key)
    {
        if (key.Length == 0)
        {
            return [];
        }

        var words = key.Split(' ');
        var matches = Entries.Value
            .Select(entry => (entry, rank: Rank(entry, key, words)))
            .Where(match => match.rank is not null)
            .OrderBy(match => match.rank)
            .Select(match => match.entry)
            .ToList();

        // Si no sale nada, se admite una letra bailada: «sequestro» encuentra «secuestro».
        return matches.Count > 0 || words.Length > 1
            ? matches
            : Entries.Value.Where(entry => entry.Words.Any(word => TextKey.Resembles(key, word)));
    }

    // Cuanto más al principio del nombre cae lo escrito, antes sale. Null si no casa.
    private static int? Rank(Entry entry, string key, string[] words)
    {
        if (entry.Key.StartsWith(key, StringComparison.Ordinal))
        {
            return 0;
        }

        if (words.All(word => entry.Words.Any(own => own.StartsWith(word, StringComparison.Ordinal))))
        {
            return 1;
        }

        return words.All(word => entry.Key.Contains(word)) ? 2 : null;
    }

    // «8.7», «8,7», «art. 8.7» o «artículo 8» son un número de artículo; cualquier otra cosa, un nombre.
    private static string? NumberIn(string text)
    {
        var rest = text.Trim().ToLowerInvariant().Replace(',', '.');
        if (ArticleWords.FirstOrDefault(word => rest.StartsWith(word, StringComparison.Ordinal)) is { } word)
        {
            rest = rest.Substring(word.Length).TrimStart();
        }

        return rest.Length > 0 && char.IsDigit(rest[0]) && rest.All(c => char.IsDigit(c) || c == '.') ? rest : null;
    }

    private static Entry[] Load()
    {
        using var stream = typeof(PenalCode).Assembly.GetManifestResourceStream(Table)
            ?? throw new InvalidOperationException("Falta la tabla del Código Penal dentro de Tai.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var entries = new List<Entry>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0 && line[0] != '#')
            {
                entries.Add(new Entry(Parse(line)));
            }
        }

        return entries.ToArray();
    }

    private static PenalArticle Parse(string line)
    {
        var columns = line.Split('\t');
        if (columns.Length != 5)
        {
            throw new InvalidDataException("Línea del Código Penal mal formada: " + line);
        }

        var severity = columns[4] switch
        {
            "LEVE" => Severity.Minor,
            "MODERADO" => Severity.Moderate,
            "GRAVE" => Severity.Serious,
            "FEDERAL" => Severity.Federal,
            _ => throw new InvalidDataException("Gravedad desconocida en el Código Penal: " + line),
        };

        return new PenalArticle(columns[0], columns[1], columns[2], columns[3], severity);
    }

    private sealed class Entry(PenalArticle article)
    {
        public PenalArticle Article { get; } = article;

        /// <summary>El nombre sin tildes ni mayúsculas, que es contra lo que se busca.</summary>
        public string Key { get; } = TextKey.From(article.Name);

        public string[] Words { get; } = TextKey.From(article.Name).Split(' ');
    }
}
