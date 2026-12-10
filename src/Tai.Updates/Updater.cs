using Velopack.Sources;

namespace Tai.Updates;

/// <summary>
/// Busca una versión nueva en segundo plano, la descarga en silencio y la deja para aplicarla al
/// cerrar. Nunca falla hacia fuera: sin red, sin instalar o con una release rota, Tai sigue como
/// si no hubiera actualización. Esta es la única conexión de red de Tai.
/// </summary>
public sealed class Updater
{
    private readonly IUpdateEngine _engine;
    private readonly UpdateSchedule _schedule;
    private volatile bool _downloaded;

    internal Updater(IUpdateEngine engine, UpdateSchedule schedule)
    {
        _engine = engine;
        _schedule = schedule;
    }

    /// <summary>Lee las releases públicas de un repositorio de GitHub.</summary>
    public static Updater ForRepository(Uri repository, UpdateSchedule? schedule = null) =>
        new(new VelopackEngine(new GithubSource(repository.ToString(), null, prerelease: false)), schedule ?? UpdateSchedule.Default);

    /// <summary>Lee una carpeta con la salida de <c>vpk pack</c>. Sirve para probar una release antes de publicarla.</summary>
    public static Updater ForFolder(string path, UpdateSchedule? schedule = null) =>
        new(new VelopackEngine(new SimpleFileSource(new DirectoryInfo(path))), schedule ?? UpdateSchedule.Default);

    /// <summary>
    /// Comprueba y descarga. Si al final hay una versión lista, llama a <paramref name="notify"/>
    /// con el aviso para el usuario, desde un hilo cualquiera: la app decide cómo mostrarlo.
    /// </summary>
    public async Task RunAsync(Action<string> notify, CancellationToken cancellationToken = default)
    {
        if (!_engine.IsInstalled)
        {
            return;
        }

        if (_engine.PendingVersion is { } pending)
        {
            _downloaded = true;
            notify(UpdateNotice.ReadyOnExit(pending));
            return;
        }

        try
        {
            await Task.Delay(_schedule.StartDelay, cancellationToken).ConfigureAwait(false);
            var version = await CheckAsync(cancellationToken).ConfigureAwait(false);
            if (version is null || !await DownloadAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            _downloaded = true;
            notify(UpdateNotice.ReadyOnExit(version));
        }
        catch (OperationCanceledException)
        {
            // La app se está cerrando; lo que quede a medias se retoma en el siguiente arranque.
        }
    }

    /// <summary>Al cerrar la app. Si hay una versión descargada, se instala cuando el proceso termine.</summary>
    public void ApplyOnExit()
    {
        if (_downloaded)
        {
            _engine.ApplyOnExit();
        }
    }

    // Velopack no admite cancelar la comprobación; pasado el plazo se deja correr y se ignora.
    private async Task<string?> CheckAsync(CancellationToken cancellationToken)
    {
        var check = _engine.CheckAsync();
        try
        {
            return await check.WaitAsync(_schedule.CheckTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _ = check.ContinueWith(static t => t.Exception, TaskScheduler.Default);
            return null;
        }
    }

    private async Task<bool> DownloadAsync(CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(_schedule.DownloadTimeout);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _engine.DownloadAsync(budget.Token).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                if (attempt >= _schedule.RetryDelays.Count)
                {
                    return false;
                }

                await Task.Delay(_schedule.RetryDelays[attempt], budget.Token).ConfigureAwait(false);
            }
        }
    }
}
