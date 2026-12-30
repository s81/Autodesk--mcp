using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

public sealed class PanelRecordTests
{
    private static PanelSystem System => new()
    {
        Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, Leftover = LeftoverRule.NarrowPanel, WeightPerM2 = 10,
        Insulation = "Foam", FireType = "none", ExtFinish = "Steel", IntFinish = "Board",
    };

    private static List<PanelRecord> Records(string unit = "U1") =>
        PanelPlan.Create(WallLayout.Create(Sample.Outline, Sample.WallLines, Sample.Doors, 100), System).Panels
            .Select((p, i) => PanelRecord.From(p, System, unit) with { Handle = unit + i }).ToList();

    private static List<PanelRecord> Apply(List<PanelRecord> panels, Numbering numbering) =>
        panels.Select(p => numbering.Changes.FirstOrDefault(c => c.Handle == p.Handle) is { } c ? p with { Mark = c.New } : p).ToList();

    [Fact]
    public void A_panel_survives_the_round_trip_through_block_attributes()
    {
        foreach (var record in Records())
        {
            var back = PanelRecord.Parse(record.Handle, record.ToAttributes());
            Assert.Equal(record.ToAttributes(), back.ToAttributes());
            Assert.Equal(record.Signature, back.Signature);
            Assert.Empty(back.Problems);
        }
    }

