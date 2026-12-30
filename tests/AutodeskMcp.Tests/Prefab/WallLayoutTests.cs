using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

public sealed class WallLayoutTests
{
    [Fact]
    public void Walls_are_named_counter_clockwise_from_the_bottom_one()
    {
        var layout = WallLayout.Create(Sample.Outline, Sample.WallLines, Sample.Doors, 100);
        Assert.Equal(new[] { "A", "B", "C", "D" }, layout.Walls.Select(w => w.Name));
        Assert.Equal(new[] { 6000.0, 2500, 6000, 2500 }, layout.Walls.Select(w => w.Length));
        Assert.Equal((6000.0, 2500.0), layout.Size);
    }

    [Fact]
    public void The_drawing_direction_of_the_outline_does_not_matter()
    {
        var clockwise = Enumerable.Reverse(Sample.Outline).ToArray();
        string Describe(IEnumerable<Pt> outline) => string.Join("|", WallLayout.Create(outline.ToList(), Sample.WallLines, Sample.Doors, 100)
            .Walls.Select(w => $"{w.Name} {w.Start} {w.End} " + string.Join(",", w.Openings.Select(o => $"{o.Kind}{o.From}-{o.To}"))));
        Assert.Equal(Describe(Sample.Outline), Describe(clockwise));
        Assert.Equal(Describe(Sample.Outline), Describe(Sample.Outline.Append(Sample.Outline[0])));
    }

    [Fact]
    public void Gaps_in_the_wall_lines_are_windows_unless_a_door_stands_in_them()
    {
        var walls = WallLayout.Create(Sample.Outline, Sample.WallLines, Sample.Doors, 100).Walls;
        // Measured from the left (or bottom) end of each wall.
        Assert.Equal(new Opening("A1", OpeningKind.Window, 2100, 3100), Assert.Single(walls[0].Openings));
        Assert.Empty(walls[1].Openings);
        Assert.Equal(new Opening("C1", OpeningKind.Window, 1100, 2100), Assert.Single(walls[2].Openings));
        Assert.Equal(new Opening("D1", OpeningKind.Door, 800, 1700), Assert.Single(walls[3].Openings));
    }

    [Fact]
    public void A_door_on_the_next_wall_does_not_turn_a_window_into_a_door()
    {
        var doors = new[] { new Box(-900, 800, 0, 1700), new Box(3100, -900, 4000, 0) };
        var wall = WallLayout.Create(Sample.Outline, Sample.WallLines, doors, 100).Walls[0];
        Assert.Equal(OpeningKind.Window, Assert.Single(wall.Openings).Kind);
    }

    [Fact]
    public void Partition_lines_away_from_the_outside_wall_are_ignored()
    {
        var lines = Sample.WallLines.Append(new(new(100, 1200), new(5900, 1200))).ToArray();
        Assert.Single(WallLayout.Create(Sample.Outline, lines, Sample.Doors, 100).Walls[0].Openings);
    }

    [Fact]
    public void A_wall_without_lines_is_refused_instead_of_becoming_one_large_opening()
    {
        var lines = Sample.WallLines.Where(l => l.A.X != 5950 || l.B.X != 5950).ToArray();
        var error = Assert.Throws<BridgeException>(() => WallLayout.Create(Sample.Outline, lines, Sample.Doors, 100));
        Assert.Contains("wall B", error.Message);
    }

    [Fact]
    public void A_small_gap_is_reported_and_not_treated_as_an_opening()
    {
        var lines = Sample.WallLines.Where(l => l.A.X != 5950 || l.B.X != 5950)
            .Append(new(new(5950, 50), new(5950, 1000))).Append(new(new(5950, 1040), new(5950, 2450))).ToArray();
        var layout = WallLayout.Create(Sample.Outline, lines, Sample.Doors, 100);
        Assert.Empty(layout.Walls[1].Openings);
        Assert.Contains("wall B", Assert.Single(layout.Warnings));
    }

    [Fact]
    public void Outlines_that_are_not_right_angled_are_refused()
    {
        var skewed = new Pt[] { new(0, 0), new(6000, 0), new(7000, 2500), new(0, 2500) };
        Assert.Throws<BridgeException>(() => WallLayout.Create(skewed, Sample.WallLines, Sample.Doors, 100));
        Assert.Throws<BridgeException>(() => WallLayout.Create(new Pt[] { new(0, 0), new(1, 0) }, Sample.WallLines, Sample.Doors, 100));
    }

    [Fact]
    public void A_building_drawn_at_an_angle_far_from_the_origin_gives_the_same_openings()
    {
        double a = 30 * Math.PI / 180;
        Pt Turn(Pt p) => new(500000 + p.X * Math.Cos(a) - p.Y * Math.Sin(a), 900000 + p.X * Math.Sin(a) + p.Y * Math.Cos(a));
        var layout = WallLayout.Create(Sample.Outline.Select(Turn).ToArray(),
            Sample.WallLines.Select(l => new Segment(Turn(l.A), Turn(l.B))).ToArray(), Array.Empty<Box>(), 100);
        Assert.Equal(new[] { 1, 0, 1, 1 }, layout.Walls.Select(w => w.Openings.Count));
        Assert.Equal(2100, layout.Walls[0].Openings[0].From, 3);
    }
}
