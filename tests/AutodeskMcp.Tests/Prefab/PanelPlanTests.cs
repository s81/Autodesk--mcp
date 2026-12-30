using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

public sealed class PanelPlanTests
{
    [Fact]
    public void Panels_fill_each_wall_between_the_corner_pieces()
    {
        // 6000 - 2 x 100 = 5800: five full panels and 800 left. 2500 - 200 = 2300: two full panels and 300 left.
        var plan = Sample.Plan();
        Assert.Equal(new[] { 1000.0, 1000, 1000, 1000, 1000, 800 }, plan.Panels.Where(p => p.Wall == "A").Select(p => p.Width));
        Assert.Equal(new[] { 1000.0, 1000, 300 }, plan.Panels.Where(p => p.Wall == "B").Select(p => p.Width));
        Assert.Equal(18, plan.Panels.Count);
        Assert.Equal(4, plan.CornerCount);
        Assert.True(plan.Resolved);
    }

    [Fact]
    public void Joints_are_set_out_from_the_left_or_bottom_end_on_every_wall()
    {
        foreach (string wall in new[] { "A", "B", "C", "D" })
            Assert.Equal(new[] { 100.0, 1100, 2100 }, Sample.Plan().Panels.Where(p => p.Wall == wall).Take(3).Select(p => p.Position));
    }

    [Fact]
    public void Panels_are_centred_in_the_wall_and_lettering_stays_readable()
    {
        var plan = Sample.Plan();
        var a1 = plan.Panels.First(p => p.Wall == "A");
        Assert.Equal(new Pt(600, 50), a1.Centre);
        Assert.Equal(0, a1.Angle, 6);
        var c1 = plan.Panels.First(p => p.Wall == "C");
        Assert.Equal(new Pt(600, 2450), c1.Centre);
        Assert.Equal(0, c1.Angle, 6);
        var b1 = plan.Panels.First(p => p.Wall == "B");
        Assert.Equal(new Pt(5950, 600), b1.Centre);
        Assert.Equal(90, b1.Angle, 6);
    }

    [Fact]
    public void Leftovers_wait_for_a_decision_when_the_rules_do_not_say()
    {
        var plan = Sample.Plan(LeftoverRule.Unresolved);
        Assert.False(plan.Resolved);
        Assert.Equal(new[] { ("A", 800.0), ("B", 300), ("C", 800), ("D", 300) }, plan.Leftovers.Select(l => (l.Wall, l.Width)));
        Assert.Equal(14, plan.Panels.Count);
    }

    [Fact]
    public void Leftovers_can_go_into_the_last_panel()
    {
        var plan = Sample.Plan(LeftoverRule.WidenLast);
        Assert.Equal(new[] { 1000.0, 1000, 1000, 1000, 1800 }, plan.Panels.Where(p => p.Wall == "A").Select(p => p.Width));
        Assert.True(plan.Resolved);
    }

    [Fact]
    public void A_wall_that_divides_exactly_has_no_leftover_even_with_drawing_noise()
    {
        var outline = new Pt[] { new(0, 0), new(5200.0001, 0), new(5200.0001, 2199.9999), new(0, 2199.9999) };
        var lines = new Segment[]
        {
            new(new(50, 50), new(5150, 50)), new(new(5150, 50), new(5150, 2150)), new(new(5150, 2150), new(50, 2150)), new(new(50, 2150), new(50, 50)),
        };
        var plan = PanelPlan.Create(WallLayout.Create(outline, lines, Array.Empty<Box>(), 100), Sample.System(LeftoverRule.Unresolved));
        Assert.True(plan.Resolved);
        Assert.Equal(14, plan.Panels.Count);
        Assert.All(plan.Panels, p => Assert.Equal(1000, p.Width));
    }

    [Fact]
    public void An_opening_is_placed_on_its_panel_as_seen_from_outside()
    {
        // The door on the left wall is 800-1700 from the bottom. From outside that wall is read top to bottom.
        var d = Sample.Plan().Panels.Where(p => p.Wall == "D").ToList();
        Assert.Equal(new PanelOpening("D1", OpeningKind.Door, 0, 300), Assert.Single(d[0].Openings));    // 100-1100 -> covers 800-1100
        Assert.Equal(new PanelOpening("D1", OpeningKind.Door, 400, 1000), Assert.Single(d[1].Openings)); // 1100-2100 -> covers 1100-1700
        // On the bottom wall, outside reads left to right.
        Assert.Equal(new PanelOpening("A1", OpeningKind.Window, 0, 1000), Assert.Single(Sample.Plan().Panels.First(p => p.Wall == "A" && p.Sequence == 3).Openings));
    }

    [Fact]
    public void An_opening_across_a_joint_is_reported()
    {
        var warnings = Sample.Plan().Warnings;
        Assert.Contains(warnings, w => w.Contains("D1") && w.Contains("2 panels"));
        Assert.DoesNotContain(warnings, w => w.Contains("A1"));
    }

    [Fact]
    public void A_wall_shorter_than_its_corners_is_refused()
    {
        var outline = new Pt[] { new(0, 0), new(6000, 0), new(6000, 150), new(0, 150) };
        var lines = new Segment[] { new(new(50, 50), new(5950, 50)), new(new(5950, 50), new(5950, 100)), new(new(5950, 100), new(50, 100)), new(new(50, 100), new(50, 50)) };
        Assert.Throws<BridgeException>(() => PanelPlan.Create(WallLayout.Create(outline, lines, Array.Empty<Box>(), 100), Sample.System()));
    }

    [Fact]
    public void A_panel_that_lies_wholly_in_a_door_is_reported()
    {
        // The door now runs from 100 to 1200, over all of the first panel.
        var lines = Sample.WallLines.Take(5).Append(new(new(50, 2450), new(50, 1200))).Append(new(new(50, 50), new(50, 100))).ToArray();
        var plan = PanelPlan.Create(WallLayout.Create(Sample.Outline, lines, new[] { new Box(-900, 100, 0, 1200) }, 100), Sample.System());
        Assert.Contains(plan.Warnings, w => w.Contains("Panel D1") && w.Contains("wholly"));
        Assert.DoesNotContain(plan.Warnings, w => w.Contains("Panel A3")); // a full-width window still has a panel around it
    }

    [Fact]
    public void An_L_shaped_building_has_a_corner_piece_at_each_outside_corner_only()
    {
        // 5200 x 4200 with a 3000 x 2000 notch at the top right.
        var outline = new Pt[] { new(0, 0), new(5200, 0), new(5200, 2200), new(2200, 2200), new(2200, 4200), new(0, 4200) };
        var lines = outline.Select((p, i) => (From: p, To: outline[(i + 1) % outline.Length]))
            .Select(e => new Segment(e.From, e.To)).ToArray();
        var plan = PanelPlan.Create(WallLayout.Create(outline, lines, Array.Empty<Box>(), 100), Sample.System());
        Assert.Equal(5, plan.CornerCount);
        // The notch walls lose one corner piece, the others two.
        Assert.Equal(new[] { 5000.0, 2000, 2900, 1900, 2000, 4000 }, plan.Panels.GroupBy(p => p.Wall).Select(w => w.Sum(p => p.Width)));
        Assert.Equal(2, plan.Warnings.Count(w => w.Contains("inside corner")));
    }
}
