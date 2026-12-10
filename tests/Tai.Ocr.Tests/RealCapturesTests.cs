using System.Diagnostics;
using System.Text.Json;
using Tai.Core.Fichas;

namespace Tai.Ocr.Tests;

/// <summary>
/// Comprobación local con capturas reales, que no están en el repositorio. Se activa con la
/// variable TAI_CAPTURAS apuntando a una carpeta de PNG; junto a cada uno puede haber un JSON
/// con los campos esperados (name, code, sex, age, ethnicity, residence, byc, bolos, arrests).
/// Sin JSON solo se exige que salgan los nueve campos. Un campo mal leído pero marcado para
/// revisar se apunta en la salida y no hace fallar el test: la app lo resalta y el usuario lo
/// corrige antes de copiar.
/// </summary>
public class RealCapturesTests(EngineFixture engine, ITestOutputHelper output) : IClassFixture<EngineFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public async Task Reads_every_field_of_the_real_captures()
    {
        var folder = Environment.GetEnvironmentVariable("TAI_CAPTURAS");
        Assert.SkipWhen(folder is null || !Directory.Exists(folder), "Sin carpeta de capturas reales (TAI_CAPTURAS).");

        var failures = new List<string>();
        foreach (var path in Directory.GetFiles(folder, "*.png").Order(StringComparer.Ordinal))
        {
            var watch = Stopwatch.StartNew();
            var reading = await engine.ReadAsync(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            watch.Stop();

            var expected = await ExpectedFor(path);
            var wrong = FichaFields.All.Where(field => !Matches(reading.Ficha, expected, field)).ToList();
            var flagged = wrong.Where(reading.FieldsToReview.Contains).ToList();
            var silent = wrong.Except(flagged).ToList();
            output.WriteLine($"{Path.GetFileNameWithoutExtension(path)[..4]}: {watch.ElapsedMilliseconds} ms, {9 - wrong.Count}/9"
                + (flagged.Count == 0 ? string.Empty : $", para revisar: {string.Join(", ", flagged)}")
                + (silent.Count == 0 ? string.Empty : $", mal sin aviso: {string.Join(", ", silent)}"));

            failures.AddRange(silent.Select(field => $"{Path.GetFileName(path)} {field}"));
        }

        Assert.Empty(failures);
    }

    private static bool Matches(Ficha ficha, Ficha? expected, FichaField field) =>
        expected is null ? ficha.Has(field) : ficha.WithFieldFrom(expected, field) == ficha;

    private static async Task<Ficha?> ExpectedFor(string imagePath)
    {
        var jsonPath = Path.ChangeExtension(imagePath, ".json");
        if (!File.Exists(jsonPath))
        {
            return null;
        }

        await using var stream = File.OpenRead(jsonPath);
        var expected = await JsonSerializer.DeserializeAsync<ExpectedFicha>(stream, JsonOptions, TestContext.Current.CancellationToken);
        return expected?.ToFicha();
    }

    private sealed record ExpectedFicha(
        string Name, string Code, string Sex, int Age, string Ethnicity, string Residence, int Byc, int Bolos, int Arrests)
    {
        public Ficha ToFicha() => new()
        {
            Name = Name,
            Code = Code,
            Sex = Enum.Parse<Sex>(Sex, ignoreCase: true),
            Age = Age,
            Ethnicity = Ethnicity,
            Residence = Residence,
            ActiveByC = Byc,
            Bolos = Bolos,
            Arrests = Arrests,
        };
    }
}
