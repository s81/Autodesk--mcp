using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif

namespace AutodeskMcp.Bridge.Prefab;

/// <summary>The drawing as the prefab commands see it. Sizes and coordinates are in millimetres; only model space counts.</summary>
public interface IPrefabDrawing
{
    double MmPerUnit { get; }
    /// <summary>What the drawing holds that was not read as asked, for the reply.</summary>
    IReadOnlyList<string> Warnings { get; }
    IReadOnlyList<Pt> Outline(string handle);
    /// <summary>Straight lines and polyline segments on a layer.</summary>
    IReadOnlyList<Segment> Lines(string layer);
    /// <summary>Block references, without the panels.</summary>
    IReadOnlyList<BlockItem> Blocks();
    IReadOnlyList<PanelRecord> Panels();
    /// <returns>The handle of the new panel.</returns>
    string AddPanel(PanelRecord panel, Pt centre, double angle, string layer);
    void Erase(string handle);
    void SetMark(string handle, string mark);
}

public static class DrawingUnits
{
    /// <param name="insunits">The drawing's INSUNITS name.</param>
    /// <param name="asked">'mm', 'cm', 'm', 'in' or 'ft', for a drawing that has no units.</param>
    public static double MmPerUnit(string insunits, string? asked)
    {
        double? own = insunits switch
        {
            "Millimeters" => 1, "Centimeters" => 10, "Meters" => 1000, "Inches" => 25.4, "Feet" => 304.8, "Undefined" => null,
            _ => throw new BridgeException($"Drawings in {insunits} are not supported by the prefab tools."),
        };
        double? given = string.IsNullOrWhiteSpace(asked) ? null : asked!.Trim().ToLowerInvariant() switch
        {
            "mm" => 1, "cm" => 10, "m" => 1000, "in" => 25.4, "ft" => 304.8,
            _ => throw new BridgeException($"Unknown drawingUnits '{asked}'. Use mm, cm, m, in or ft."),
        };
        if (own is null) return given ?? throw new BridgeException("This drawing has no units (INSUNITS is 0). Ask the user, then pass drawingUnits: mm, cm, m, in or ft.");
        if (given is not null && given != own) throw new BridgeException($"The drawing is in {insunits}, not '{asked}'.");
        return own.Value;
    }
}

/// <summary>The prefab tools: parameters in, reply out. Everything that needs AutoCAD goes through <see cref="IPrefabDrawing"/>.</summary>
public static class PrefabCommands
{
    private const int MaxListed = 200;

    // ---------------------------------------------------------------- drawing check

    public static JsonObject Takeoff(JsonObject p, IPrefabDrawing drawing)
    {
        var (takeoff, layout, unit) = Read(p, drawing, PrefabRules.LoadOptional());
        var result = new JsonObject();
        if (unit is not null) result["unit"] = unit;
        result["blocks"] = Arr(takeoff.Blocks.Select(Tally));
        return Notes(result, takeoff, drawing, layout?.Warnings);
    }

    public static JsonObject Check(JsonObject p, IPrefabDrawing drawing)
    {
        var rules = PrefabRules.LoadOptional();
        var expected = p.ReqArray("expected").Select((node, i) =>
        {
            var o = Params.Obj(node, $"expected[{i}]");
            return new ExpectedItem(o.ReqStr("name"), o.ReqDouble("quantity"), o.Strings("blocks"), PrefabRules.ParseOpenings(o.Str("openings")));
        }).ToList();
        if (expected.Count == 0) throw new BridgeException("'expected' is empty. Pass the items of the price sheet or offer with their quantities.");

        var (takeoff, layout, unit) = Read(p, drawing, rules);
        var check = takeoff.Compare(expected, rules?.Items ?? Array.Empty<PrefabItem>(), layout);
        var result = new JsonObject
        {
            ["allMatch"] = check.Items.All(i => i.Status == CheckStatus.Match),
            ["items"] = Arr(check.Items.Select(i => new JsonObject
            {
                ["name"] = i.Name,
                ["expected"] = i.Expected,
                ["drawn"] = i.Drawn is int n ? JsonValue.Create(n) : null,
                ["status"] = Camel(i.Status.ToString()),
                ["countedAs"] = Strings(i.CountedAs),
            })),
            ["stacked"] = Arr(takeoff.Blocks.Where(b => b.StackedHandles.Count > 0).Select(Tally)),
            ["blocksNotInTheList"] = Arr(check.OtherBlocks.Select(Tally)),
        };
        if (unit is not null) result["unit"] = unit;
        if (check.Items.Any(i => i.Status == CheckStatus.NotMapped))
            result["notMappedNote"] = "Items marked notMapped were not checked: pass their 'blocks' (names from this reply or autocad_list_blocks) or 'openings', or add them to 'items' in the factory rules.";
        return Notes(result, takeoff, drawing, layout?.Warnings);
    }

