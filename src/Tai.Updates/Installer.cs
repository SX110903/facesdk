using Velopack.Locators;

namespace Tai.Updates;

/// <summary>Lo que Velopack sabe de cómo está instalado Tai.</summary>
public static class Installer
{
    /// <summary>
    /// La versión instalada, o null si Tai no se instaló con el instalador ni con el AppImage,
    /// por ejemplo al ejecutarlo desde la carpeta de compilación.
    /// </summary>
    public static string? InstalledVersion => VelopackLocator.Current.CurrentlyInstalledVersion?.ToString();
}
