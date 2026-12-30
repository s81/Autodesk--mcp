using System;
using System.Collections.Generic;
using System.Linq;

namespace AutodeskMcp.Bridge.Prefab;

/// <param name="Extents">Where the block is really drawn: its insertion point can lie far from its lines.</param>
/// <param name="Hidden">On a layer that is off or frozen.</param>
public sealed record BlockItem(string Name, string Layer, string Handle, Box Extents, bool Hidden);

public sealed record BlockTally(string Name, IReadOnlyList<string> Layers, int Count, IReadOnlyList<string> StackedHandles);

/// <param name="Blocks">Overrides the item map of the factory rules.</param>
public sealed record ExpectedItem(string Name, double Quantity, IReadOnlyList<string>? Blocks = null, OpeningKind? Openings = null);

public enum CheckStatus
{
    Match,
    Different,
    /// <summary>Expected, and none is drawn.</summary>
    NotDrawn,
    /// <summary>Nothing says what the item looks like in the drawing, so it was not checked.</summary>
    NotMapped,
}

public sealed record CheckedItem(string Name, double Expected, int? Drawn, CheckStatus Status, IReadOnlyList<string> CountedAs);

public sealed record DrawingCheck(IReadOnlyList<CheckedItem> Items, IReadOnlyList<BlockTally> OtherBlocks);

/// <summary>The blocks drawn in one region, and their comparison with a price sheet or an offer.</summary>
public sealed class Takeoff
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public IReadOnlyList<BlockTally> Blocks { get; private init; } = Array.Empty<BlockTally>();
    public int HiddenCount { get; private init; }

    /// <param name="stackTolerance">Two blocks of one name whose centres are closer than this are one item drawn twice.</param>
    public static Takeoff Count(IEnumerable<BlockItem> blocks, Box region, double stackTolerance = 50)
    {
        var inside = blocks.Where(b =>
        {
            var c = b.Extents.Centre;
            return c.X >= region.MinX && c.X <= region.MaxX && c.Y >= region.MinY && c.Y <= region.MaxY;
        }).ToList();

        var tallies = new List<BlockTally>();
        foreach (var group in inside.Where(b => !b.Hidden).GroupBy(b => b.Name, Names).OrderBy(g => g.Key, Names))
        {
            var kept = new List<Pt>();
            var stacked = new List<string>();
            foreach (var block in group)
            {
                if (kept.Any(k => (k - block.Extents.Centre).Length <= stackTolerance)) stacked.Add(block.Handle);
                else kept.Add(block.Extents.Centre);
            }
            tallies.Add(new BlockTally(group.Key, group.Select(b => b.Layer).Distinct(Names).ToList(), kept.Count, stacked));
        }
        return new Takeoff { Blocks = tallies, HiddenCount = inside.Count(b => b.Hidden) };
    }

    /// <param name="layout">The walls, when they were read; without them windows and doors cannot be checked.</param>
    public DrawingCheck Compare(IReadOnlyList<ExpectedItem> expected, IReadOnlyList<PrefabItem> map, WallLayout? layout)
    {
        if (expected.GroupBy(e => e.Name.Trim(), Names).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new BridgeException($"'{twice.Key}' is expected twice; pass each item once with its total quantity.");

        var used = new HashSet<string>(Names);
        var items = new List<CheckedItem>();
        foreach (var item in expected)
        {
            var known = map.FirstOrDefault(m => Names.Equals(m.Name, item.Name.Trim()));
            bool own = item.Blocks is { Count: > 0 } || item.Openings is not null;
            var blocks = (own ? item.Blocks : known?.Blocks) ?? Array.Empty<string>();
            var openings = own ? item.Openings : known?.Openings;

            int? drawn = null;
            if (blocks.Count > 0)
            {
                used.UnionWith(blocks);
                drawn = Blocks.Where(b => blocks.Contains(b.Name, Names)).Sum(b => b.Count);
            }
            else if (openings is { } kind && layout is not null)
                drawn = kind == OpeningKind.Door ? layout.DoorCount : layout.WindowCount;

            var status = drawn is null ? CheckStatus.NotMapped
                : drawn.Value == item.Quantity ? CheckStatus.Match
                : drawn.Value == 0 ? CheckStatus.NotDrawn
                : CheckStatus.Different;
            items.Add(new CheckedItem(item.Name, item.Quantity, drawn, status,
                blocks.Count > 0 ? blocks : openings is { } o ? new[] { o == OpeningKind.Door ? "door openings" : "window openings" } : Array.Empty<string>()));
        }
        return new DrawingCheck(items, Blocks.Where(b => !used.Contains(b.Name)).ToList());
    }
}
