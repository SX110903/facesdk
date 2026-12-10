using Avalonia;
using Avalonia.Media;

namespace Tai.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    // Inter va dentro del ejecutable: la misma letra en Windows y en Linux, sin depender de lo que tenga el sistema.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        // Un formulario no necesita la GPU: dibujar por software ahorra memoria e hilos y evita problemas de drivers.
        .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
        .With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] })
        .WithInterFont()
        .With(new FontManagerOptions { DefaultFamilyName = App.FontFamilyName });
}
