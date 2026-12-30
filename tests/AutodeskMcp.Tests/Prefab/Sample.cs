using AutodeskMcp.Bridge.Prefab;

namespace AutodeskMcp.Tests.Prefab;

/// <summary>
/// An invented cabin, 6000 x 2500 mm outside with 100 mm walls and 1000 mm panels. Its wall lines run along the
/// middle of the wall and stop at two windows and one door.
/// </summary>
internal static class Sample
{
    public static readonly Pt[] Outline = { new(0, 0), new(6000, 0), new(6000, 2500), new(0, 2500) };

    public static readonly Segment[] WallLines =
    {
        // bottom, window from 2100 to 3100
        new(new(50, 50), new(2100, 50)), new(new(3100, 50), new(5950, 50)),
        // right, no opening
        new(new(5950, 50), new(5950, 2450)),
        // top, window from 1100 to 2100
        new(new(5950, 2450), new(2100, 2450)), new(new(1100, 2450), new(50, 2450)),
        // left, door from 800 to 1700
        new(new(50, 2450), new(50, 1700)), new(new(50, 800), new(50, 50)),
    };

    public static readonly Box[] Doors = { new(-900, 800, 0, 1700) };

    public static PanelSystem System(LeftoverRule leftover = LeftoverRule.NarrowPanel) => new()
    {
        Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, Leftover = leftover,
    };

    public static PanelPlan Plan(LeftoverRule leftover = LeftoverRule.NarrowPanel) =>
        PanelPlan.Create(WallLayout.Create(Outline, WallLines, Doors, 100), System(leftover));
}
