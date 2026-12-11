using Tai.Core.Informes;

namespace Tai.Core.Tests;

public class WarrantRequestTests
{
    [Fact]
    public void The_recognition_is_cited_as_a_similarity_with_its_ticket_and_date()
    {
        var summary = WarrantRequest.RecognitionSummary(
            "Extraordinario / 0147", "11/12/2026 18:05 UTC", "97", "Dario Fuentes", "#PLMX");

        Assert.Equal(
            "Informe Técnico TI de reconocimiento facial, ticket Extraordinario / 0147, del 11/12/2026 18:05 UTC: " +
            "similitud del 97 % con la Ficha Gubernamental del MDC de Dario Fuentes, #PLMX. Se adjunta.",
            summary);
    }

    [Theory]
    [InlineData("97")]
    [InlineData("97%")]
    [InlineData(" 97 % ")]
    public void The_percentage_reads_the_same_however_it_was_typed(string match) =>
        Assert.Contains("similitud del 97 % con", WarrantRequest.RecognitionSummary("T", "F", match, "N", "#C"), StringComparison.Ordinal);

    [Fact]
    public void What_is_not_known_yet_shows_as_a_gap_to_fill()
    {
        var summary = WarrantRequest.RecognitionSummary("", "", "", "", "");

        Assert.Contains("ticket [ticket]", summary, StringComparison.Ordinal);
        Assert.Contains("del [fecha]", summary, StringComparison.Ordinal);
        Assert.Contains("[coincidencia] %", summary, StringComparison.Ordinal);
        Assert.Contains("de [nombre], [código]", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void The_sign_date_is_the_utc_day() =>
        Assert.Equal("12/12/2026", WarrantRequest.SignDate(new DateTimeOffset(2026, 12, 11, 23, 30, 0, TimeSpan.FromHours(-5))));

    [Fact]
    public void Starts_from_the_same_values_as_the_web_form()
    {
        Assert.Equal("Los Santos Courts - Tribunal de Justicia", WarrantRequest.Court);
        Assert.StartsWith("Art. 28 de la Constitución de San Andreas", WarrantRequest.LegalBasis, StringComparison.Ordinal);
        Assert.Equal(6, WarrantRequest.EvidenceKinds.Count);
        Assert.DoesNotContain(WarrantRequest.RecognitionKind, WarrantRequest.EvidenceKinds);
    }
}
