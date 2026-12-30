using System;
using System.Collections.Generic;
using System.Linq;

namespace AutodeskMcp.Bridge.Prefab;

/// <summary>What the factory does with the strip left when a wall does not divide into full panels.</summary>
public enum LeftoverRule
{
    /// <summary>Not decided: the strips are reported and no panels may be written.</summary>
    Unresolved,
    /// <summary>One narrower panel at the right (or top) end of the wall.</summary>
    NarrowPanel,
    /// <summary>The last panel takes the strip as well.</summary>
    WidenLast,
}

/// <summary>An opening on one panel. From and To are measured from the panel's left edge as seen from outside.</summary>
public sealed record PanelOpening(string Id, OpeningKind Kind, double From, double To);

public sealed class PlannedPanel
{
    public string Wall { get; init; } = "";
    /// <summary>1, 2, 3, ... from the left (or bottom) end of the wall.</summary>
    public int Sequence { get; init; }
    /// <summary>How many panels the wall has.</summary>
    public int WallPanels { get; init; }
    /// <summary>Start of the panel along the wall, from its outer corner.</summary>
    public double Position { get; init; }
    public double Width { get; init; }
    public Pt Centre { get; init; }
    /// <summary>Direction of the wall in degrees, above -90 and at most 90 so lettering is never upside down.</summary>
    public double Angle { get; init; }
    public IReadOnlyList<PanelOpening> Openings { get; init; } = Array.Empty<PanelOpening>();
}

/// <summary>The panels of one building: each wall filled from its left (or bottom) end, between the corner pieces.</summary>
public sealed class PanelPlan
{
    public IReadOnlyList<PlannedPanel> Panels { get; private init; } = Array.Empty<PlannedPanel>();
    public IReadOnlyList<(string Wall, double Position, double Width)> Leftovers { get; private init; } = Array.Empty<(string, double, double)>();
    public IReadOnlyList<string> Warnings { get; private init; } = Array.Empty<string>();
    public int CornerCount { get; private init; }
    /// <summary>False while a leftover strip has no rule.</summary>
    public bool Resolved { get; private init; }

    public static PanelPlan Create(WallLayout layout, PanelSystem system)
    {
        var panels = new List<PlannedPanel>();
        var leftovers = new List<(string, double, double)>();
        var warnings = layout.Warnings.ToList();
        foreach (var wall in layout.Walls)
        {
            double start = wall.OutsideCornerAtStart ? layout.Thickness : 0;
            double span = wall.Length - start - (wall.OutsideCornerAtEnd ? layout.Thickness : 0);
            if (span < 1) throw new BridgeException($"Wall {wall.Name} ({wall.Length:0} mm) is shorter than its corner pieces.");
            if (!wall.OutsideCornerAtStart || !wall.OutsideCornerAtEnd)
                warnings.Add($"Wall {wall.Name} ends at an inside corner; check how the panels meet there.");

            var widths = Enumerable.Repeat(system.PanelWidth, (int)Math.Floor((span + 1) / system.PanelWidth)).ToList();
            double leftover = WallLayout.Round(span - widths.Sum());
            if (leftover >= 1)
            {
                leftovers.Add((wall.Name, start + widths.Sum(), leftover));
                if (system.Leftover == LeftoverRule.NarrowPanel || (system.Leftover == LeftoverRule.WidenLast && widths.Count == 0))
                    widths.Add(leftover);
                else if (system.Leftover == LeftoverRule.WidenLast)
                    widths[widths.Count - 1] += leftover;
            }

            double angle = Math.Atan2(wall.Along.Y, wall.Along.X) * 180 / Math.PI;
            if (angle > 90.001) angle -= 180;
            double position = start;
            var spans = new Dictionary<string, int>();
            for (int i = 0; i < widths.Count; i++)
            {
                var openings = OpeningsOn(wall, position, widths[i]);
                foreach (var opening in openings) spans[opening.Id] = spans.TryGetValue(opening.Id, out int n) ? n + 1 : 1;
                panels.Add(new PlannedPanel
                {
                    Wall = wall.Name,
                    Sequence = i + 1,
                    WallPanels = widths.Count,
                    Position = WallLayout.Round(position),
                    Width = widths[i],
                    Centre = wall.Start + wall.Along * (position + widths[i] / 2) + wall.Inward * (layout.Thickness / 2),
                    Angle = angle,
                    Openings = openings,
                });
                if (openings.Any(o => o.Kind == OpeningKind.Door && o.To - o.From >= widths[i] - 1))
                    warnings.Add($"Panel {wall.Name}{i + 1} lies wholly in a door; check what the factory makes there before ordering it.");
                position += widths[i];
            }
            foreach (var opening in wall.Openings.Where(o => spans.TryGetValue(o.Id, out int n) && n > 1))
                warnings.Add($"{opening.Kind} {opening.Id} ({opening.To - opening.From:0} mm wide) crosses a joint: it lies on {spans[opening.Id]} panels.");
        }
        return new PanelPlan
        {
            Panels = panels,
            Leftovers = leftovers,
            Warnings = warnings,
            // Every outside corner is the end of two walls.
            CornerCount = layout.Walls.Sum(w => (w.OutsideCornerAtStart ? 1 : 0) + (w.OutsideCornerAtEnd ? 1 : 0)) / 2,
            Resolved = leftovers.Count == 0 || system.Leftover != LeftoverRule.Unresolved,
        };
    }

    private static List<PanelOpening> OpeningsOn(Wall wall, double position, double width)
    {
        var result = new List<PanelOpening>();
        foreach (var opening in wall.Openings)
        {
            double from = Math.Max(0, opening.From - position), to = Math.Min(width, opening.To - position);
            if (to - from <= 1) continue;
            // Panels are made and checked from outside; a wall read the other way round is mirrored.
            result.Add(wall.StartIsLeftFromOutside
                ? new PanelOpening(opening.Id, opening.Kind, WallLayout.Round(from), WallLayout.Round(to))
                : new PanelOpening(opening.Id, opening.Kind, WallLayout.Round(width - to), WallLayout.Round(width - from)));
        }
        return result.OrderBy(o => o.From).ToList();
    }
}
