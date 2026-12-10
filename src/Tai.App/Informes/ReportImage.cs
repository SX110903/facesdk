using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Tai.App.ViewModels;

namespace Tai.App.Informes;

/// <summary>Dibuja el informe en una imagen sin mostrarlo, con la misma página que se ve en la ventana.</summary>
internal static class ReportImage
{
    // El doble de resolución, como el «Guardar PNG» de la web: se lee bien al ampliarlo.
    private const double Scale = 2;

    public static Bitmap Render(ReportViewModel report)
    {
        var page = new ReportPage { DataContext = report, IsExport = true };

        // Los presentadores de contenido solo crean sus hijos dentro de un árbol lógico con raíz,
        // y la única raíz que hay es una ventana: esta no se muestra nunca y se cierra al terminar.
        var host = new Window { Content = page };
        try
        {
            page.Measure(Size.Infinity);
            page.Arrange(new Rect(page.DesiredSize));

            var size = page.Bounds.Size;
            var image = new RenderTargetBitmap(
                new PixelSize((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale)),
                new Vector(96 * Scale, 96 * Scale));
            image.Render(page);
            return image;
        }
        finally
        {
            host.Content = null;
            host.Close();
        }
    }
}
