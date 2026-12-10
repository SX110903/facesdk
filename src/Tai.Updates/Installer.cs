using Velopack;
using Velopack.Locators;

namespace Tai.Updates;

/// <summary>
/// Lo primero que ejecuta <c>Main</c>. Al instalar, actualizar o desinstalar, Velopack lanza el
/// ejecutable con argumentos propios y termina el proceso desde aquí, sin abrir la ventana. Por
/// eso no puede haber nada antes: se ejecutaría también en esos momentos.
/// </summary>
public static class Installer
{
    public static void Run(string[] args) => VelopackApp.Build().SetArgs(args).Run();

    /// <summary>
    /// La versión instalada, o null si Tai no se instaló con el instalador ni con el AppImage,
    /// por ejemplo al ejecutarlo desde la carpeta de compilación.
    /// </summary>
    public static string? InstalledVersion => VelopackLocator.Current.CurrentlyInstalledVersion?.ToString();
}
