using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tai.Core.Informes;
using Tai.Core.Roles;

namespace Tai.App.Settings;

/// <summary>
/// Guarda los ajustes en la carpeta de datos del usuario (%AppData%\Tai o ~/.config/Tai),
/// con las mismas claves que la versión 1.1 para heredarlos. Si el archivo falta o está roto
/// se usan los valores de siempre: un ajuste estropeado nunca debe impedir abrir la app.
/// </summary>
internal sealed class SettingsStore(string path)
{
    private const int MaxFileBytes = 16 * 1024;

    // Sin escapar los acentos: el archivo lo puede abrir el usuario y debe leerse como la versión 1.1.
    private static readonly SettingsJson Json = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    public static SettingsStore ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tai", "ajustes.json"));

    public string FilePath { get; } = path;

    public UserSettings Load()
    {
        try
        {
            var file = new FileInfo(FilePath);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                return UserSettings.Default;
            }

            using var stream = file.OpenRead();
            var stored = JsonSerializer.Deserialize(stream, Json.StoredSettings);
            return stored is null
                ? UserSettings.Default
                : new UserSettings(
                    new RoleTemplate(stored.Program ?? "", stored.Scope ?? ""),
                    ChatText.Clean(stored.Agent),
                    ChatText.Clean(stored.Requester),
                    Or(ChatText.Clean(stored.RequesterDepartment), TiReport.RequesterDepartment),
                    ChatText.Clean(stored.Prosecutor),
                    Or(ChatText.Clean(stored.Court), WarrantRequest.Court),
                    Or(ChatText.Clean(stored.SignPlace), WarrantRequest.SignPlace));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return UserSettings.Default;
        }
    }

    /// <summary>Devuelve false si no se pudo escribir; la app sigue funcionando igual.</summary>
    public bool Save(UserSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            using var stream = File.Create(FilePath);
            JsonSerializer.Serialize(stream, new StoredSettings
            {
                Program = settings.Template.Program,
                Scope = settings.Template.Scope,
                Agent = settings.Agent,
                Requester = settings.Requester,
                RequesterDepartment = settings.RequesterDepartment,
                Prosecutor = settings.Prosecutor,
                Court = settings.Court,
                SignPlace = settings.SignPlace,
            }, Json.StoredSettings);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Or(string value, string fallback) => value.Length > 0 ? value : fallback;
}

internal sealed class StoredSettings
{
    [JsonPropertyName("programa")]
    public string? Program { get; set; }

    [JsonPropertyName("ambito")]
    public string? Scope { get; set; }

    [JsonPropertyName("agente")]
    public string? Agent { get; set; }

    [JsonPropertyName("solicitante")]
    public string? Requester { get; set; }

    [JsonPropertyName("departamentoSolicitante")]
    public string? RequesterDepartment { get; set; }

    [JsonPropertyName("fiscal")]
    public string? Prosecutor { get; set; }

    [JsonPropertyName("tribunal")]
    public string? Court { get; set; }

    [JsonPropertyName("lugarFirma")]
    public string? SignPlace { get; set; }
}

[JsonSerializable(typeof(StoredSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
