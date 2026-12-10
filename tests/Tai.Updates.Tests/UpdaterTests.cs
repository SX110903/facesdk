namespace Tai.Updates.Tests;

public class UpdaterTests
{
    private static readonly UpdateSchedule Quick = new(
        StartDelay: TimeSpan.Zero,
        CheckTimeout: TimeSpan.FromMilliseconds(200),
        DownloadTimeout: TimeSpan.FromSeconds(5),
        RetryDelays: [TimeSpan.Zero]);

    [Fact]
    public async Task Does_nothing_when_Tai_was_not_installed_with_the_installer()
    {
        var engine = new FakeEngine { IsInstalled = false, Available = "2.1.0" };
        var notices = await RunAsync(engine);

        Assert.Equal(0, engine.Checks);
        Assert.Empty(notices);
    }

    [Fact]
    public async Task Downloads_the_new_version_and_tells_the_user_it_will_be_applied_on_exit()
    {
        var engine = new FakeEngine { Available = "2.1.0" };
        var notices = await RunAsync(engine);

        Assert.Equal(1, engine.Downloads);
        Assert.Equal(["Tai se actualizará a la 2.1 al cerrar."], notices);
    }

    [Fact]
    public async Task Stays_quiet_when_there_is_nothing_new()
    {
        var engine = new FakeEngine();
        var notices = await RunAsync(engine);

        Assert.Equal(1, engine.Checks);
        Assert.Equal(0, engine.Downloads);
        Assert.Empty(notices);
    }

    [Fact]
    public async Task Stays_quiet_when_there_is_no_network()
    {
        var engine = new FakeEngine { CheckError = new HttpRequestException("Sin red.") };
        var notices = await RunAsync(engine);

        Assert.Empty(notices);
        Assert.Equal(0, engine.Downloads);
    }

    [Fact]
    public async Task Gives_up_when_the_check_takes_too_long()
    {
        var engine = new FakeEngine { CheckHangs = true, Available = "2.1.0" };
        var notices = await RunAsync(engine);

        Assert.Empty(notices);
        Assert.Equal(0, engine.Downloads);
    }

    [Fact]
    public async Task Retries_a_broken_download_once()
    {
        var engine = new FakeEngine { Available = "2.0.1", DownloadFailures = 1 };
        var notices = await RunAsync(engine);

        Assert.Equal(2, engine.Downloads);
        Assert.Equal(["Tai se actualizará a la 2.0.1 al cerrar."], notices);
    }

    [Fact]
    public async Task Gives_up_after_the_retries_and_keeps_quiet()
    {
        var engine = new FakeEngine { Available = "2.0.1", DownloadFailures = 5 };
        var notices = await RunAsync(engine);

        Assert.Equal(2, engine.Downloads);
        Assert.Empty(notices);
    }

    [Fact]
    public async Task Applies_on_exit_only_what_was_downloaded()
    {
        var engine = new FakeEngine { Available = "2.1.0" };
        var updater = new Updater(engine, Quick);

        updater.ApplyOnExit();
        Assert.False(engine.Applied);

        await updater.RunAsync(_ => { }, TestContext.Current.CancellationToken);
        updater.ApplyOnExit();
        Assert.True(engine.Applied);
    }

    [Fact]
    public async Task A_version_downloaded_in_a_previous_run_is_applied_without_touching_the_network()
    {
        var engine = new FakeEngine { PendingVersion = "2.0.1", Available = "2.0.2" };
        var updater = new Updater(engine, Quick);
        var notices = new List<string>();

        await updater.RunAsync(notices.Add, TestContext.Current.CancellationToken);
        updater.ApplyOnExit();

        Assert.Equal(0, engine.Checks);
        Assert.Equal(["Tai se actualizará a la 2.0.1 al cerrar."], notices);
        Assert.True(engine.Applied);
    }

    [Fact]
    public async Task Stops_without_checking_when_the_app_closes_first()
    {
        var engine = new FakeEngine { Available = "2.1.0" };
        var updater = new Updater(engine, Quick with { StartDelay = TimeSpan.FromMinutes(5) });
        using var closing = new CancellationTokenSource();
        closing.Cancel();

        await updater.RunAsync(_ => Assert.Fail("No debería avisar."), closing.Token);

        Assert.Equal(0, engine.Checks);
    }

    private static async Task<List<string>> RunAsync(FakeEngine engine)
    {
        var notices = new List<string>();
        await new Updater(engine, Quick).RunAsync(notices.Add, TestContext.Current.CancellationToken);
        return notices;
    }
}

public class UpdateNoticeTests
{
    [Theory]
    [InlineData("2.1.0", "Tai se actualizará a la 2.1 al cerrar.")]
    [InlineData("2.0.1", "Tai se actualizará a la 2.0.1 al cerrar.")]
    [InlineData("3.0.0", "Tai se actualizará a la 3.0 al cerrar.")]
    [InlineData("2.1.0-beta.1", "Tai se actualizará a la 2.1.0-beta.1 al cerrar.")]
    [InlineData("2.1", "Tai se actualizará a la 2.1 al cerrar.")]
    public void Names_the_version_the_way_the_changelog_does(string version, string expected) =>
        Assert.Equal(expected, UpdateNotice.ReadyOnExit(version));
}

public class UpdateScheduleTests
{
    [Fact]
    public void By_default_the_check_runs_once_and_the_download_is_retried_once()
    {
        var schedule = UpdateSchedule.Default;

        Assert.Single(schedule.RetryDelays);
        Assert.True(schedule.StartDelay >= TimeSpan.FromSeconds(5), "Hay que dejar que la app arranque antes de usar la red.");
        Assert.True(schedule.CheckTimeout <= TimeSpan.FromMinutes(1));
    }
}
