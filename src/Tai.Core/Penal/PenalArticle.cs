namespace Tai.Core.Penal;

public enum Severity
{
    Minor,
    Moderate,
    Serious,
    Federal,
}

/// <summary>
/// Un artículo del Código Penal de San Andreas tal como figura en su tabla de sanciones.
/// La multa y la cárcel van como texto porque así vienen: con su símbolo, o «—» si no constan.
/// </summary>
public sealed record PenalArticle(string Number, string Name, string Fine, string Jail, Severity Severity)
{
    /// <summary>Cómo se cita en un escrito: «Código Penal, Art. 8.7».</summary>
    public string Citation => "Código Penal, Art. " + Number;

    public string SeverityName => NameOf(Severity);

    /// <summary>La multa y la cárcel en una línea. La cárcel va sin unidad porque el código no la da.</summary>
    public string Sanction => $"Multa: {Fine} · Cárcel: {Jail}";

    /// <summary>La gravedad con las palabras del propio código, que no son las de la plantilla de la web.</summary>
    public static string NameOf(Severity severity) => severity switch
    {
        Severity.Minor => "Leve",
        Severity.Moderate => "Moderado",
        Severity.Serious => "Grave",
        Severity.Federal => "Federal",
        _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "Gravedad sin nombre."),
    };
}
