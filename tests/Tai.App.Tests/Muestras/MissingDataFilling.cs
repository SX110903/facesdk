using Tai.App.ViewModels;

namespace Tai.App.Tests.Muestras;

/// <summary>Para rellenar en un test lo que pide la ventana de datos, como lo haría quien usa Tai.</summary>
internal static class MissingDataFilling
{
    public static TextDatum Text(this MissingDataViewModel missing, string label) =>
        missing.Data.OfType<TextDatum>().Single(datum => datum.Label == label);

    public static ChargeSelection Charges(this MissingDataViewModel missing) =>
        missing.Data.OfType<ChargesDatum>().Single().Charges;

    public static IEnumerable<string> Labels(this MissingDataViewModel missing) => missing.Data.Select(datum => datum.Label);
}
