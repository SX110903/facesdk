using Tai.Core.Fichas;

namespace Tai.Core.Roles;

public sealed class RoleLine(string command, string text, IReadOnlyList<FichaField> missing)
{
    /// <summary>"/me" o "/do".</summary>
    public string Command { get; } = command;

    public string Text { get; } = text;

    /// <summary>Campos que la línea necesita y están vacíos. Salen como [campo] en el texto.</summary>
    public IReadOnlyList<FichaField> Missing { get; } = missing;

    public bool IsReady => Missing.Count == 0;

    public string ChatMessage => $"{Command} {Text}";

    public override string ToString() => ChatMessage;
}
