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
using Autodesk.Revit.DB.Structure;

namespace AutodeskMcp.Revit;

/// <summary>
/// Places loaded family types (furniture, doors, windows, columns and other point-based families) on a level.
/// All instances are created in one transaction, or none are.
/// </summary>
internal static class RevitInstances
{
    private const int MaxBatch = 500;

    private sealed class Plan
    {
        public int Index;
        public FamilySymbol Symbol = null!;
        public double[] Point = null!;
        public double RotationDegrees;
        public long? HostId;
        public bool Hosted;
    }

    public static JsonNode Create(Document doc, JsonObject p)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("Family instances can only be placed in a project document.");

        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        var level = doc.GetElement(RevitCompat.ToElementId(p.ReqLong("levelId"))) as Level
                    ?? throw new BridgeException("levelId is not a Level.");
        double maxHost = p.Double("maxHostDistance") is double m
            ? ToFt(m)
            : UnitUtils.ConvertToInternalUnits(0.5, UnitTypeId.Meters);
        if (maxHost <= 0) throw new BridgeException("maxHostDistance must be positive.");

        var array = p.ReqArray("instances");
        if (array.Count == 0) throw new BridgeException("'instances' is empty.");
        if (array.Count > MaxBatch) throw new BridgeException($"At most {MaxBatch} instances per call; got {array.Count}.");

        // Every item is checked before anything is created.
        var plans = new List<Plan>();
        for (int i = 0; i < array.Count; i++)
        {
            string at = $"instances[{i}]";
            var spec = Params.Obj(array[i], at);
            long typeId = spec.ReqLong("familyTypeId");
            var symbol = doc.GetElement(RevitCompat.ToElementId(typeId)) as FamilySymbol
                         ?? throw new BridgeException($"{at}: familyTypeId {typeId} is not a family type (see revit_list_families).");

            var placement = symbol.Family.FamilyPlacementType;
            bool hosted = placement == FamilyPlacementType.OneLevelBasedHosted;
            // Structural columns report TwoLevelsBased (base and top level) but are placed by a point and a base level.
            bool column = IsStructuralColumn(symbol);
            if (placement != FamilyPlacementType.OneLevelBased && !hosted && !(column && placement == FamilyPlacementType.TwoLevelsBased))
                throw new BridgeException($"{at}: '{symbol.Family.Name}' is placed as {placement}, which this tool does not cover. " +
                                          "It places point-based families on a level (furniture, structural columns, equipment) and doors or windows in walls. " +
                                          "Use revit_execute_csharp for the rest.");

            var point = Params.Point(spec["point"], $"{at}.point");
            double rotation = spec.Double("rotation") ?? 0;
            if (hosted && spec["rotation"] is not null)
                throw new BridgeException($"{at}: a door or window takes its direction from the wall; remove 'rotation'.");

            plans.Add(new Plan
            {
                Index = i,
                Symbol = symbol,
                Point = new[] { ToFt(point[0]), ToFt(point[1]), ToFt(point[2]) },
                RotationDegrees = rotation,
                HostId = spec.Long("hostId"),
                Hosted = hosted,
            });
        }

        List<(Wall Wall, Curve Curve)>? walls = null;
        return RevitTransactions.Run(doc, "MCP: Create family instances", () =>
        {
            var created = new JsonArray();
            foreach (var plan in plans)
            {
                string at = $"instances[{plan.Index}]";
                var symbol = plan.Symbol;
                if (!symbol.IsActive)
                {
                    symbol.Activate();
                    doc.Regenerate();
                }

                FamilyInstance instance;
                long? hostId = null;
                if (plan.Hosted)
                {
                    walls ??= new FilteredElementCollector(doc).OfClass(typeof(Wall)).Cast<Wall>()
                        .Where(w => w.LevelId == level.Id && w.Location is LocationCurve)
                        .Select(w => (Wall: w, Curve: ((LocationCurve)w.Location).Curve)).ToList();

                    var (wall, location) = FindHost(doc, plan, walls, maxHost, at);
                    hostId = wall.Id.IdValue();
                    instance = doc.Create.NewFamilyInstance(location, symbol, wall, level, StructuralType.NonStructural);
                }
                else
                {
                    var location = new XYZ(plan.Point[0], plan.Point[1], level.Elevation + plan.Point[2]);
                    var structural = IsStructuralColumn(symbol) ? StructuralType.Column : StructuralType.NonStructural;
                    instance = doc.Create.NewFamilyInstance(location, symbol, level, structural);

                    if (Math.Abs(plan.RotationDegrees) > 1e-9)
                    {
                        var axis = Line.CreateBound(location, location + XYZ.BasisZ);
                        ElementTransformUtils.RotateElement(doc, instance.Id, axis, plan.RotationDegrees * Math.PI / 180.0);
                    }
                }

                var item = new JsonObject
                {
                    ["id"] = instance.Id.IdValue(),
                    ["family"] = symbol.Family.Name,
                    ["type"] = symbol.Name,
                    ["category"] = symbol.Category?.Name,
                };
                if (hostId is long h) item["hostId"] = h;
                created.Add(item);
            }

            return new JsonObject
            {
                ["created"] = created,
                ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()),
            };
        });
    }

    private static bool IsStructuralColumn(FamilySymbol symbol) =>
        symbol.Category is { } c && c.Id.IdValue() == new ElementId(BuiltInCategory.OST_StructuralColumns).IdValue();

    private static (Wall Wall, XYZ Location) FindHost(Document doc, Plan plan, List<(Wall Wall, Curve Curve)> walls, double maxHost, string at)
    {
        if (plan.HostId is long id)
        {
            var wall = doc.GetElement(RevitCompat.ToElementId(id)) as Wall
                       ?? throw new BridgeException($"{at}: hostId {id} is not a wall. Only walls are supported as hosts.");
            if (wall.Location is not LocationCurve lc)
                throw new BridgeException($"{at}: wall {id} has no location line, so nothing can be placed in it.");
            var snapped = Snap(lc.Curve, plan.Point);
            if (snapped.Distance > maxHost)
                throw new BridgeException($"{at}: the point is {Millimeters(snapped.Distance)} mm from wall {id}; move it closer or raise maxHostDistance.");
            return (wall, snapped.Point);
        }

        var best = walls.Select(w => (w.Wall, Hit: Snap(w.Curve, plan.Point))).OrderBy(w => w.Hit.Distance).FirstOrDefault();
        if (best.Wall is null || best.Hit.Distance > maxHost)
            throw new BridgeException($"{at}: no wall on this level within {Millimeters(maxHost)} mm of the point. " +
                                      "Give hostId, move the point onto a wall, or raise maxHostDistance.");
        return (best.Wall, best.Hit.Point);
    }

    private static (XYZ Point, double Distance) Snap(Curve curve, double[] point)
    {
        // Compare in plan: the wall's location line is at its base height, the clicked point is not.
        double z = curve.GetEndPoint(0).Z;
        var flat = new XYZ(point[0], point[1], z);
        var hit = curve.Project(flat);
        return hit is null ? (flat, double.MaxValue) : (hit.XYZPoint, hit.Distance);
    }

    private static long Millimeters(double feet) => (long)Math.Round(UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Millimeters));
}
