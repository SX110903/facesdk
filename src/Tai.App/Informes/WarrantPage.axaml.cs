using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Tai.App.Informes;

/// <summary>La hoja de la Solicitud de Orden de Busca y Captura.</summary>
public partial class WarrantPage : DocumentPage
{
    // Trazados de Lucide (licencia ISC), los que usa la web. https://lucide.dev
    private static readonly Geometry Video = Geometry.Parse(
        "M16 13 l5.223 3.482 a0.5 0.5 0 0 0 0.777 -0.416 V7.87 a0.5 0.5 0 0 0 -0.752 -0.432 L16 10.5 " +
        "M4 6 h10 a2 2 0 0 1 2 2 v8 a2 2 0 0 1 -2 2 H4 a2 2 0 0 1 -2 -2 V8 a2 2 0 0 1 2 -2 z");

    private static readonly Geometry Picture = Geometry.Parse(
        "M5 3 h14 a2 2 0 0 1 2 2 v14 a2 2 0 0 1 -2 2 H5 a2 2 0 0 1 -2 -2 V5 a2 2 0 0 1 2 -2 z " +
        "M11 9 a2 2 0 1 1 -4 0 a2 2 0 0 1 4 0 z " +
        "M21 15 l-3.086 -3.086 a2 2 0 0 0 -2.828 0 L6 21");

    private static readonly Geometry Link = Geometry.Parse(
        "M10 13 a5 5 0 0 0 7.54 0.54 l3 -3 a5 5 0 0 0 -7.07 -7.07 l-1.72 1.71 " +
        "M14 11 a5 5 0 0 0 -7.54 -0.54 l-3 3 a5 5 0 0 0 7.07 7.07 l1.71 -1.71");

    public WarrantPage() => InitializeComponent();

    public static FuncValueConverter<string?, double> SignatureSize { get; } =
        new(name => name?.Length > 20 ? 28 : 36);

    /// <summary>
    /// El icono de una prueba según su tipo, con el criterio de la web: los vídeos y las imágenes
    /// llevan el suyo y todo lo demás, el del enlace.
    /// </summary>
    public static FuncValueConverter<string?, Geometry> KindIcon { get; } = new(kind =>
    {
        if (Mentions(kind, "video") || Mentions(kind, "vídeo"))
        {
            return Video;
        }

        return Mentions(kind, "imagen") || Mentions(kind, "foto") ? Picture : Link;
    });

    private static bool Mentions(string? kind, string word) =>
        kind is not null && kind.Contains(word, StringComparison.OrdinalIgnoreCase);
}
