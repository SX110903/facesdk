using System.Globalization;
using System.Text;
using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.Core.Informes;

/// <summary>Lo que solo sabe el agente: el resto del informe sale de la ficha.</summary>
public sealed record ReportInput(string Ticket, string Agent, string Requester, string Match, string RolesLink);

/// <summary>
/// El Informe Técnico TI de reconocimiento facial de fiscalia-documento, relleno con la ficha.
/// Los datos viajan en el fragmento de la dirección (lo que va detrás de #): el navegador no
/// lo manda al servidor y la web lo lee en el propio equipo.
/// </summary>
public static class TiReport
{
    public static readonly Uri DefaultWeb = new("https://fiscalia-documento.vercel.app/");

    // Mismo nombre de campo que TiFacialFormData en la web.
    public static IReadOnlyList<KeyValuePair<string, string>> Fields(Ficha ficha, ReportInput input)
    {
        var name = ChatText.Clean(ficha.Name);
        var firstSpace = name.IndexOf(' ');

        return
        [
            new("documento", "ti-facial"),
            new("ticket", ChatText.Clean(input.Ticket)),
            new("agenteResolutor", ChatText.Clean(input.Agent)),
            new("solicitante", ChatText.Clean(input.Requester)),
            new("rolesLink", WebLink(input.RolesLink)),
            new("sujetoNombre", firstSpace < 0 ? name : name.Substring(0, firstSpace)),
            new("sujetoApellido", firstSpace < 0 ? "" : name.Substring(firstSpace + 1)),
            new("sujetoId", ChatText.Clean(ficha.Code)),
            new("coincidencia", Percentage(input.Match)),
            new("fotoCaption", ChatText.Clean($"{name} {ficha.Code}")),
            new("observaciones", Observations(ficha)),
        ];
    }

    public static Uri Link(Uri web, Ficha ficha, ReportInput input)
    {
        var json = Encoding.UTF8.GetBytes(JsonObject(Fields(ficha, input)));
        var payload = Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return new Uri(web, "#tai=" + payload);
    }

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

    private static string Percentage(string text) =>
        int.TryParse(text.Trim().TrimEnd('%'), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value <= 100
            ? value.ToString(CultureInfo.InvariantCulture)
            : "";

    private static string WebLink(string text) =>
        Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.AbsoluteUri
            : "";

    private static string JsonObject(IEnumerable<KeyValuePair<string, string>> fields) =>
        "{" + string.Join(",", fields.Select(f => JsonString(f.Key) + ":" + JsonString(f.Value))) + "}";

    private static string JsonString(string text)
    {
        var json = new StringBuilder("\"", text.Length + 2);
        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    json.Append("\\\"");
                    break;
                case '\\':
                    json.Append("\\\\");
                    break;
                case < ' ':
                    json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    break;
                default:
                    json.Append(c);
                    break;
            }
        }

        return json.Append('"').ToString();
    }
}
