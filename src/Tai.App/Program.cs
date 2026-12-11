using Avalonia;
using Avalonia.Media;
using Tai.App.Platform;
using Velopack;

namespace Tai.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Antes que nada, y aquí mismo porque vpk lo comprueba al empaquetar: al instalar, actualizar
        // o desinstalar, Velopack arranca Tai con argumentos propios y lo termina desde esta línea.
        VelopackApp.Build().SetArgs(args).Run();

        if (OperatingSystem.IsLinux())
        {
            LinuxHeap.ReturnLargeBlocksToSystem();
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Inter va dentro del ejecutable: la misma letra en Windows y en Linux, sin depender de lo que tenga el sistema.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        // Un formulario no necesita la GPU: dibujar por software ahorra memoria e hilos y evita problemas de drivers.
        .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
        .With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] })
        .WithInterFont()
        .With(new FontManagerOptions { DefaultFamilyName = App.FontFamilyName });
}
