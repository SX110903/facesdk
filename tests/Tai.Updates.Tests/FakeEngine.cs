namespace Tai.Updates.Tests;

/// <summary>Un Velopack de mentira: dice lo que hay y apunta lo que se le pide.</summary>
internal sealed class FakeEngine : IUpdateEngine
{
    public bool IsInstalled { get; init; } = true;

    public string? PendingVersion { get; init; }

    public string? Available { get; init; }

    public Exception? CheckError { get; init; }

    /// <summary>Si es true, la comprobación no termina nunca.</summary>
    public bool CheckHangs { get; init; }

    public int DownloadFailures { get; set; }

    public int Checks { get; private set; }

    public int Downloads { get; private set; }

    public bool Applied { get; private set; }

    public async Task<string?> CheckAsync()
    {
        Checks++;
        if (CheckHangs)
        {
            await Task.Delay(Timeout.Infinite, TestContext.Current.CancellationToken);
        }

        return CheckError is null ? Available : throw CheckError;
    }

    public Task DownloadAsync(CancellationToken cancellationToken)
    {
        Downloads++;
        if (DownloadFailures > 0)
        {
            DownloadFailures--;
            throw new IOException("Se cortó la descarga.");
        }

        return Task.CompletedTask;
    }

    public void ApplyOnExit() => Applied = true;
}
