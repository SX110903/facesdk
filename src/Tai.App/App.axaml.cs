using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Tai.App.Diagnostico;
using Tai.App.Ocr;
using Tai.App.Settings;
using Tai.App.ViewModels;
using Tai.Ocr;
using Tai.Updates;

namespace Tai.App;

public partial class App : Application
{
    public const string FontFamilyName = "fonts:Inter#Inter";

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var engine = LoadEngine();
            desktop.Exit += (_, _) => engine.Dispose();

            if (DiagnosticReport.TryParse(desktop.Args ?? [], out var reportPath, out var imagePath))
            {
                // Que cerrar la ventana de prueba no termine la app antes de escribir el informe.
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                RunDiagnostic(desktop, engine, reportPath, imagePath);
            }
            else
            {
                var window = CreateMainWindow(engine);
                desktop.MainWindow = window;
                Dispatcher.UIThread.UnhandledException += (_, e) =>
                {
                    e.Handled = true;
                    window.ViewModel.ShowFailure(e.Exception);
                };
                KeepUpdated(desktop, window.ViewModel);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    // El único punto donde se elige el motor de lectura.
    private static ReadingEngine LoadEngine() => new(OcrEngine.Load);

    // La versión nueva se baja en segundo plano y se instala al cerrar; el usuario solo ve el aviso.
    private static void KeepUpdated(IClassicDesktopStyleApplicationLifetime desktop, MainViewModel viewModel)
    {
        var updater = Updater.ForRepository(new Uri("https://github.com/SX110903/facesdk"));
        desktop.Exit += (_, _) => updater.ApplyOnExit();
        _ = updater.RunAsync(message => Dispatcher.UIThread.Post(() => viewModel.ShowStatus(message, StatusKind.Info)));
    }

    internal static MainWindow CreateMainWindow(ReadingEngine engine) =>
        new(engine, new SettingsSession(SettingsStore.ForCurrentUser()));

    private static async void RunDiagnostic(IClassicDesktopStyleApplicationLifetime desktop, ReadingEngine engine, string reportPath, string? imagePath)
    {
        var exitCode = await DiagnosticReport.RunAsync(reportPath, imagePath, engine, () => CheckMainWindowAsync(engine));
        desktop.Shutdown(exitCode);
    }

    // Comprueba que la ventana, su tema y sus controles cargan y se dibujan, sin enseñarla.
    // Una ventana sin mostrar no se mide ni se dibuja; su contenido, que ya cuelga de ella y del tema, sí.
    private static Task CheckMainWindowAsync(ReadingEngine engine)
    {
        var window = CreateMainWindow(engine);
        var content = (Control)window.Content!;
        var size = new Size(window.Width, window.Height);
        content.Measure(size);
        content.Arrange(new Rect(size));

        using var image = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height));
        image.Render(content);
        window.Close();
        return Task.CompletedTask;
    }
}
