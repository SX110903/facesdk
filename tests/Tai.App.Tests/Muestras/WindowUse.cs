using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Tai.App.Tests.Muestras;

/// <summary>Para usar una ventana en un test como quien la tiene delante: buscar un botón y pulsarlo.</summary>
internal static class WindowUse
{
    /// <summary>La ventana de ese tipo que se ha abierto sobre otra, ya dibujada.</summary>
    public static T Opened<T>(this Window owner, Func<T, bool>? which = null)
        where T : Window
    {
        Dispatcher.UIThread.RunJobs();
        return owner.OwnedWindows.OfType<T>().Single(which ?? (_ => true));
    }

    public static Button ButtonSaying(this Control view, string text)
    {
        Dispatcher.UIThread.RunJobs();
        return view.GetVisualDescendants().OfType<Button>().Single(button => button.Says(text));
    }

    // Por donde pulsan los lectores de pantalla: hace lo mismo que un clic y falla si el botón está apagado.
    public static void Press(this Button button) =>
        ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();

    private static bool Says(this Button button, string text) =>
        button.Content as string == text
        || button.GetVisualDescendants().OfType<TextBlock>().Any(label => label.Text == text);
}
