using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

public sealed class ScheduleRowsTests
{
    // One letter per body row: H = heading text, _ = blank text row, G = group title, D = element data, E = empty data.
    private static (int, int) Split(bool showHeaders, string rows) =>
        ScheduleRows.Split(showHeaders, rows.Length, r => rows[r] is 'H' or '_' or 'G', r => rows[r] is '_' or 'E');

    [Theory]
    [InlineData("H_DDD", 1, 2)]
    [InlineData("HHH_DD", 3, 4)] // grouped column headings
    [InlineData("H_GDD_GD", 1, 2)] // group titles and blank lines between groups stay in the body
    [InlineData("H_", 1, 2)] // no elements
    public void Finds_headings_closed_by_the_blank_row(string rows, int headings, int firstData) =>
        Assert.Equal((headings, firstData), Split(true, rows));

    [Theory]
    [InlineData("HDDD")] // no blank row under the headings
    [InlineData("HGD_GD")] // a later blank line must not turn the first group into headings
    [InlineData("_DD")]
    [InlineData("")]
    public void Drops_nothing_when_unsure(string rows) => Assert.Equal((0, 0), Split(true, rows));

    [Fact]
    public void Drops_only_the_blank_row_when_headings_are_hidden()
    {
        Assert.Equal((0, 1), Split(false, "_DD"));
        Assert.Equal((0, 0), Split(false, "DD"));
        Assert.Equal((0, 0), Split(false, "EDD")); // an element row with no values is data
    }
}
