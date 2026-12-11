using System.Globalization;
using Tai.Core.Roles;

namespace Tai.Core.Informes;

/// <summary>
/// La Solicitud de Orden de Busca y Captura: los mismos apartados y valores de partida que la
/// plantilla de fiscalia-documento, y lo que se puede decir del reconocimiento facial que la acompaña.
/// </summary>
public static class WarrantRequest
{
    public const string LegalBasis =
        "Art. 28 de la Constitución de San Andreas, garantizando los derechos del Art. 11.3 y Art. 19 (asistencia letrada y proceso justo).";

    public const string Court = "Los Santos Courts - Tribunal de Justicia";
    public const string SignPlace = "Los Santos";

    /// <summary>El tipo de prueba con el que entra el Informe TI, que no está entre los de la web.</summary>
    public const string RecognitionKind = "Informe Técnico TI";

    public static IReadOnlyList<string> EvidenceKinds { get; } =
    [
        "Fotografía del sujeto",
        "Video de identificación",
        "Informe policial",
        "Testimonios",
        "Antecedentes penales",
        "Documentos de identidad",
    ];

    /// <summary>La fecha de la firma, en UTC+0 como todo lo que fecha Tai.</summary>
    public static string SignDate(DateTimeOffset now) =>
        now.UtcDateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// Lo que la solicitud dice del Informe TI. Habla de similitud y no de identificación porque
    /// el programa da un parecido, que es lo mismo que consta en el propio informe.
    /// </summary>
    public static string RecognitionSummary(string ticket, string date, string match, string name, string code) =>
        $"Informe Técnico TI de reconocimiento facial, ticket {Or(ticket, "[ticket]")}, del {Or(date, "[fecha]")}: " +
        $"similitud del {Percent(match)} con la Ficha Gubernamental del MDC de {Or(name, "[nombre]")}, {Or(code, "[código]")}. " +
        "Se adjunta.";

    // La coincidencia se escribe como «97», «97%» o «97 %»: en el texto sale siempre igual.
    private static string Percent(string match)
    {
        var number = ChatText.Clean(match).TrimEnd('%').TrimEnd();
        return number.Length > 0 ? number + " %" : "[coincidencia] %";
    }

    private static string Or(string value, string placeholder)
    {
        var clean = ChatText.Clean(value);
        return clean.Length > 0 ? clean : placeholder;
    }
}
