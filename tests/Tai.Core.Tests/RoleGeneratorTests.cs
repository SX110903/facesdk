using Tai.Core.Fichas;
using Tai.Core.Roles;

namespace Tai.Core.Tests;

public class RoleGeneratorTests
{
    private static readonly Ficha Dario = new()
    {
        Name = "Dario Fuentes",
        Code = "#PLMX",
        Sex = Sex.Male,
        Age = 21,
        Ethnicity = "Caucásica",
        Residence = "Adams",
        ActiveByC = 0,
        Bolos = 0,
        Arrests = 6,
    };

    [Fact]
    public void Writes_the_four_messages_used_in_game()
    {
        var lines = new RoleGenerator().Generate(Dario).Select(l => l.ChatMessage);

        Assert.Equal(
            [
                "/me abre el clip en la laptop, lo pausa en el rostro del sujeto y extrae el fotograma como imagen. Inicia el programa FaceSDK y sube la imagen de #PLMX en un archivo codificado en TIFF al programa.",
                "/do FaceSDK comenzaría a comparar todos los rostros con la base de datos a nivel estatal. La pantalla iría indicando 30%... 60%... 80%... 100%. ROSTRO ENCONTRADO. Se ha encontrado una similitud con un rostro en la base de datos.",
                "/me abre la ficha que devuelve el programa, compara su foto con el fotograma, guarda ambos en la carpeta de la causa y cierra FaceSDK.",
                "/do La Ficha Gubernamental mostraría: Dario Fuentes, #PLMX, masculino, 21 años, caucásica, residencia Adams. Constaría 0 ByC activos, 0 BOLO y 6 arrestos. Archivos guardados en la carpeta de la causa.",
            ],
            lines);
    }

    [Fact]
    public void Adapts_to_a_woman_whose_photo_does_not_load()
    {
        var marta = Dario with
        {
            Name = "Marta Vidal",
            Code = "#ZBNA",
            Sex = Sex.Female,
            Age = 28,
            Arrests = 1,
            PhotoLoaded = false,
        };

        var lines = new RoleGenerator().Generate(marta);

        Assert.Contains("en el rostro de la sujeta", lines[0].Text);
        Assert.Equal(
            "/me abre la ficha que devuelve el programa, la guarda junto al fotograma en la carpeta de la causa y cierra FaceSDK.",
            lines[2].ChatMessage);
        Assert.EndsWith("Constaría 0 ByC activos, 0 BOLO y 1 arresto. Archivos guardados en la carpeta de la causa.", lines[3].Text);
    }

    [Fact]
    public void Uses_singular_when_there_is_only_one()
    {
        var text = new RoleGenerator().Generate(Dario with { Age = 1, ActiveByC = 1, Bolos = 1, Arrests = 1 })[3].Text;

        Assert.Contains(", 1 año,", text);
        Assert.Contains("Constaría 1 ByC activo, 1 BOLO y 1 arresto.", text);
    }

    [Fact]
    public void Leaves_a_visible_gap_for_each_missing_field()
    {
        var lines = new RoleGenerator().Generate(Dario with { Code = "", Age = null, Sex = Sex.Unknown });

        Assert.False(lines[0].IsReady);
        Assert.Equal([FichaField.Sex, FichaField.Code], lines[0].Missing);
        Assert.Contains("[código]", lines[0].Text);
        Assert.True(lines[1].IsReady);
        Assert.True(lines[2].IsReady);
        Assert.Equal([FichaField.Sex, FichaField.Age, FichaField.Code], lines[3].Missing);
        Assert.Contains("[género], [?] años", lines[3].Text);
    }

    [Fact]
    public void Never_splits_a_message_even_if_a_field_tries_to()
    {
        var sneaky = Dario with { Name = "Dario\r\n/ooc hola", Residence = "Adams\u2028/me baila" };

        foreach (var line in new RoleGenerator().Generate(sneaky))
        {
            Assert.DoesNotContain('\n', line.ChatMessage);
            Assert.DoesNotContain('\r', line.ChatMessage);
            Assert.DoesNotContain('\u2028', line.ChatMessage);
        }
    }

    [Fact]
    public void Uses_the_program_and_scope_of_the_template()
    {
        var lines = new RoleGenerator(new RoleTemplate("ROC", "nacional")).Generate(Dario);

        Assert.Contains("Inicia el programa ROC", lines[0].Text);
        Assert.StartsWith("ROC comenzaría a comparar todos los rostros con la base de datos a nivel nacional.", lines[1].Text);
        Assert.EndsWith("cierra ROC.", lines[2].Text);
    }

    [Fact]
    public void An_empty_template_falls_back_to_FaceSDK()
    {
        var template = new RoleTemplate(" ", "\n");

        Assert.Equal(RoleTemplate.Default, template);
    }
}
