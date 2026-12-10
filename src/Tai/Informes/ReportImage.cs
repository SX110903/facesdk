using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tai.ViewModels;

namespace Tai.Informes;

/// <summary>Dibuja el informe en una imagen sin mostrarlo, con la misma página que se ve en la ventana.</summary>
internal static class ReportImage
{
    // El doble de resolución, como el «Guardar PNG» de la web: se lee bien al ampliarlo.
    private const double Scale = 2;

    public static BitmapSource Render(ReportViewModel report)
    {
        var page = new ReportPage { DataContext = report, IsExport = true };
        page.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        page.Arrange(new Rect(page.DesiredSize));
        page.UpdateLayout();

        var size = page.RenderSize;
        var image = new RenderTargetBitmap(
            (int)Math.Ceiling(size.Width * Scale),
            (int)Math.Ceiling(size.Height * Scale),
            96 * Scale,
            96 * Scale,
            PixelFormats.Pbgra32);
        image.Render(page);
        image.Freeze();
        return image;
    }
}
