using System.Globalization;
using Tai.Core.Fichas;

namespace Tai.Core.Roles;

/// <summary>
/// Escribe los cuatro mensajes del reconocimiento facial (/me, /do, /me, /do) con los
/// datos de la ficha. Cada uno es una sola línea para pegar en el chat.
/// </summary>
public sealed class RoleGenerator(RoleTemplate template)
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    public RoleGenerator()
        : this(RoleTemplate.Default)
    {
    }

    public IReadOnlyList<RoleLine> Generate(Ficha ficha) =>
    [
        ExtractFrame(ficha),
        RunComparison(),
        SaveResult(ficha),
        ShowFicha(ficha),
    ];

    private RoleLine ExtractFrame(Ficha ficha)
    {
        var slots = new Slots();
        var subject = ficha.Sex switch
        {
            Sex.Female => "de la sujeta",
            Sex.Male => "del sujeto",
            _ => slots.Missing(FichaField.Sex, "del sujeto"),
        };

        return slots.Line(
            "/me",
            $"abre el clip en la laptop, lo pausa en el rostro {subject} y extrae el fotograma como imagen. " +
            $"Inicia el programa {template.Program} y sube la imagen de {slots.Text(FichaField.Code, ficha.Code)} " +
            "en un archivo codificado en TIFF al programa.");
    }

    private RoleLine RunComparison() => new Slots().Line(
        "/do",
        $"{template.Program} comenzaría a comparar todos los rostros con la base de datos a nivel {template.Scope}. " +
        "La pantalla iría indicando 30%... 60%... 80%... 100%. ROSTRO ENCONTRADO. " +
        "Se ha encontrado una similitud con un rostro en la base de datos.");

    // Si la ficha no carga la foto no hay nada con qué comparar el fotograma.
    private RoleLine SaveResult(Ficha ficha) => new Slots().Line(
        "/me",
        ficha.PhotoLoaded
            ? $"abre la ficha que devuelve el programa, compara su foto con el fotograma, guarda ambos en la carpeta de la causa y cierra {template.Program}."
            : $"abre la ficha que devuelve el programa, la guarda junto al fotograma en la carpeta de la causa y cierra {template.Program}.");

    private static RoleLine ShowFicha(Ficha ficha)
    {
        var slots = new Slots();

        var sex = ficha.Sex switch
        {
            Sex.Male => "masculino",
            Sex.Female => "femenino",
            _ => slots.Missing(FichaField.Sex, "[género]"),
        };

        var age = slots.Count(FichaField.Age, ficha.Age, "año", "años");
        var ethnicity = slots.Text(FichaField.Ethnicity, ficha.Ethnicity.ToLower(Spanish));
        var byc = slots.Count(FichaField.ActiveByC, ficha.ActiveByC, "ByC activo", "ByC activos");
        var bolos = slots.Count(FichaField.Bolos, ficha.Bolos, "BOLO", "BOLO");
        var arrests = slots.Count(FichaField.Arrests, ficha.Arrests, "arresto", "arrestos");

        return slots.Line(
            "/do",
            $"La Ficha Gubernamental mostraría: {slots.Text(FichaField.Name, ficha.Name)}, {slots.Text(FichaField.Code, ficha.Code)}, " +
            $"{sex}, {age}, {ethnicity}, residencia {slots.Text(FichaField.Residence, ficha.Residence)}. " +
            $"Constaría {byc}, {bolos} y {arrests}. Archivos guardados en la carpeta de la causa.");
    }

    /// <summary>Rellena los huecos de una línea y apunta los que se quedan vacíos.</summary>
    private sealed class Slots
    {
        private readonly List<FichaField> _missing = [];

        public string Text(FichaField field, string value)
        {
            var clean = ChatText.Clean(value);
            return clean.Length > 0 ? clean : Missing(field, Placeholder(field));
        }

        public string Count(FichaField field, int? value, string singular, string plural) => value switch
        {
            null => Missing(field, $"[?] {plural}"),
            1 => $"1 {singular}",
            _ => $"{value.Value.ToString(CultureInfo.InvariantCulture)} {plural}",
        };

        public string Missing(FichaField field, string shown)
        {
            if (!_missing.Contains(field))
            {
                _missing.Add(field);
            }

            return shown;
        }

        public RoleLine Line(string command, string text) => new(command, text, _missing);

        private static string Placeholder(FichaField field) => field switch
        {
            FichaField.Name => "[nombre]",
            FichaField.Code => "[código]",
            FichaField.Sex => "[género]",
            FichaField.Age => "[edad]",
            FichaField.Ethnicity => "[raza]",
            FichaField.Residence => "[residencia]",
            FichaField.ActiveByC => "[ByC]",
            FichaField.Bolos => "[BOLO]",
            FichaField.Arrests => "[arrestos]",
            _ => "[?]",
        };
    }
}
