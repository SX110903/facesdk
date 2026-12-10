namespace Tai.Updates;

/// <summary>
/// Lo que el actualizador necesita de Velopack, separado para poder probar la política de
/// esperas y reintentos sin red ni instalación.
/// </summary>
internal interface IUpdateEngine
{
    bool IsInstalled { get; }

    /// <summary>Versión descargada en un uso anterior que aún no se ha aplicado, o null.</summary>
    string? PendingVersion { get; }

    /// <summary>La versión disponible más nueva que la instalada, o null si no hay.</summary>
    Task<string?> CheckAsync();

    /// <summary>Descarga la versión que devolvió <see cref="CheckAsync"/> y la deja lista para aplicar.</summary>
    Task DownloadAsync(CancellationToken cancellationToken);

    /// <summary>Pide al actualizador que aplique lo descargado cuando este proceso termine.</summary>
    void ApplyOnExit();
}
