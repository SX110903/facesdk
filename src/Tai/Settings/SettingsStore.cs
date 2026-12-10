using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.Settings;

/// <summary>Lo que Tai recuerda entre usos: la plantilla del rol y quién firma los informes.</summary>
internal sealed record UserSettings(RoleTemplate Template, string Agent, string Requester, string RequesterDepartment)
{
    public static UserSettings Default { get; } = new(RoleTemplate.Default, "", "", TiReport.RequesterDepartment);
}

/// <summary>
/// Guarda los ajustes en %AppData%\Tai\ajustes.json. Si el archivo falta o está roto se usan
/// los valores de siempre: un ajuste estropeado nunca debe impedir abrir la app.
/// </summary>
internal sealed class SettingsStore(string path)
{
    private const int MaxFileBytes = 16 * 1024;

    public static SettingsStore ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tai", "ajustes.json"));

    public UserSettings Load()
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                return UserSettings.Default;
            }

            using var stream = file.OpenRead();
            var stored = (StoredSettings?)Serializer().ReadObject(stream);
            return stored is null
                ? UserSettings.Default
                : new UserSettings(
                    new RoleTemplate(stored.Program ?? "", stored.Scope ?? ""),
                    ChatText.Clean(stored.Agent),
                    ChatText.Clean(stored.Requester),
                    Or(ChatText.Clean(stored.RequesterDepartment), TiReport.RequesterDepartment));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SerializationException)
        {
            return UserSettings.Default;
        }
    }

    /// <summary>Devuelve false si no se pudo escribir; la app sigue funcionando igual.</summary>
    public bool Save(UserSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = File.Create(path);
            Serializer().WriteObject(stream, new StoredSettings
            {
                Program = settings.Template.Program,
                Scope = settings.Template.Scope,
                Agent = settings.Agent,
                Requester = settings.Requester,
                RequesterDepartment = settings.RequesterDepartment,
            });
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static DataContractJsonSerializer Serializer() => new(typeof(StoredSettings));

    private static string Or(string value, string fallback) => value.Length > 0 ? value : fallback;

    [DataContract]
    private sealed class StoredSettings
    {
        [DataMember(Name = "programa")]
        public string? Program { get; set; }

        [DataMember(Name = "ambito")]
        public string? Scope { get; set; }

        [DataMember(Name = "agente")]
        public string? Agent { get; set; }

        [DataMember(Name = "solicitante")]
        public string? Requester { get; set; }

        [DataMember(Name = "departamentoSolicitante")]
        public string? RequesterDepartment { get; set; }
    }
}
