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

    [Fact]
    public void Splits_the_name_like_the_web_form()
    {
        Assert.Equal("Dario", TiReport.FirstName(Dario));
        Assert.Equal("Fuentes", TiReport.LastName(Dario));
    }

    [Fact]
    public void Keeps_compound_surnames_together()
    {
        var ana = Dario with { Name = "Ana de la Vega" };

        Assert.Equal("Ana", TiReport.FirstName(ana));
        Assert.Equal("de la Vega", TiReport.LastName(ana));
    }

    [Fact]
    public void A_single_name_has_no_surname() =>
        Assert.Equal("", TiReport.LastName(Dario with { Name = "Dario" }));

    [Fact]
    public void Captions_the_photo_with_name_and_code() =>
        Assert.Equal("Dario Fuentes #PLMX", TiReport.Caption(Dario));

    [Fact]
    public void Describes_the_ficha_in_the_observations() =>
        Assert.StartsWith(
            "Ficha Gubernamental del MDC: Dario Fuentes, #PLMX, masculino, 21 años, caucásica, residencia Adams. " +
            "Constan 0 ByC activos, 1 BOLO y 6 arrestos.",
            TiReport.Observations(Dario));

    [Fact]
    public void Marks_what_the_ficha_did_not_say() =>
        Assert.Contains("[?] arrestos", TiReport.Observations(Dario with { Arrests = null }));

    [Fact]
    public void Dates_the_report_in_utc()
    {
        // Las 00:30 del 11 en Madrid siguen siendo el día 10 en UTC.
        var madrid = new DateTimeOffset(2026, 12, 11, 0, 30, 0, TimeSpan.FromHours(1));

        Assert.Equal("10/12/2026 23:30 UTC", TiReport.Date(madrid));
    }
}
