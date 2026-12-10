namespace Tai.Updates;

/// <summary>
/// Cuánto espera el actualizador en cada paso. Se comprueba una sola vez por arranque: una
/// comprobación fallida no se repite, para no insistir cuando no hay red. La descarga sí se
/// reintenta, porque un corte a medias es lo más normal en una conexión floja.
/// </summary>
public sealed record UpdateSchedule(
    TimeSpan StartDelay,
    TimeSpan CheckTimeout,
    TimeSpan DownloadTimeout,
    IReadOnlyList<TimeSpan> RetryDelays)
{
    // Al arrancar, la app está cargando el OCR; la red puede esperar a que la ventana responda.
    public static UpdateSchedule Default { get; } = new(
        StartDelay: TimeSpan.FromSeconds(15),
        CheckTimeout: TimeSpan.FromSeconds(30),
        DownloadTimeout: TimeSpan.FromMinutes(10),
        RetryDelays: [TimeSpan.FromMinutes(1)]);
}