    private static (Takeoff, WallLayout?, JsonObject?) Read(JsonObject p, IPrefabDrawing drawing, PrefabRules? rules)
    {
        string? handle = p.Str("outlineHandle");
        var region = p.Array("region");
        if (string.IsNullOrWhiteSpace(handle) == (region is null)) throw new BridgeException("Pass either outlineHandle or region.");

        double stack = p.Double("stackTolerance") ?? 50;
        if (region is not null)
        {
            if (region.Count != 4) throw new BridgeException("'region' must be [minX, minY, maxX, maxY] in drawing units.");
            double At(int i) => Params.ToDouble(region[i] ?? throw new BridgeException("'region' must hold four numbers."), $"region[{i}]") * drawing.MmPerUnit;
            var box = new Box(Math.Min(At(0), At(2)), Math.Min(At(1), At(3)), Math.Max(At(0), At(2)), Math.Max(At(1), At(3)));
            return (Prefab.Takeoff.Count(drawing.Blocks(), box, stack), null, null);
        }

        var outline = drawing.Outline(handle!);
        double margin = p.Double("margin") ?? 1500;
        var around = new Box(outline.Min(c => c.X) - margin, outline.Min(c => c.Y) - margin, outline.Max(c => c.X) + margin, outline.Max(c => c.Y) + margin);
        var blocks = drawing.Blocks();
        var unit = new JsonObject
        {
            ["length"] = Math.Round(outline.Max(c => c.X) - outline.Min(c => c.X), 1),
            ["width"] = Math.Round(outline.Max(c => c.Y) - outline.Min(c => c.Y), 1),
            ["sizeUnits"] = "mm",
        };

        WallLayout? layout = null;
        if (p.Str("wallLayer") is { Length: > 0 } wallLayer)
        {
            // The wall thickness comes from the rules, so here they are needed.
            rules ??= PrefabRules.Load();
            layout = Layout(p, drawing, rules, rules.System(p.Str("panelSystem")), outline, wallLayer, blocks);
            unit["length"] = layout.Size.Length;
            unit["width"] = layout.Size.Width;
            unit["windows"] = layout.WindowCount;
            unit["doors"] = layout.DoorCount;
            unit["walls"] = Arr(layout.Walls.Select(Describe));
        }
        return (Prefab.Takeoff.Count(blocks, around, stack), layout, unit);
    }

    private static WallLayout Layout(JsonObject p, IPrefabDrawing drawing, PrefabRules rules, PanelSystem system,
        IReadOnlyList<Pt> outline, string wallLayer, IReadOnlyList<BlockItem> blocks)
    {
        IReadOnlyList<string> doorNames = p.Strings("doorBlocks");
        if (doorNames.Count == 0) doorNames = rules.DoorBlocks;
        var doors = blocks.Where(b => !b.Hidden && doorNames.Contains(b.Name, StringComparer.OrdinalIgnoreCase)).Select(b => b.Extents).ToList();
        return WallLayout.Create(outline, drawing.Lines(wallLayer), doors, system.Thickness);
    }

    private static JsonObject Describe(Wall wall) => new()
    {
        ["wall"] = wall.Name,
        ["length"] = wall.Length,
        ["openings"] = Arr(wall.Openings.Select(o => new JsonObject { ["id"] = o.Id, ["kind"] = Camel(o.Kind.ToString()), ["from"] = o.From, ["to"] = o.To })),
    };

    private static JsonObject Tally(BlockTally b)
    {
        var o = new JsonObject { ["name"] = b.Name, ["count"] = b.Count, ["layers"] = Strings(b.Layers) };
        if (b.StackedHandles.Count > 0) o["stackedHandles"] = Strings(b.StackedHandles.Take(MaxListed));
        return o;
    }

    private static JsonObject Notes(JsonObject result, Takeoff takeoff, IPrefabDrawing drawing, IEnumerable<string>? more)
    {
        if (takeoff.HiddenCount > 0) result["hiddenBlocksNotCounted"] = takeoff.HiddenCount;
        if (takeoff.Blocks.Any(b => b.StackedHandles.Count > 0))
            result["stackedNote"] = "Blocks drawn on top of a twin (stackedHandles) are left out of the count.";
        return Warn(result, drawing.Warnings.Concat(more ?? Array.Empty<string>()));
    }

    // ---------------------------------------------------------------- panels

