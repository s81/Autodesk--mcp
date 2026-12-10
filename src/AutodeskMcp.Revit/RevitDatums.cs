using System;
using System.Collections.Generic;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.Revit.DB;

namespace AutodeskMcp.Revit;

/// <summary>Creates levels, grids and rooms. Each call is one transaction: everything is created or nothing.</summary>
internal static class RevitDatums
{
    private const int MaxBatch = 500;

    private static void RequireProject(Document doc)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("This can only be done in a project document.");
    }

    private static JsonArray Specs(JsonObject p, string name, out List<JsonObject> specs)
    {
        var array = p.ReqArray(name);
        if (array.Count == 0) throw new BridgeException($"'{name}' is empty.");
        if (array.Count > MaxBatch) throw new BridgeException($"At most {MaxBatch} items per call; got {array.Count}.");
        specs = array.Select((n, i) => Params.Obj(n, $"{name}[{i}]")).ToList();
        return array;
    }

    private static HashSet<string> Names<T>(Document doc) where T : Element =>
        new(new FilteredElementCollector(doc).OfClass(typeof(T)).Select(e => e.Name), StringComparer.OrdinalIgnoreCase);

    private static string? CheckedName(JsonObject spec, string at, HashSet<string> taken)
    {
        if (spec.Str("name") is not { Length: > 0 } name) return null;
        name = name.Trim();
        if (name.Length == 0) return null;
        if (!taken.Add(name)) throw new BridgeException($"{at}: the name '{name}' is already used.");
        return name;
    }

    // ---------------------------------------------------------------- levels

    public static JsonNode CreateLevels(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        bool createPlans = p.Bool("createFloorPlans", false);
        Specs(p, "levels", out var specs);

        var taken = Names<Level>(doc);
        var planned = new List<(double Feet, string? Name)>();
        for (int i = 0; i < specs.Count; i++)
        {
            string at = $"levels[{i}]";
            double feet = UnitUtils.ConvertToInternalUnits(specs[i].ReqDouble("elevation"), unit);
            planned.Add((feet, CheckedName(specs[i], at, taken)));
        }

        ElementId? planType = null;
        if (createPlans)
        {
            planType = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                .FirstOrDefault(t => t.ViewFamily == ViewFamily.FloorPlan)?.Id
                ?? throw new BridgeException("The project has no floor plan view type, so floor plans cannot be created.");
        }

        return RevitTransactions.Run(doc, "MCP: Create levels", () =>
        {
            var created = new JsonArray();
            foreach (var (feet, name) in planned)
            {
                var level = Level.Create(doc, feet);
                if (name is not null) level.Name = name;

                var item = new JsonObject
                {
                    ["id"] = level.Id.IdValue(),
                    ["name"] = level.Name,
                    ["elevationFeet"] = RevitJson.R(level.Elevation),
                };
                if (planType is not null)
                    item["floorPlanViewId"] = ViewPlan.Create(doc, planType, level.Id).Id.IdValue();
                created.Add(item);
            }
            return new JsonObject { ["created"] = created, ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()) };
        });
    }

    // ---------------------------------------------------------------- grids

    public static JsonNode CreateGrids(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        double tolerance = RevitDispatcher.Current.Application.ShortCurveTolerance;
        Specs(p, "grids", out var specs);

        var taken = Names<Grid>(doc);
        var planned = new List<(Line Line, string? Name)>();
        for (int i = 0; i < specs.Count; i++)
        {
            string at = $"grids[{i}]";
            var s = Params.Point(specs[i]["start"], $"{at}.start");
            var e = Params.Point(specs[i]["end"], $"{at}.end");
            var start = new XYZ(ToFt(s[0]), ToFt(s[1]), 0);
            var end = new XYZ(ToFt(e[0]), ToFt(e[1]), 0);
            if (start.DistanceTo(end) <= tolerance) throw new BridgeException($"{at} is too short.");
            planned.Add((Line.CreateBound(start, end), CheckedName(specs[i], at, taken)));
        }

        return RevitTransactions.Run(doc, "MCP: Create grids", () =>
        {
            var created = new JsonArray();
            foreach (var (line, name) in planned)
            {
                var grid = Grid.Create(doc, line);
                if (name is not null) grid.Name = name;
                created.Add(new JsonObject { ["id"] = grid.Id.IdValue(), ["name"] = grid.Name });
            }
            return new JsonObject { ["created"] = created, ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()) };
        });
    }

    // ---------------------------------------------------------------- rooms

    public static JsonNode CreateRooms(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var level = doc.GetElement(RevitCompat.ToElementId(p.ReqLong("levelId"))) as Level
                    ?? throw new BridgeException("levelId is not a Level.");
        bool fillLevel = p.Bool("fillLevel", false);
        var specArray = p.Array("rooms");
        bool hasRooms = specArray is { Count: > 0 };
        if (!fillLevel && !hasRooms) throw new BridgeException("Give 'rooms' (points inside closed boundaries), or set fillLevel to true.");

        List<JsonObject> specs = new();
        double unitScale = 1;
        ForgeTypeId? unit = null;
        if (hasRooms)
        {
            unit = RevitCommands.LengthUnit(p.ReqStr("units"));
            unitScale = UnitUtils.ConvertToInternalUnits(1, unit);
            Specs(p, "rooms", out specs);
        }

        return RevitTransactions.Run(doc, "MCP: Create rooms", () =>
        {
            var created = new JsonArray();

            int skipped = 0;
            if (fillLevel)
            {
                var made = doc.Create.NewRooms2(level).ToList();
                doc.Regenerate();
                foreach (var id in made)
                {
                    // Revit also makes a room for a region that already has one; it has no area ("Redundant Room"). Drop those.
                    if (doc.GetElement(id) is Autodesk.Revit.DB.Architecture.Room { Area: > 0 } room)
                        created.Add(Describe(room, "fillLevel"));
                    else
                    {
                        doc.Delete(id);
                        skipped++;
                    }
                }
            }

            for (int i = 0; i < specs.Count; i++)
            {
                string at = $"rooms[{i}]";
                var point = Params.Point(specs[i]["point"], $"{at}.point");
                var room = doc.Create.NewRoom(level, new UV(point[0] * unitScale, point[1] * unitScale));
                if (room is null || room.Area <= 0)
                    throw new BridgeException($"{at}: the point is not inside a closed boundary on level '{level.Name}', or a room already fills it. " +
                                              "Nothing was created.");
                if (specs[i].Str("name") is { Length: > 0 } name) room.Name = name;
                if (specs[i].Str("number") is { Length: > 0 } number) room.Number = number;
                created.Add(Describe(room, at));
            }

            var result = new JsonObject
            {
                ["created"] = created,
                ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()),
                ["note"] = "Rooms are created in the phase of the active view.",
            };
            if (fillLevel) result["fillLevelSkipped"] = skipped;
            if (skipped > 0)
                result["fillLevelNote"] = $"{skipped} region(s) were skipped because they already have a room or are not closed; Revit's empty rooms for them were removed.";
            return result;
        });
    }

    private static JsonNode Describe(Autodesk.Revit.DB.Architecture.Room? room, string source)
    {
        if (room is null) throw new BridgeException($"{source}: Revit did not return a room.");
        return new JsonObject
        {
            ["id"] = room.Id.IdValue(),
            ["name"] = room.Name,
            ["number"] = room.Number,
            ["areaSquareFeet"] = RevitJson.R(room.Area),
            ["from"] = source,
        };
    }
}
