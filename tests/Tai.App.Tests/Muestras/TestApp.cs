using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Tai.App.Tests.Muestras;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace Tai.App.Tests.Muestras;

/// <summary>
/// La app de verdad, con su tema y sus fuentes, dibujando con Skia sin pantalla. Así los tests
/// cargan las vistas como lo hará Tai y las imágenes salen con el aspecto real.
/// </summary>
public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
        .WithInterFont()
        .With(new FontManagerOptions { DefaultFamilyName = App.FontFamilyName });
}

/// <summary>Ejecuta un test en el hilo de interfaz de la sesión sin pantalla.</summary>
internal static class Ui
{
    private static HeadlessUnitTestSession Session => HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Ui).Assembly);

    public static Task RunAsync(Func<Task> test) => Session.Dispatch(
        async () =>
        {
            await test().ConfigureAwait(true);
            return true;
        },
        CancellationToken.None);
}