    public static JsonObject RegisterPanels(JsonObject p, IPrefabDrawing drawing)
    {
        string unitId = p.ReqStr("unitId").Trim();
        if (unitId.Length == 0) throw new BridgeException("Missing required parameter 'unitId'.");
        var rules = PrefabRules.Load();
        var system = rules.System(p.Str("panelSystem"));
        if (p.Str("leftover") is { Length: > 0 } leftover) system = system with { Leftover = PrefabRules.ParseLeftover(leftover) };
        if (p.Str("extFinish") is { Length: > 0 } ext) system = system with { ExtFinish = ext };
        if (p.Str("intFinish") is { Length: > 0 } inside) system = system with { IntFinish = inside };

        var existing = drawing.Panels().Where(r => Same(r.UnitId, unitId)).ToList();
        if (existing.FirstOrDefault(r => r.IsIssued) is { } issued)
            throw new BridgeException($"Unit '{unitId}' has issued panels (mark {issued.Mark}, status {issued.Status}), so its panels are not replaced. Nothing was changed.");
        if (existing.Count > 0 && !p.Bool("replace", false))
            throw new BridgeException($"Unit '{unitId}' already has {existing.Count} panels. Pass replace: true to erase them and set them out again. Nothing was changed.");

        var layout = Layout(p, drawing, rules, system, drawing.Outline(p.ReqStr("outlineHandle")), p.ReqStr("wallLayer"), drawing.Blocks());
        var plan = PanelPlan.Create(layout, system);
        string strips = string.Join(", ", plan.Leftovers.Select(l => $"wall {l.Wall}: {l.Width.ToString("0.#", CultureInfo.InvariantCulture)} mm"));
        if (!plan.Resolved && !DryRun.Requested(p))
            throw new BridgeException($"The walls do not divide into full panels ({strips}). Ask the user what the factory does, then pass leftover: " +
                                      "'narrowPanel' (one narrower panel at the end) or 'widenLast' (the last panel takes the strip). Nothing was changed.");

        foreach (var old in existing) drawing.Erase(old.Handle);
        var records = plan.Panels.Select(panel => (Panel: panel, Record: PanelRecord.From(panel, system, unitId))).ToList();
        foreach (var (panel, record) in records) drawing.AddPanel(record, panel.Centre, panel.Angle, rules.Layer);

        var findings = PanelCheck.Run(records.Select(r => r.Record).ToList(), _ => system)
            // Marks come later, and a strip that is still undecided is reported on its own.
            .Where(f => f.Rule is not ("no-mark" or "gap")).Select(f => f.Message);
        var result = new JsonObject
        {
            ["unitId"] = unitId,
            ["panelSystem"] = system.Name,
            ["panels"] = plan.Panels.Count,
            ["cornerPieces"] = plan.CornerCount,
            ["windows"] = layout.WindowCount,
            ["doors"] = layout.DoorCount,
            ["length"] = layout.Size.Length,
            ["width"] = layout.Size.Width,
            ["sizeUnits"] = "mm",
            ["walls"] = Arr(layout.Walls.Select(w =>
            {
                var o = Describe(w);
                o["panelWidths"] = new JsonArray(plan.Panels.Where(x => x.Wall == w.Name).Select(x => (JsonNode?)x.Width).ToArray());
                return o;
            })),
            ["layer"] = rules.Layer,
        };
        if (existing.Count > 0) result["replaced"] = existing.Count;
        if (plan.Leftovers.Count > 0) result["leftoverStrips"] = strips;
        if (!plan.Resolved) result["needsDecision"] = true;
        AddRules(result, rules);
        return Warn(result, drawing.Warnings.Concat(plan.Warnings).Concat(findings));
    }

    public static JsonObject ListPanels(JsonObject p, IPrefabDrawing drawing) =>
        Warn(Paging.Page(p, "panels", PanelRecord.InOrder(OfUnit(p, drawing)).ToList(), Panel, 100), drawing.Warnings);

    private static JsonNode? Panel(PanelRecord r)
    {
        var o = new JsonObject { ["handle"] = r.Handle };
        foreach (var pair in r.ToAttributes())
            if (pair.Value.Length > 0) o[pair.Key] = pair.Value;
        if (r.Problems.Count > 0) o["problems"] = Strings(r.Problems);
        return o;
    }

    public static JsonObject Validate(JsonObject p, IPrefabDrawing drawing)
    {
        var rules = PrefabRules.Load();
        // A mark must be right across the whole drawing, so all panels are checked and the reply is narrowed afterwards.
        var chosen = new HashSet<string>(OfUnit(p, drawing).Select(r => r.Handle));
        var findings = PanelCheck.Run(drawing.Panels(), rules.Find).Where(f => chosen.Contains(f.Handle)).ToList();
        var byRule = new JsonObject();
        foreach (var rule in findings.GroupBy(f => f.Rule).OrderBy(g => g.Key, StringComparer.Ordinal)) byRule[rule.Key] = rule.Count();
        var result = new JsonObject
        {
            ["panelsChecked"] = chosen.Count,
            ["findings"] = findings.Count,
            ["byRule"] = byRule,
            ["list"] = Arr(findings.Take(MaxListed).Select(f => new JsonObject { ["rule"] = f.Rule, ["handle"] = f.Handle, ["mark"] = f.Mark, ["message"] = f.Message })),
        };
        if (findings.Count > MaxListed) result["listNote"] = $"The first {MaxListed} findings are listed.";
        AddRules(result, rules);
        return Warn(result, drawing.Warnings);
    }

    /// <summary>Always the whole drawing: one mark must mean one panel in every unit.</summary>
    public static JsonObject Number(JsonObject p, IPrefabDrawing drawing)
    {
        var rules = PrefabRules.Load();
        var panels = drawing.Panels();
        if (panels.Count == 0) throw NoPanels();
        var numbering = Numbering.Create(panels, rules.MarkPrefix, rules.MarkDigits);
        foreach (var change in numbering.Changes) drawing.SetMark(change.Handle, change.New);
        var result = new JsonObject
        {
            ["panels"] = panels.Count,
            ["panelTypes"] = numbering.TypeCount,
            ["changed"] = numbering.Changes.Count,
            ["issuedKept"] = numbering.IssuedKept,
            ["changes"] = Arr(numbering.Changes.Take(MaxListed).Select(c => new JsonObject { ["handle"] = c.Handle, ["old"] = c.Old, ["new"] = c.New })),
        };
        if (numbering.Changes.Count > MaxListed) result["changesNote"] = $"The first {MaxListed} changes are listed.";
        AddRules(result, rules);
        return Warn(result, drawing.Warnings);
    }

    public static JsonObject Quantities(JsonObject p, IPrefabDrawing drawing)
    {
        var list = PanelQuantities.Create(OfUnit(p, drawing));
        static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        return Warn(new JsonObject
        {
            ["panels"] = list.PanelCount,
            ["panelTypes"] = list.Rows.Count,
            ["areaM2"] = list.Area,
            ["weightKg"] = list.Weight is double w ? JsonValue.Create(w) : null,
            ["windows"] = list.Windows,
            ["doors"] = list.Doors,
            ["note"] = "Areas and weights are gross: openings are not deducted. Openings are measured from the left edge of the panel, seen from outside." +
                       (list.Weight is null ? " No total weight: the factory rules have no weightPerM2 for some panels." : ""),
            // Ready for autocad_create_table.
            ["table"] = new JsonObject
            {
                ["headers"] = Strings(new[] { "Mark", "Qty", "Width", "Height", "Thickness", "Openings", "Area m2", "Weight kg" }),
                ["rows"] = new JsonArray(list.Rows.Select(r => (JsonNode?)Strings(new[]
                {
                    r.Mark, r.Count.ToString(CultureInfo.InvariantCulture), N(r.Width), N(r.Height), N(r.Thickness), r.Openings, N(r.Area),
                    r.Weight is double kg ? N(kg) : "",
                })).ToArray()),
            },
        }, drawing.Warnings);
    }

    private static List<PanelRecord> OfUnit(JsonObject p, IPrefabDrawing drawing)
    {
        string? unit = p.Str("unitId")?.Trim();
        var panels = drawing.Panels().Where(r => string.IsNullOrEmpty(unit) || Same(r.UnitId, unit!)).ToList();
        return panels.Count > 0 ? panels : throw NoPanels(unit);
    }

    private static BridgeException NoPanels(string? unit = null) => new(string.IsNullOrEmpty(unit)
        ? "The drawing has no panels yet. Set them out with autocad_prefab_register_panels."
        : $"Unit '{unit}' has no panels.");

    // ---------------------------------------------------------------- helpers

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void AddRules(JsonObject result, PrefabRules rules)
    {
        result["rulesVersion"] = rules.Version;
        if (rules.ApprovedBy.Length > 0) result["rulesApprovedBy"] = rules.ApprovedBy;
        else result["rulesNote"] = "The factory rules name nobody who approved them ('approvedBy'); do not send results to the factory yet.";
    }

    private static JsonObject Warn(JsonObject result, IEnumerable<string> warnings)
    {
        var all = warnings.Distinct().ToList();
        if (all.Count > 0) result["warnings"] = Strings(all.Take(MaxListed));
        return result;
    }

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name.Substring(1);
    private static JsonArray Strings(IEnumerable<string> items) => new(items.Select(s => (JsonNode?)s).ToArray());
    private static JsonArray Arr(IEnumerable<JsonObject> items) => new(items.Select(i => (JsonNode?)i).ToArray());
}
