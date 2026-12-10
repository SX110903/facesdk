using System.Globalization;
using System.Text;

namespace Tai.Core.Roles;

/// <summary>
/// Limpia lo que acaba en el chat del juego. Un salto de línea dentro de un campo haría que
/// al pegar se enviasen dos mensajes, y el segundo podría ser otro comando.
/// </summary>
public static class ChatText
{
    public const int MaxFieldLength = 60;

    public static string Clean(string? text, int maxLength = MaxFieldLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var clean = new StringBuilder(text!.Length);
        var pendingSpace = false;

        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = clean.Length > 0;
                continue;
            }

            if (char.GetUnicodeCategory(c) == UnicodeCategory.Format)
            {
                continue;
            }

            if (pendingSpace)
            {
                clean.Append(' ');
                pendingSpace = false;
            }

            clean.Append(c);
        }

        var result = clean.ToString().TrimStart('/', ' ').TrimEnd();
        return result.Length <= maxLength ? result : Cut(result, maxLength);
    }

    // Sin partir un emoji ni otro carácter que ocupe dos posiciones.
    private static string Cut(string text, int maxLength)
    {
        var length = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return text.Substring(0, length).TrimEnd();
    }
}
