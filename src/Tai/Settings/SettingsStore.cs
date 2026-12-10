using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Tai.Core.Roles;

namespace Tai.Settings;

/// <summary>
/// Guarda la plantilla en %AppData%\Tai\ajustes.json. Si el archivo falta o está roto se usan
/// los valores de siempre: un ajuste estropeado nunca debe impedir abrir la app.
/// </summary>
internal sealed class SettingsStore(string path)
{
    private const int MaxFileBytes = 16 * 1024;

    public static SettingsStore ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tai", "ajustes.json"));

    public RoleTemplate Load()
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                return RoleTemplate.Default;
            }

            using var stream = file.OpenRead();
            var stored = (StoredSettings?)Serializer().ReadObject(stream);
            return stored is null ? RoleTemplate.Default : new RoleTemplate(stored.Program ?? "", stored.Scope ?? "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SerializationException)
        {
            return RoleTemplate.Default;
        }
    }

    /// <summary>Devuelve false si no se pudo escribir; la app sigue funcionando igual.</summary>
    public bool Save(RoleTemplate template)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = File.Create(path);
            Serializer().WriteObject(stream, new StoredSettings { Program = template.Program, Scope = template.Scope });
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static DataContractJsonSerializer Serializer() => new(typeof(StoredSettings));

    [DataContract]
    private sealed class StoredSettings
    {
        [DataMember(Name = "programa")]
        public string? Program { get; set; }

        [DataMember(Name = "ambito")]
        public string? Scope { get; set; }
    }
}
