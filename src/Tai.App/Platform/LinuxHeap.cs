using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Tai.App.Platform;

/// <summary>
/// La memoria nativa del proceso en Linux. Las imágenes de Skia son bloques de varios megas que
/// se piden y se sueltan en cada lectura y en cada documento. La libc de GNU, al ver soltar
/// bloques grandes, sube sola el tamaño a partir del cual los pide al sistema y empieza a
/// guardárselos: después de leer unas capturas y sacar un informe, Tai ocupaba 55 MB de más.
/// </summary>
[SupportedOSPlatform("linux")]
internal static class LinuxHeap
{
    // M_MMAP_THRESHOLD de malloc.h.
    private const int MmapThreshold = -3;

    // Una imagen de 512 x 512 píxeles. Lo que no llega se sigue sirviendo del montón, que es más rápido.
    private const int LargeBlock = 1024 * 1024;

    /// <summary>
    /// Desde ahora, cada bloque grande se pide al sistema y se le devuelve en cuanto se suelta.
    /// Fijar el umbral es lo que desactiva el ajuste automático.
    /// </summary>
    public static void ReturnLargeBlocksToSystem()
    {
        try
        {
            _ = SetOption(MmapThreshold, LargeBlock);
        }
        catch (EntryPointNotFoundException)
        {
            // Otra libc, como musl: no tiene este ajuste ni se guarda los bloques.
        }
    }

    // DllImport en vez de LibraryImport: evita habilitar código inseguro en todo el proyecto por una llamada.
    [DllImport("libc", EntryPoint = "mallopt")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int SetOption(int option, int value);
}
