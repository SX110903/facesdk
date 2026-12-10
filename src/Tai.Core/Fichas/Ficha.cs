namespace Tai.Core.Fichas;

public enum Sex
{
    Unknown,
    Male,
    Female,
}

public enum FichaField
{
    Name,
    Code,
    Sex,
    Age,
    Ethnicity,
    Residence,
    ActiveByC,
    Bolos,
    Arrests,
}

/// <summary>Los datos de la Ficha Gubernamental del MDC que salen en el rol.</summary>
public sealed record Ficha
{
    public string Name { get; init; } = string.Empty;

    /// <summary>Código del personaje con almohadilla, por ejemplo "#KQRT".</summary>
    public string Code { get; init; } = string.Empty;

    public Sex Sex { get; init; }

    public int? Age { get; init; }

    /// <summary>Lo que la ficha llama "Raza", tal como aparece: "Caucásica", "Hispana"...</summary>
    public string Ethnicity { get; init; } = string.Empty;

    public string Residence { get; init; } = string.Empty;

    public int? ActiveByC { get; init; }

    public int? Bolos { get; init; }

    public int? Arrests { get; init; }

    /// <summary>Falso cuando la ficha no carga la foto y en su lugar sale "Editar ficha".</summary>
    public bool PhotoLoaded { get; init; } = true;

    public bool Has(FichaField field) => field switch
    {
        FichaField.Name => Name.Length > 0,
        FichaField.Code => Code.Length > 0,
        FichaField.Sex => Sex != Sex.Unknown,
        FichaField.Age => Age.HasValue,
        FichaField.Ethnicity => Ethnicity.Length > 0,
        FichaField.Residence => Residence.Length > 0,
        FichaField.ActiveByC => ActiveByC.HasValue,
        FichaField.Bolos => Bolos.HasValue,
        FichaField.Arrests => Arrests.HasValue,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    public Ficha WithNumber(FichaField field, int value) => field switch
    {
        FichaField.Age => this with { Age = value },
        FichaField.ActiveByC => this with { ActiveByC = value },
        FichaField.Bolos => this with { Bolos = value },
        FichaField.Arrests => this with { Arrests = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "No es un campo numérico."),
    };

    /// <summary>Copia en esta ficha el campo indicado de otra.</summary>
    public Ficha WithFieldFrom(Ficha other, FichaField field) => field switch
    {
        FichaField.Name => this with { Name = other.Name },
        FichaField.Code => this with { Code = other.Code },
        FichaField.Sex => this with { Sex = other.Sex },
        FichaField.Age => this with { Age = other.Age },
        FichaField.Ethnicity => this with { Ethnicity = other.Ethnicity },
        FichaField.Residence => this with { Residence = other.Residence },
        FichaField.ActiveByC => this with { ActiveByC = other.ActiveByC },
        FichaField.Bolos => this with { Bolos = other.Bolos },
        FichaField.Arrests => this with { Arrests = other.Arrests },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
}

public static class FichaFields
{
    public static IReadOnlyList<FichaField> All { get; } =
        (FichaField[])Enum.GetValues(typeof(FichaField));

    public static string Describe(FichaField field) => field switch
    {
        FichaField.Name => "el nombre",
        FichaField.Code => "el código",
        FichaField.Sex => "el género",
        FichaField.Age => "la edad",
        FichaField.Ethnicity => "la raza",
        FichaField.Residence => "la residencia",
        FichaField.ActiveByC => "los ByC activos",
        FichaField.Bolos => "los BOLO",
        FichaField.Arrests => "los arrestos",
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
}
