using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

public sealed class DrawingUnitsTests
{
    [Theory]
    [InlineData("Millimeters", null, 1)]
    [InlineData("Centimeters", null, 10)]
    [InlineData("Meters", null, 1000)]
    [InlineData("Inches", null, 25.4)]
    [InlineData("Feet", null, 304.8)]
    [InlineData("Undefined", "mm", 1)]
    [InlineData("Undefined", "m", 1000)]
    [InlineData("Meters", "m", 1000)]
    public void The_scale_comes_from_the_drawing_or_from_the_caller_when_it_has_none(string insunits, string? asked, double expected) =>
        Assert.Equal(expected, DrawingUnits.MmPerUnit(insunits, asked));

    [Theory]
    [InlineData("Undefined", null)]
    [InlineData("Undefined", "yards")]
    [InlineData("Millimeters", "m")]
    [InlineData("Parsecs", null)]
    public void Missing_unknown_or_contradicting_units_are_refused(string insunits, string? asked) =>
        Assert.Throws<BridgeException>(() => DrawingUnits.MmPerUnit(insunits, asked));
}
