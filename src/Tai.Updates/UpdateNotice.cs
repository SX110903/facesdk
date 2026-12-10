namespace Tai.Updates;

/// <summary>El aviso que ve el usuario cuando hay una versión descargada.</summary>
public static class UpdateNotice
{
    public static string ReadyOnExit(string version) => $"Tai se actualizará a la {Short(version)} al cerrar.";

    // En el aviso se habla de "la 2.1", como en el changelog; el parche solo cuando no es cero.
    internal static string Short(string version)
    {
        var parts = version.Split('.');
        return parts.Length == 3 && parts[2] == "0" ? $"{parts[0]}.{parts[1]}" : version;
    }
}
