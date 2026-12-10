using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;

namespace Tai.App.Platform;

/// <summary>Avisa cuando cambia el portapapeles de Windows, para recoger el recorte sin pulsar Ctrl+V.</summary>
[SupportedOSPlatform("windows")]
internal sealed class ClipboardWatcher : IDisposable
{
    private const uint WmClipboardUpdate = 0x031D;

    private readonly Window _window;
    private readonly Win32Properties.CustomWndProcHookCallback _hook;
    private readonly IntPtr _handle;
    private readonly bool _listening;

    public ClipboardWatcher(Window window)
    {
        _window = window;
        _hook = OnMessage;
        _handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        Win32Properties.AddWndProcHookCallback(window, _hook);
        _listening = _handle != IntPtr.Zero && AddClipboardFormatListener(_handle);
    }

    public event EventHandler? Changed;

    public void Dispose()
    {
        if (_listening)
        {
            RemoveClipboardFormatListener(_handle);
        }

        Win32Properties.RemoveWndProcHookCallback(_window, _hook);
    }

    private IntPtr OnMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmClipboardUpdate)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    // DllImport en vez de LibraryImport: evita habilitar código inseguro en todo el proyecto por dos llamadas.
    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
}
