using System.Runtime.Serialization.Json;
using System.Text;
using Tai.Core.Fichas;
using Tai.Core.Informes;

namespace Tai.Core.Tests;

public class TiReportTests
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
        Bolos = 1,
        Arrests = 6,
    };

    private static readonly ReportInput Input = new("Extraordinario / 0147", "Lia Mora [114]", "Pau Gil [52]", "87", "https://imgur.com/a/abc");

    [Fact]
    public void Fills_the_web_template_from_the_ficha()
    {
        var fields = Decode(TiReport.Link(TiReport.DefaultWeb, Dario, Input));

        Assert.Equal("ti-facial", fields["documento"]);
        Assert.Equal("Dario", fields["sujetoNombre"]);
        Assert.Equal("Fuentes", fields["sujetoApellido"]);
        Assert.Equal("#PLMX", fields["sujetoId"]);
        Assert.Equal("87", fields["coincidencia"]);
        Assert.Equal("Lia Mora [114]", fields["agenteResolutor"]);
        Assert.Equal("Pau Gil [52]", fields["solicitante"]);
        Assert.Equal("Extraordinario / 0147", fields["ticket"]);
        Assert.Equal("https://imgur.com/a/abc", fields["rolesLink"]);
        Assert.Equal("Dario Fuentes #PLMX", fields["fotoCaption"]);
    }

    [Fact]
    public void Describes_the_ficha_in_the_observations() =>
        Assert.StartsWith(
            "Ficha Gubernamental del MDC: Dario Fuentes, #PLMX, masculino, 21 años, caucásica, residencia Adams. " +
            "Constan 0 ByC activos, 1 BOLO y 6 arrestos.",
            TiReport.Observations(Dario));

    [Fact]
    public void Keeps_compound_surnames_together()
    {
        var fields = Decode(TiReport.Link(TiReport.DefaultWeb, Dario with { Name = "Ana de la Vega" }, Input));

        Assert.Equal("Ana", fields["sujetoNombre"]);
        Assert.Equal("de la Vega", fields["sujetoApellido"]);
    }

    [Theory]
    [InlineData("87%", "87")]
    [InlineData("101", "")]
    [InlineData("-5", "")]
    [InlineData("mucho", "")]
    public void Only_accepts_a_real_percentage(string typed, string sent) =>
        Assert.Equal(sent, Decode(TiReport.Link(TiReport.DefaultWeb, Dario, Input with { Match = typed }))["coincidencia"]);

    [Fact]
    public void Drops_links_that_are_not_web_pages() =>
        Assert.Equal("", Decode(TiReport.Link(TiReport.DefaultWeb, Dario, Input with { RolesLink = "javascript:alert(1)" }))["rolesLink"]);

    [Fact]
    public void Survives_quotes_and_line_breaks()
    {
        var fields = Decode(TiReport.Link(TiReport.DefaultWeb, Dario, Input with { Ticket = "a\"b\\c\nd" }));

        Assert.Equal("a\"b\\c d", fields["ticket"]);
    }

    [Fact]
    public void Keeps_the_data_out_of_what_reaches_the_server()
    {
        var link = TiReport.Link(TiReport.DefaultWeb, Dario, Input);

        Assert.Equal("https://fiscalia-documento.vercel.app/", link.GetLeftPart(UriPartial.Path));
        Assert.StartsWith("#tai=", link.Fragment);
    }

    private static Dictionary<string, string> Decode(Uri link)
    {
        var payload = link.Fragment.Substring("#tai=".Length).Replace('-', '+').Replace('_', '/');
        payload += new string('=', (4 - (payload.Length % 4)) % 4);
        var serializer = new DataContractJsonSerializer(
            typeof(Dictionary<string, string>),
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        using var json = new MemoryStream(Convert.FromBase64String(payload));
        return (Dictionary<string, string>)serializer.ReadObject(json)!;
    }
}
