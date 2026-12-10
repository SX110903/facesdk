namespace Tai.Core.Ocr;

/// <summary>Grupos de columnas con trazo en un recorte de imagen.</summary>
public static class InkColumns
{
    /// <summary>
    /// El grupo de columnas con trazo más a la derecha. Dos columnas pertenecen al mismo grupo
    /// si las separan como mucho <paramref name="maxGap"/> columnas vacías, como las cifras de
    /// un número. Null si no hay trazo.
    /// </summary>
    public static (int Start, int End)? LastGroup(IReadOnlyList<bool> hasInk, int maxGap)
    {
        var end = hasInk.Count - 1;
        while (end >= 0 && !hasInk[end])
        {
            end--;
        }

        if (end < 0)
        {
            return null;
        }

        var start = end;
        var gap = 0;
        for (var column = end - 1; column >= 0 && gap <= maxGap; column--)
        {
            if (hasInk[column])
            {
                start = column;
                gap = 0;
            }
            else
            {
                gap++;
            }
        }

        return (start, end);
    }
}
