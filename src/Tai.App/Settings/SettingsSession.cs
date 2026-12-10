namespace Tai.App.Settings;

/// <summary>Los ajustes en uso, compartidos por la ventana y el informe, y guardados en cada cambio.</summary>
internal sealed class SettingsSession(SettingsStore store)
{
    public UserSettings Current { get; private set; } = store.Load();

    /// <summary>Devuelve false si no se pudo guardar; el cambio sigue valiendo hasta cerrar Tai.</summary>
    public bool Update(Func<UserSettings, UserSettings> change)
    {
        Current = change(Current);
        return store.Save(Current);
    }
}
