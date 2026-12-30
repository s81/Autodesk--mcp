using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

public sealed class TakeoffTests
{
    private static readonly Box Region = new(0, 0, 6000, 2500);
    private static BlockItem Block(string name, double x, double y, string handle = "1", bool hidden = false) =>
        new(name, "LAYER", handle, new Box(x - 100, y - 100, x + 100, y + 100), hidden);

    [Fact]
    public void Blocks_are_counted_by_name_inside_the_region_only()
    {
        var takeoff = Takeoff.Count(new[] { Block("LAMP", 1000, 1000), Block("lamp", 3000, 1000), Block("CHAIR", 2000, 500), Block("LAMP", 9000, 1000) }, Region);
        Assert.Equal(new[] { ("CHAIR", 1), ("LAMP", 2) }, takeoff.Blocks.Select(b => (b.Name, b.Count)));
    }

    [Fact]
    public void A_block_drawn_on_top_of_its_twin_is_counted_once_and_reported()
    {
        var takeoff = Takeoff.Count(new[] { Block("CHAIR", 1000, 1000, "A"), Block("CHAIR", 1000, 1020, "B"), Block("TABLE", 1000, 1000, "C") }, Region);
        var chair = takeoff.Blocks.Single(b => b.Name == "CHAIR");
        Assert.Equal(1, chair.Count);
        Assert.Equal(new[] { "B" }, chair.StackedHandles);
        Assert.Empty(takeoff.Blocks.Single(b => b.Name == "TABLE").StackedHandles);
    }

    [Fact]
    public void Blocks_on_hidden_layers_are_not_counted_but_are_mentioned()
    {
        var takeoff = Takeoff.Count(new[] { Block("LAMP", 1000, 1000), Block("LAMP", 3000, 1000, hidden: true) }, Region);
        Assert.Equal(1, takeoff.Blocks.Single().Count);
        Assert.Equal(1, takeoff.HiddenCount);
    }

    private static readonly PrefabItem[] Map =
    {
        new("Light", new[] { "LAMP", "LAMP-2" }, null), new("Window", Array.Empty<string>(), OpeningKind.Window),
        new("Door", Array.Empty<string>(), OpeningKind.Door),
    };

    [Fact]
    public void Each_expected_item_is_compared_with_the_drawing()
    {
        var takeoff = Takeoff.Count(new[] { Block("LAMP", 1000, 1000), Block("LAMP-2", 3000, 1000), Block("CHAIR", 2000, 500), Block("AC", 500, 500) }, Region);
        var layout = WallLayout.Create(Sample.Outline, Sample.WallLines, Sample.Doors, 100);
        var check = takeoff.Compare(new[]
        {
            new ExpectedItem("light", 3), new ExpectedItem("Window", 2), new ExpectedItem("Door", 1), new ExpectedItem("Air conditioner", 1, new[] { "ac" }),
            new ExpectedItem("Exit sign", 1, new[] { "EXIT" }), new ExpectedItem("Heater", 2),
        }, Map, layout);

        Assert.Equal(new[]
        {
            ("light", 2, CheckStatus.Different), ("Window", 2, CheckStatus.Match), ("Door", 1, CheckStatus.Match),
            ("Air conditioner", 1, CheckStatus.Match), ("Exit sign", 0, CheckStatus.NotDrawn), ("Heater", (int?)null, CheckStatus.NotMapped),
        }, check.Items.Select(i => (i.Name, i.Drawn, i.Status)));
        Assert.Equal(new[] { "CHAIR" }, check.OtherBlocks.Select(b => b.Name));
    }

    [Fact]
    public void Openings_cannot_be_checked_without_the_walls()
    {
        var check = Takeoff.Count(Array.Empty<BlockItem>(), Region).Compare(new[] { new ExpectedItem("Window", 2) }, Map, null);
        Assert.Equal(CheckStatus.NotMapped, Assert.Single(check.Items).Status);
    }

    [Fact]
    public void An_item_expected_twice_is_refused()
    {
        var takeoff = Takeoff.Count(Array.Empty<BlockItem>(), Region);
        Assert.Throws<BridgeException>(() => takeoff.Compare(new[] { new ExpectedItem("Light", 1), new ExpectedItem("LIGHT", 2) }, Map, null));
    }
}
