using Tai.Core.Penal;

namespace Tai.App.ViewModels;

/// <summary>
/// Un delito de la solicitud. Sale del Código Penal o se escribe a mano, y en los dos casos se
/// puede retocar: el código cambia sin aviso y la tabla que lleva Tai puede quedarse atrás.
/// </summary>
internal sealed class ChargeViewModel : Observable
{
    private int _number;
    private string _article;
    private string _name;
    private string _severity;

    public ChargeViewModel(string article, string name, string severity)
    {
        _article = article;
        _name = name;
        _severity = severity;
    }

    /// <summary>Las gravedades del Código Penal, por si hay que elegir una a mano.</summary>
    public static IReadOnlyList<string> Severities { get; } =
        [.. Enum.GetValues<Severity>().Select(PenalArticle.NameOf)];

    /// <summary>El puesto que ocupa en la tabla de la solicitud, empezando por 1.</summary>
    public int Number
    {
        get => _number;
        internal set => Set(ref _number, value);
    }

    /// <summary>La tipificación, citada con documento y número: «Código Penal, Art. 8.7».</summary>
    public string Article
    {
        get => _article;
        set => Set(ref _article, value ?? string.Empty);
    }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value ?? string.Empty);
    }

    public string Severity
    {
        get => _severity;
        set => Set(ref _severity, value ?? string.Empty);
    }

    /// <summary>Una fila sin artículo ni nombre todavía no es un delito.</summary>
    public bool IsBlank => _article.Trim().Length == 0 && _name.Trim().Length == 0;

    public static ChargeViewModel From(PenalArticle article) =>
        new(article.Citation, article.Name, article.SeverityName);
}
