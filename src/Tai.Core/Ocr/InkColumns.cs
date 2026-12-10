namespace Tai.Core.Ocr;

/// <summary>Grupos de filas o columnas con trazo en un recorte de imagen.</summary>
public static class InkColumns
{
    /// <summary>
    /// El grupo que contiene <paramref name="center"/>, saltando huecos de hasta
    /// <paramref name="maxGap"/>. Sirve para quedarse con la foto y no con la franja de arriba,
    /// separada de ella por más fondo. Null si el centro no tiene trazo.
    /// </summary>
    public static (int Start, int End)? GroupAround(IReadOnlyList<bool> hasInk, int center, int maxGap)
    {
        if (center < 0 || center >= hasInk.Count || !hasInk[center])
        {
            return null;
        }

        return (Extend(hasInk, center, -1, maxGap), Extend(hasInk, center, 1, maxGap));
    }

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

    private static int Extend(IReadOnlyList<bool> hasInk, int from, int step, int maxGap)
    {
        var last = from;
        var gap = 0;
        for (var i = from + step; i >= 0 && i < hasInk.Count && gap <= maxGap; i += step)
        {
            if (hasInk[i])
            {
                last = i;
                gap = 0;
            }
            else
            {
                gap++;
            }
        }

        return last;
    }
}
