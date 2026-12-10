using Tai.App.Settings;
using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.App.Tests;

public class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "Tai.App.Tests", Guid.NewGuid().ToString("N"));

    public SettingsStoreTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Saves_and_loads_the_same_settings()
    {
        var store = new SettingsStore(Path.Combine(_directory, "ajustes.json"));
        var settings = new UserSettings(new RoleTemplate("CaraMatch", "nacional"), "Ana Ruiz [1234]", "Luis Vega", "Fiscalía");

        Assert.True(store.Save(settings));

        Assert.Equal(settings, new SettingsStore(store.FilePath).Load());
    }

    [Fact]
    public void Writes_the_same_keys_as_version_1_1()
    {
        var store = new SettingsStore(Path.Combine(_directory, "ajustes.json"));

        store.Save(new UserSettings(new RoleTemplate("CaraMatch", "nacional"), "Ana Ruiz [1234]", "Luis Vega", "Fiscalía"));

        var json = File.ReadAllText(store.FilePath);
        Assert.Contains("\"programa\": \"CaraMatch\"", json, StringComparison.Ordinal);
        Assert.Contains("\"ambito\": \"nacional\"", json, StringComparison.Ordinal);
        Assert.Contains("\"agente\": \"Ana Ruiz [1234]\"", json, StringComparison.Ordinal);
        Assert.Contains("\"solicitante\": \"Luis Vega\"", json, StringComparison.Ordinal);
        Assert.Contains("\"departamentoSolicitante\": \"Fiscalía\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Reads_a_file_written_by_version_1_1()
    {
        var path = Path.Combine(_directory, "ajustes.json");
        File.WriteAllText(path, """
            {
              "programa": "FaceSDK",
              "ambito": "estatal",
              "agente": "Ana Ruiz [1234]",
              "solicitante": "",
              "departamentoSolicitante": "Fiscalía"
            }
            """);

        var settings = new SettingsStore(path).Load();

        Assert.Equal(RoleTemplate.Default, settings.Template);
        Assert.Equal("Ana Ruiz [1234]", settings.Agent);
        Assert.Equal("", settings.Requester);
        Assert.Equal("Fiscalía", settings.RequesterDepartment);
    }

    [Fact]
    public void A_missing_file_gives_the_defaults()
    {
        var settings = new SettingsStore(Path.Combine(_directory, "no-existe.json")).Load();

        Assert.Equal(UserSettings.Default, settings);
        Assert.Equal(RoleTemplate.Default, settings.Template);
        Assert.Equal(TiReport.RequesterDepartment, settings.RequesterDepartment);
    }

    [Fact]
    public void A_broken_file_gives_the_defaults()
    {
        var path = Path.Combine(_directory, "ajustes.json");
        File.WriteAllText(path, "{ \"programa\": ");

        Assert.Equal(UserSettings.Default, new SettingsStore(path).Load());
    }

    [Fact]
    public void Missing_keys_fall_back_to_the_defaults()
    {
        var path = Path.Combine(_directory, "ajustes.json");
        File.WriteAllText(path, "{ \"agente\": \"  Ana Ruiz [1234]  \" }");

        var settings = new SettingsStore(path).Load();

        Assert.Equal("Ana Ruiz [1234]", settings.Agent);
        Assert.Equal(RoleTemplate.Default, settings.Template);
        Assert.Equal(TiReport.RequesterDepartment, settings.RequesterDepartment);
    }

    [Fact]
    public void An_oversized_file_is_ignored()
    {
        var path = Path.Combine(_directory, "ajustes.json");
        File.WriteAllText(path, "{ \"agente\": \"" + new string('a', 20_000) + "\" }");

        Assert.Equal(UserSettings.Default, new SettingsStore(path).Load());
    }

    [Fact]
    public void Says_when_it_cannot_write()
    {
        var blocking = Path.Combine(_directory, "archivo");
        File.WriteAllText(blocking, "");

        var saved = new SettingsStore(Path.Combine(blocking, "ajustes.json")).Save(UserSettings.Default);

        Assert.False(saved);
    }

    [Fact]
    public void The_session_keeps_the_last_value_even_if_saving_fails()
    {
        var blocking = Path.Combine(_directory, "archivo");
        File.WriteAllText(blocking, "");
        var session = new SettingsSession(new SettingsStore(Path.Combine(blocking, "ajustes.json")));

        var saved = session.Update(current => current with { Agent = "Ana Ruiz [1234]" });

        Assert.False(saved);
        Assert.Equal("Ana Ruiz [1234]", session.Current.Agent);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
        GC.SuppressFinalize(this);
    }
}