    [Fact]
    public void Numbers_are_written_the_same_way_in_every_Windows_language()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new global::System.Globalization.CultureInfo("de-DE");
            var record = Records()[0] with { Width = 812.5 };
            Assert.Equal("812.5", record.ToAttributes()["MP_WIDTH"]);
            Assert.Equal(812.5, PanelRecord.Parse("1", record.ToAttributes()).Width);
        }
        finally { Thread.CurrentThread.CurrentCulture = before; }
    }

    [Fact]
    public void Weight_comes_from_the_rules_or_stays_empty()
    {
        Assert.Equal(24, Records()[0].Weight);
        var plan = Sample.Plan();
        Assert.Null(PanelRecord.From(plan.Panels[0], Sample.System(), "U1").Weight);
    }

    [Fact]
    public void Damaged_attributes_are_reported_not_guessed()
    {
        var attributes = Records()[0].ToAttributes();
        attributes["MP_WIDTH"] = "wide";
        attributes.Remove("MP_HEIGHT");
        attributes["MP_OPENING"] = "WINDOW ???";
        Assert.Equal(3, PanelRecord.Parse("1", attributes).Problems.Count);
    }

    [Fact]
    public void Identical_panels_share_a_mark_and_different_ones_do_not()
    {
        var marked = Apply(Records(), Numbering.Create(Records(), "W", 3));
        foreach (var same in marked.GroupBy(p => p.Signature)) Assert.Single(same.Select(p => p.Mark).Distinct());
        foreach (var same in marked.GroupBy(p => p.Mark)) Assert.Single(same.Select(p => p.Signature).Distinct());
        // Plain, 800 wide, 300 wide, window over the whole panel, door cut on the left, door cut in the middle.
        Assert.Equal(new[] { "W001", "W002", "W003", "W004", "W005", "W006" }, marked.Select(p => p.Mark).Distinct().OrderBy(m => m));
    }

    [Fact]
    public void Mirrored_openings_are_different_panels()
    {
        var left = Records()[0] with { Openings = new[] { new PanelOpening("A1", OpeningKind.Window, 0, 300) } };
        var right = left with { Openings = new[] { new PanelOpening("A1", OpeningKind.Window, 700, 1000) } };
        Assert.NotEqual(left.Signature, right.Signature);
        // Which opening of the building it is does not matter.
        Assert.Equal(left.Signature, (left with { Openings = new[] { new PanelOpening("C9", OpeningKind.Window, 0, 300) } }).Signature);
    }

    [Theory]
    [InlineData("ext")]
    [InlineData("int")]
    [InlineData("fire")]
    [InlineData("insulation")]
    public void Finish_fire_class_and_insulation_make_a_different_panel(string what)
    {
        var a = Records()[0];
        var b = what switch
        {
            "ext" => a with { ExtFinish = "x" }, "int" => a with { IntFinish = "x" }, "fire" => a with { FireType = "x" }, _ => a with { Insulation = "x" },
        };
        Assert.NotEqual(a.Signature, b.Signature);
    }

    [Fact]
    public void Numbering_twice_changes_nothing_the_second_time_whatever_the_order()
    {
        var once = Apply(Records(), Numbering.Create(Records(), "W", 3));
        Assert.Empty(Numbering.Create(once, "W", 3).Changes);
        once.Reverse();
        Assert.Empty(Numbering.Create(once, "W", 3).Changes);
    }

    [Fact]
    public void An_issued_mark_is_kept_reused_and_never_given_to_another_panel()
    {
        var panels = Records();
        // The factory already has W001 for a panel type that comes late in the order.
        int late = panels.FindIndex(p => p.Width == 300);
        panels[late] = panels[late] with { Mark = "W001", Status = "issued" };
        var numbering = Numbering.Create(panels, "W", 3);
        Assert.DoesNotContain(numbering.Changes, c => c.Handle == panels[late].Handle);
        var marked = Apply(panels, numbering);
        Assert.All(marked.Where(p => p.Width == 300), p => Assert.Equal("W001", p.Mark));
        Assert.All(marked.Where(p => p.Width != 300), p => Assert.NotEqual("W001", p.Mark));
    }

    [Fact]
    public void Contradictions_among_issued_panels_stop_the_numbering()
    {
        var panels = Records();
        int narrow = panels.FindIndex(p => p.Width == 300);
        panels[0] = panels[0] with { Mark = "W001", Status = "Issued" };
        panels[narrow] = panels[narrow] with { Mark = "W001", Status = "Produced" };
        Assert.Contains("W001", Assert.Throws<BridgeException>(() => Numbering.Create(panels, "W", 3)).Message);

        panels = Records();
        panels[0] = panels[0] with { Mark = "", Status = "Issued" };
        Assert.Throws<BridgeException>(() => Numbering.Create(panels, "W", 3));
    }

    [Fact]
    public void An_unknown_status_counts_as_issued()
    {
        var panels = Records();
        panels[0] = panels[0] with { Mark = "X9", Status = "shipped?" };
        Assert.DoesNotContain(Numbering.Create(panels, "W", 3).Changes, c => c.Handle == panels[0].Handle);
    }

    [Fact]
    public void A_correct_set_of_panels_has_no_findings()
    {
        var marked = Apply(Records(), Numbering.Create(Records(), "W", 3));
        Assert.Empty(PanelCheck.Run(marked, _ => System));
    }

    private static string Findings(Func<List<PanelRecord>, List<PanelRecord>> change, PanelSystem? system = null) =>
        string.Join("\n", PanelCheck.Run(change(Apply(Records(), Numbering.Create(Records(), "W", 3))), _ => system ?? System).Select(f => $"{f.Rule}: {f.Message}"));

    [Fact]
    public void Broken_rules_are_found()
    {
        Assert.Contains("no-mark", Findings(p => { p[0] = p[0] with { Mark = "" }; return p; }));
        Assert.Contains("no-finish", Findings(p => { p[0] = p[0] with { ExtFinish = "" }; return p; }));
        Assert.Contains("mark-shared", Findings(p => { p[0] = p[0] with { Width = 990 }; return p; }));
        Assert.Contains("mark-split", Findings(p => { p[0] = p[0] with { Mark = "W999" }; return p; }));
        Assert.Contains("overlap", Findings(p => { p[1] = p[1] with { Position = 1050 }; return p; }));
        Assert.Contains("gap", Findings(p => { p.RemoveAt(1); return p; }));
        Assert.Contains("too-wide", Findings(p => p, new PanelSystem { Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, MaxPanelWidth = 900 }));
        Assert.Contains("too-narrow", Findings(p => p, new PanelSystem { Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, MinPanelWidth = 400 }));
        Assert.Contains("too-tall", Findings(p => p, new PanelSystem { Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, MaxPanelHeight = 2000 }));
        Assert.Contains("too-heavy", Findings(p => p, new PanelSystem { Name = "TEST", PanelWidth = 1000, PanelHeight = 2400, Thickness = 100, MaxPanelWeight = 20 }));
    }

    [Fact]
    public void A_panel_missing_at_either_end_of_a_wall_is_found()
    {
        Assert.Contains("missing-panel: Wall A of unit 'U1' starts at panel 2", Findings(p => { p.RemoveAt(0); return p; }));
        Assert.Contains("missing-panel: Wall A of unit 'U1' ends at panel 5 of 6",
            Findings(p => { p.RemoveAt(p.FindLastIndex(x => x.Wall == "A")); return p; }));
    }

    [Fact]
    public void Panels_registered_by_1_1_0_can_still_be_read()
    {
        var attributes = Records()[2].ToAttributes();
        Assert.Equal("3/6", attributes["MP_SEQUENCE"]);
        attributes["MP_SEQUENCE"] = "3";
        var old = PanelRecord.Parse("1", attributes);
        Assert.Equal((3, (int?)null), (old.Sequence, old.WallPanels));
        Assert.Empty(old.Problems);
        attributes["MP_SEQUENCE"] = "3/x";
        Assert.Single(PanelRecord.Parse("1", attributes).Problems);
    }

    [Fact]
    public void Panels_of_a_system_the_rules_do_not_know_are_found()
    {
        var marked = Apply(Records(), Numbering.Create(Records(), "W", 3));
        marked[0] = marked[0] with { System = "OTHER" };
        var rules = PanelCheck.Run(marked, name => name == "TEST" ? System : null).Select(f => f.Rule).ToList();
        Assert.Contains("unknown-system", rules);
        Assert.Contains("mark-shared", rules);
    }

    [Fact]
    public void Quantities_add_up_per_mark_and_count_each_opening_once()
    {
        var one = Apply(Records(), Numbering.Create(Records(), "W", 3));
        var list = PanelQuantities.Create(one);
        Assert.Equal(18, list.PanelCount);
        Assert.Equal(18, list.Rows.Sum(r => r.Count));
        // (2 x 5800 + 2 x 2300) mm of wall, 2.4 m high.
        Assert.Equal(38.88, list.Area, 2);
        Assert.Equal(388.8, list.Weight!.Value, 1);
        Assert.Equal((2, 1), (list.Windows, list.Doors));

        var all = one.Concat(Records("U2")).ToList();
        all = Apply(all, Numbering.Create(all, "W", 3));
        var both = PanelQuantities.Create(all);
        Assert.Equal((36, 4, 2), (both.PanelCount, both.Windows, both.Doors));
        Assert.Equal(6, both.Rows.Count);
    }

    [Fact]
    public void Quantities_without_weights_say_so_instead_of_giving_a_partial_total()
    {
        var panels = Apply(Records(), Numbering.Create(Records(), "W", 3));
        panels[0] = panels[0] with { Weight = null };
        Assert.Null(PanelQuantities.Create(panels).Weight);
    }

    [Fact]
    public void Quantities_need_marks()
    {
        Assert.Contains("mark", Assert.Throws<BridgeException>(() => PanelQuantities.Create(Records())).Message);
    }
}
