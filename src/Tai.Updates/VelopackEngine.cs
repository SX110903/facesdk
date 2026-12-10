using Velopack;
using Velopack.Sources;

namespace Tai.Updates;

internal sealed class VelopackEngine(IUpdateSource source) : IUpdateEngine
{
    private readonly UpdateManager _manager = new(source);
    private UpdateInfo? _update;
    private VelopackAsset? _ready;

    public bool IsInstalled => _manager.IsInstalled;

    public string? PendingVersion
    {
        get
        {
            _ready = _manager.UpdatePendingRestart;
            return _ready?.Version.ToString();
        }
    }

    public async Task<string?> CheckAsync()
    {
        _update = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
        return _update?.TargetFullRelease.Version.ToString();
    }

    public async Task DownloadAsync(CancellationToken cancellationToken)
    {
        var update = _update ?? throw new InvalidOperationException("Primero hay que comprobar si hay actualización.");
        await _manager.DownloadUpdatesAsync(update, null, cancellationToken).ConfigureAwait(false);
        _ready = update.TargetFullRelease;
    }

    // En silencio y sin reabrir Tai: el usuario lo cerró y la siguiente vez que lo abra ya será la nueva.
    public void ApplyOnExit() => _manager.WaitExitThenApplyUpdates(_ready, silent: true, restart: false);
}
