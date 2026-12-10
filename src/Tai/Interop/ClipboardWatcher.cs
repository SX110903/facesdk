using System.Windows;
using System.Windows.Interop;

namespace Tai.Interop;

/// <summary>Avisa cuando cambia el portapapeles, para recoger el recorte sin pulsar Ctrl+V.</summary>
internal sealed class ClipboardWatcher : IDisposable
{
    private readonly HwndSource _source;
    private readonly bool _listening;

    public ClipboardWatcher(Window window)
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
        _source.AddHook(OnMessage);
        _listening = NativeMethods.AddClipboardFormatListener(_source.Handle);
    }

    public event EventHandler? Changed;

    public void Dispose()
    {
        if (_listening)
        {
            NativeMethods.RemoveClipboardFormatListener(_source.Handle);
        }

        _source.RemoveHook(OnMessage);
    }

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == NativeMethods.WmClipboardUpdate)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }
}
