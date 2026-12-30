using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AutodeskMcp.Bridge.Prefab;

public sealed record MarkChange(string Handle, string Old, string New);

/// <summary>Gives every panel type one mark. A mark the factory already has is never changed or used for another type.</summary>
public sealed class Numbering
{
    public IReadOnlyList<MarkChange> Changes { get; private init; } = Array.Empty<MarkChange>();
    public int TypeCount { get; private init; }
    public int IssuedKept { get; private init; }

    public static Numbering Create(IReadOnlyList<PanelRecord> panels, string prefix, int digits)
    {
        var damaged = panels.Where(p => p.Problems.Count > 0).ToList();
        if (damaged.Count > 0)
            throw new BridgeException($"Panel {damaged[0].Handle} cannot be numbered: {damaged[0].Problems[0]}" +
                                      (damaged.Count > 1 ? $" ({damaged.Count - 1} more panels are damaged)." : "."));

        var byMark = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var bySignature = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var panel in PanelRecord.InOrder(panels.Where(p => p.IsIssued)))
        {
            if (panel.Mark.Length == 0)
                throw new BridgeException($"Panel {panel.Handle} has status '{panel.Status}' but no mark. Correct it first; nothing was changed.");
            if (byMark.TryGetValue(panel.Mark, out string? other) && other != panel.Signature)
                throw new BridgeException($"Issued mark {panel.Mark} is used for two different panels (one is {panel.Handle}). Correct it first; nothing was changed.");
            byMark[panel.Mark] = panel.Signature;
            if (!bySignature.ContainsKey(panel.Signature)) bySignature[panel.Signature] = panel.Mark;
        }

        var changes = new List<MarkChange>();
        int next = 0;
        foreach (var panel in PanelRecord.InOrder(panels.Where(p => !p.IsIssued)))
        {
            if (!bySignature.TryGetValue(panel.Signature, out string? mark))
            {
                do mark = prefix + (++next).ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
                while (byMark.ContainsKey(mark));
                bySignature[panel.Signature] = mark;
            }
            if (panel.Mark != mark) changes.Add(new MarkChange(panel.Handle, panel.Mark, mark));
        }
        return new Numbering
        {
            Changes = changes,
            TypeCount = panels.Select(p => p.Signature).Distinct().Count(),
            IssuedKept = panels.Count(p => p.IsIssued),
        };
    }
}

public sealed record PanelFinding(string Rule, string Handle, string Mark, string Message);

public static class PanelCheck
{
    private const double JointTolerance = 2;

    /// <summary>Everything that is wrong with the panels. <paramref name="limits"/> gives the rules of a panel system, or null.</summary>
    public static List<PanelFinding> Run(IReadOnlyList<PanelRecord> panels, Func<string, PanelSystem?> limits)
    {
        var found = new List<PanelFinding>();
        void Add(string rule, PanelRecord p, string message) => found.Add(new PanelFinding(rule, p.Handle, p.Mark, message));

        foreach (var p in PanelRecord.InOrder(panels))
        {
            string at = $"Panel {p.Wall}{p.Sequence} of unit '{p.UnitId}'";
            foreach (string problem in p.Problems) Add("bad-data", p, $"{at}: {problem}.");
            if (p.Mark.Length == 0) Add("no-mark", p, $"{at} has no mark.");
            if (p.ExtFinish.Length == 0 || p.IntFinish.Length == 0) Add("no-finish", p, $"{at} has no inside or outside finish.");
            if (p.Insulation.Length == 0) Add("no-insulation", p, $"{at} has no insulation.");
            if (limits(p.System) is not { } system)
            {
                Add("unknown-system", p, $"{at} uses panel system '{p.System}', which the factory rules do not have.");
                continue;
            }
            if (p.Width > system.MaxPanelWidth) Add("too-wide", p, $"{at} is {p.Width:0} mm wide; the limit is {system.MaxPanelWidth:0}.");
            if (p.Width > 0 && p.Width < system.MinPanelWidth) Add("too-narrow", p, $"{at} is {p.Width:0} mm wide; the least is {system.MinPanelWidth:0}.");
            if (p.Height > system.MaxPanelHeight) Add("too-tall", p, $"{at} is {p.Height:0} mm high; the limit is {system.MaxPanelHeight:0}.");
            if (p.Weight > system.MaxPanelWeight) Add("too-heavy", p, $"{at} weighs {p.Weight:0.#} kg; the limit is {system.MaxPanelWeight:0.#}.");
        }

        foreach (var same in panels.Where(p => p.Mark.Length > 0).GroupBy(p => p.Mark, StringComparer.OrdinalIgnoreCase))
            if (same.GroupBy(p => p.Signature).Skip(1).FirstOrDefault() is { } other)
                Add("mark-shared", other.First(), $"Mark {same.Key} is used for {same.Select(p => p.Signature).Distinct().Count()} different panels.");
        foreach (var same in panels.Where(p => p.Mark.Length > 0).GroupBy(p => p.Signature))
        {
            var marks = same.Select(p => p.Mark).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (marks.Count > 1) Add("mark-split", same.First(), $"Identical panels have different marks: {string.Join(", ", marks)}.");
        }

        foreach (var wall in panels.GroupBy(p => (p.UnitId.ToUpperInvariant(), p.Wall.ToUpperInvariant())))
        {
            var row = wall.OrderBy(p => p.Position).ToList();
            // A panel erased at either end of the wall leaves no gap between two others.
            PanelRecord first = row[0], last = row[row.Count - 1];
            if (first.Sequence > 1)
                Add("missing-panel", first, $"Wall {first.Wall} of unit '{first.UnitId}' starts at panel {first.Sequence}; the panels before it are missing.");
            if (last.Sequence > 0 && last.Sequence < last.WallPanels)
                Add("missing-panel", last, $"Wall {last.Wall} of unit '{last.UnitId}' ends at panel {last.Sequence} of {last.WallPanels}; the panels after it are missing.");
            for (int i = 1; i < row.Count; i++)
            {
                double gap = row[i].Position - (row[i - 1].Position + row[i - 1].Width);
                if (Math.Abs(gap) <= JointTolerance) continue;
                Add(gap > 0 ? "gap" : "overlap", row[i],
                    $"Wall {row[i].Wall} of unit '{row[i].UnitId}': {Math.Abs(gap):0} mm {(gap > 0 ? "gap" : "overlap")} between panels {row[i - 1].Sequence} and {row[i].Sequence}.");
            }
        }
        return found;
    }
}

