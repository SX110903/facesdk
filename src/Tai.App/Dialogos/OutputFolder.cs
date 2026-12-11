namespace Tai.App.Dialogos;

/// <summary>La carpeta elegida para guardar: su nombre, para contarlo, y cómo crear un archivo dentro.</summary>
internal sealed record OutputFolder(string Name, Func<string, Task<Stream>> Create);
