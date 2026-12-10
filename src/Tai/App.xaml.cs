using System.Windows;
using System.Windows.Threading;
using Tai.Informes;
using Tai.Ocr;
using Tai.Settings;
using Tai.ViewModels;

namespace Tai;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && e.Args[0] == DiagnosticReport.Flag)
        {
            // Que cerrar la ventana de prueba no termine la app antes de escribir el informe.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var imagePath = e.Args.Length > 2 ? e.Args[2] : null;
            Shutdown(DiagnosticReport.Run(e.Args[1], imagePath, OpenAndCloseMainWindow));
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            CreateMainWindow().Show();
        }
        catch (Exception ex)
        {
            // Sin ventana la app se quedaría abierta en segundo plano sin que nadie la vea.
            ShowError("Tai no ha podido arrancar:\n\n" + ex.Message);
            Shutdown(1);
        }
    }

    private static MainWindow CreateMainWindow()
    {
        var ocr = new WindowsOcr();
        var problem = ocr.IsAvailable ? null : new OcrUnavailableException().Message;
        var settings = new SettingsSession(SettingsStore.ForCurrentUser());
        return new MainWindow(new MainViewModel(ocr, settings, ReportImage.Render, problem));
    }

    // Para el diagnóstico: comprueba que la ventana y su tema cargan sin mostrarla en pantalla.
    private static void OpenAndCloseMainWindow()
    {
        var window = CreateMainWindow();
        window.ShowActivated = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -32000;
        window.Top = -32000;
        window.Show();
        window.UpdateLayout();
        window.Close();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowError("Algo ha fallado y Tai no sabe recuperarse de esto:\n\n" + e.Exception.Message);
        e.Handled = true;
    }

    private static void ShowError(string message) =>
        MessageBox.Show(
            message + "\n\nSi vuelve a pasar, abre un issue en GitHub con lo que estabas haciendo.",
            "Tai",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
}