public sealed record QuantityRow(string Mark, int Count, double Width, double Height, double Thickness, string Openings, double Area, double? Weight);

/// <summary>The cut list. Areas and weights are gross: openings are not deducted, because a plan does not show their height.</summary>
public sealed class PanelQuantities
{
    public IReadOnlyList<QuantityRow> Rows { get; private init; } = Array.Empty<QuantityRow>();
    public int PanelCount { get; private init; }
    public double Area { get; private init; }
    /// <summary>Null when any panel has no weight, because a partial total would read as the whole.</summary>
    public double? Weight { get; private init; }
    public int Windows { get; private init; }
    public int Doors { get; private init; }

    public static PanelQuantities Create(IReadOnlyList<PanelRecord> panels)
    {
        var unmarked = panels.Count(p => p.Mark.Length == 0);
        if (unmarked > 0) throw new BridgeException($"{unmarked} panels have no mark; number them first.");
        if (panels.FirstOrDefault(p => p.Problems.Count > 0) is { } damaged)
            throw new BridgeException($"Panel {damaged.Handle} cannot be counted: {damaged.Problems[0]}.");

        var rows = new List<QuantityRow>();
        foreach (var same in panels.GroupBy(p => p.Mark, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (same.Select(p => p.Signature).Distinct().Count() > 1)
                throw new BridgeException($"Mark {same.Key} is used for different panels, so it cannot be counted. Check and number the panels first.");
            var p = same.First();
            rows.Add(new QuantityRow(p.Mark, same.Count(), p.Width, p.Height, p.Thickness,
                string.Join("; ", p.Openings.Select(o => $"{o.Kind.ToString().ToLowerInvariant()} {o.From:0}-{o.To:0}")),
                Math.Round(same.Sum(x => x.Width * x.Height) / 1e6, 2), Total(same)));
        }
        int Count(OpeningKind kind) => panels.SelectMany(p => p.Openings.Where(o => o.Kind == kind)
            .Select(o => (p.UnitId.ToUpperInvariant(), o.Id.ToUpperInvariant()))).Distinct().Count();

        return new PanelQuantities
        {
            Rows = rows,
            PanelCount = panels.Count,
            Area = Math.Round(panels.Sum(p => p.Width * p.Height) / 1e6, 2),
            Weight = Total(panels),
            Windows = Count(OpeningKind.Window),
            Doors = Count(OpeningKind.Door),
        };
    }

    private static double? Total(IEnumerable<PanelRecord> panels)
    {
        double sum = 0;
        foreach (var p in panels)
        {
            if (p.Weight is not double w) return null;
            sum += w;
        }
        return Math.Round(sum, 1);
    }
}
