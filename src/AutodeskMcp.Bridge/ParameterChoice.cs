using System.Collections.Generic;

namespace AutodeskMcp.Bridge;

/// <summary>Revit lets one element carry several parameters with the same name.</summary>
public static class ParameterChoice
{
    /// <param name="readOnly">One entry per parameter of that name.</param>
    /// <returns>The only writable one; the first when none is writable (the caller reports that); -1 when several are.</returns>
    public static int Pick(IReadOnlyList<bool> readOnly)
    {
        int writable = -1;
        for (int i = 0; i < readOnly.Count; i++)
        {
            if (readOnly[i]) continue;
            if (writable >= 0) return -1;
            writable = i;
        }
        return writable >= 0 ? writable : 0;
    }
}
