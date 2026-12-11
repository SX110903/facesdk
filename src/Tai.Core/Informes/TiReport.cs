using System.Globalization;
using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.Core.Informes;

/// <summary>
/// El Informe Técnico TI de reconocimiento facial: los mismos campos y valores de partida que la
/// plantilla de fiscalia-documento, y lo que se puede sacar de la ficha.
/// </summary>
public static class TiReport
{
    public const string ResolverDepartment = "TI — Reconocimiento Facial";
    public const string RequesterDepartment = "SADOJ";
    public const string RelatedInvestigation = "N/A";
    public const string Reason = "Reconocimiento Facial";
    public const string Study = "Reconocimiento Facial";
    public const string StudyPlace = "Laboratorio Interno";
    public const string Resources = "Sistema ROC, MDC Report, DC., Registro de propiedades de los EE.UU.";

    /// <summary>Fecha y hora siempre en UTC+0, como en la web, sea cual sea la hora del equipo.</summary>
    public static string Date(DateTimeOffset now) =>
        now.UtcDateTime.ToString("dd/MM/yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture);

    /// <summary>La primera palabra del nombre; el resto es apellido, aunque sea compuesto.</summary>
    public static string FirstName(Ficha ficha) => SplitName(ficha).First;

    public static string LastName(Ficha ficha) => SplitName(ficha).Last;

    public static string Caption(Ficha ficha) => ChatText.Clean($"{ficha.Name} {ficha.Code}");

    public static string Observations(Ficha ficha)
    {
        var sex = ficha.Sex switch
        {
            Sex.Male => "masculino",
            Sex.Female => "femenino",
            _ => "[género]",
        };

        return $"Ficha Gubernamental del MDC: {Or(ficha.Name, "[nombre]")}, {Or(ficha.Code, "[código]")}, {sex}, " +
               $"{Count(ficha.Age, "año", "años")}, {Or(ficha.Ethnicity.ToLowerInvariant(), "[raza]")}, " +
               $"residencia {Or(ficha.Residence, "[residencia]")}. Constan {Count(ficha.ActiveByC, "ByC activo", "ByC activos")}, " +
               $"{Count(ficha.Bolos, "BOLO", "BOLO")} y {Count(ficha.Arrests, "arresto", "arrestos")}. " +
               "El reconocimiento facial no es prueba autónoma: la identificación se debe corroborar con otros elementos.";
    }

    private static (string First, string Last) SplitName(Ficha ficha)
    {
        var name = ChatText.Clean(ficha.Name);
        var space = name.IndexOf(' ');
        return space < 0 ? (name, "") : (name.Substring(0, space), name.Substring(space + 1));
    }

    private static string Or(string value, string placeholder)
    {
        var clean = ChatText.Clean(value);
        return clean.Length > 0 ? clean : placeholder;
    }

    private static string Count(int? value, string singular, string plural) => value switch
    {
        null => $"[?] {plural}",
        1 => $"1 {singular}",
        _ => $"{value.Value.ToString(CultureInfo.InvariantCulture)} {plural}",
    };
}
