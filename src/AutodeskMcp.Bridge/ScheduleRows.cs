using System;

namespace AutodeskMcp.Bridge;

/// <summary>
/// Revit puts a schedule's column headings, and by default a blank row under them, at the top of the body section.
/// This finds where they end.
/// </summary>
public static class ScheduleRows
{
    /// <param name="showHeaders">Whether the schedule shows column headings.</param>
    /// <param name="rows">Number of rows in the body section.</param>
    /// <param name="isText">True when every cell of the row is plain text, not an element's value.</param>
    /// <param name="isBlank">True when every cell of the row is empty.</param>
    /// <returns>
    /// How many leading rows are column headings, and the index of the first data row. Both are 0 when the layout
    /// cannot be told apart from data, so that no row is ever dropped on a guess.
    /// </returns>
    public static (int Headings, int FirstData) Split(bool showHeaders, int rows, Func<int, bool> isText, Func<int, bool> isBlank)
    {
        if (!showHeaders)
            return rows > 0 && isText(0) && isBlank(0) ? (0, 1) : (0, 0);

        // Heading rows are text; the blank row under them closes the block. Without it (the "blank row before data"
        // appearance option is off) group titles look like headings.
        for (int r = 0; r < rows && isText(r); r++)
            if (isBlank(r)) return r == 0 ? (0, 0) : (r, r + 1);
        return (0, 0);
    }
}
