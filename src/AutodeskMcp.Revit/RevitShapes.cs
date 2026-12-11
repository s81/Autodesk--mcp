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

/// <summary>Floors, footprint roofs and beams. Each call is one transaction: everything is created or nothing.</summary>
internal static class RevitShapes
{
    private const int MaxBatch = 200;
    private const int MaxCorners = 200;

    private static void RequireProject(Document doc)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("This can only be done in a project document.");
    }

    private static Level LevelOf(Document doc, JsonObject p) =>
        doc.GetElement(RevitCompat.ToElementId(p.ReqLong("levelId"))) as Level ?? throw new BridgeException("levelId is not a Level.");

    private static List<JsonObject> Specs(JsonObject p, string name)
    {
        var array = p.ReqArray(name);
        if (array.Count == 0) throw new BridgeException($"'{name}' is empty.");
        if (array.Count > MaxBatch) throw new BridgeException($"At most {MaxBatch} items per call; got {array.Count}.");
        return array.Select((n, i) => Params.Obj(n, $"{name}[{i}]")).ToList();
    }

    private static T TypeOf<T>(Document doc, long? id, ElementTypeGroup group, string at, string what) where T : ElementType
    {
        var typeId = id is long v ? RevitCompat.ToElementId(v) : doc.GetDefaultElementTypeId(group);
        return doc.GetElement(typeId) as T
               ?? throw new BridgeException(id is null
                   ? $"{at}: the project has no default {what}; pass its id."
                   : $"{at}: {id} is not a {what} (see revit_list_elements with typesOnly).");
    }

    // ---------------------------------------------------------------- boundaries

    /// <summary>A closed polygon from corner points, in feet. The closing edge is added; a repeated first point is dropped.</summary>
    private static List<XYZ> Polygon(JsonObject spec, string at, double toFt, double tolerance, double z)
    {
        var array = spec["boundary"] as JsonArray ?? throw new BridgeException($"{at}.boundary must be an array of [x, y] corners.");
        var corners = array.Select((n, i) =>
        {
            var pt = Params.Point(n, $"{at}.boundary[{i}]");
            return new XYZ(pt[0] * toFt, pt[1] * toFt, z);
        }).ToList();

        if (corners.Count > 1 && corners[0].DistanceTo(corners[corners.Count - 1]) <= tolerance) corners.RemoveAt(corners.Count - 1);
        if (corners.Count < 3) throw new BridgeException($"{at}.boundary needs at least 3 different corners.");
        if (corners.Count > MaxCorners) throw new BridgeException($"{at}.boundary has {corners.Count} corners; the limit is {MaxCorners}.");

        for (int i = 0; i < corners.Count; i++)
        {
            var next = corners[(i + 1) % corners.Count];
            if (corners[i].DistanceTo(next) <= tolerance)
                throw new BridgeException($"{at}.boundary: corners {i} and {(i + 1) % corners.Count} are the same point or too close together.");
        }
        CheckSimple(corners, at);
        return corners;
    }

    /// <summary>Rejects a boundary that crosses itself; Revit's own message for this is unhelpful.</summary>
    private static void CheckSimple(List<XYZ> c, string at)
    {
        int n = c.Count;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (j == i + 1 || (i == 0 && j == n - 1)) continue; // edges that share a corner
                if (Cross(c[i], c[(i + 1) % n], c[j], c[(j + 1) % n]))
                    throw new BridgeException($"{at}.boundary crosses itself (edge {i} and edge {j}).");
            }
    }

    private static bool Cross(XYZ a, XYZ b, XYZ c, XYZ d)
    {
        double D(XYZ p, XYZ q, XYZ r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        double d1 = D(a, b, c), d2 = D(a, b, d), d3 = D(c, d, a), d4 = D(c, d, b);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    private static List<Line> Edges(List<XYZ> corners) =>
        corners.Select((p, i) => Line.CreateBound(p, corners[(i + 1) % corners.Count])).ToList();

    private static JsonObject Result(JsonArray created) => new()
    {
        ["created"] = created,
        ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()),
    };

    private static void SetOffset(Element element, BuiltInParameter parameter, double feet, string at)
    {
        if (Math.Abs(feet) < 1e-9) return;
        var p = element.get_Parameter(parameter);
        if (p is null || p.IsReadOnly || !p.Set(feet)) throw new BridgeException($"{at}: Revit would not set the height above the level.");
    }

    // ---------------------------------------------------------------- floors

    public static JsonNode CreateFloors(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var level = LevelOf(doc, p);
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        double tolerance = RevitDispatcher.Current.Application.ShortCurveTolerance;
        double offset = ToFt(p.Double("heightOffset") ?? 0);
        bool structural = p.Bool("structural", false);
        var specs = Specs(p, "floors");

        var plans = new List<(string At, List<XYZ> Corners, FloorType Type)>();
        for (int i = 0; i < specs.Count; i++)
        {
            string at = $"floors[{i}]";
            var type = TypeOf<FloorType>(doc, specs[i].Long("floorTypeId"), ElementTypeGroup.FloorType, at, "floor type");
            plans.Add((at, Polygon(specs[i], at, ToFt(1), tolerance, level.Elevation), type));
        }

        return RevitTransactions.Run(doc, "MCP: Create floors", () =>
        {
            var created = new JsonArray();
            foreach (var (at, corners, type) in plans)
            {
                var loop = CurveLoop.Create(Edges(corners).Cast<Curve>().ToList());
                Floor floor;
                try
                {
                    floor = Floor.Create(doc, new List<CurveLoop> { loop }, type.Id, level.Id);
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new BridgeException($"{at}: Revit could not create the floor: {ex.Message}");
                }
                if (structural) floor.get_Parameter(BuiltInParameter.FLOOR_PARAM_IS_STRUCTURAL)?.Set(1);
                SetOffset(floor, BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM, offset, at);
                doc.Regenerate(); // the area is only computed after a regeneration
                created.Add(new JsonObject
                {
                    ["id"] = floor.Id.IdValue(),
                    ["type"] = type.Name,
                    ["areaSquareFeet"] = RevitJson.R(floor.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED)?.AsDouble() ?? 0),
                });
            }
            return Result(created);
        });
    }

    // ---------------------------------------------------------------- roofs

    public static JsonNode CreateRoofs(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var level = LevelOf(doc, p);
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        double tolerance = RevitDispatcher.Current.Application.ShortCurveTolerance;
        double offset = ToFt(p.Double("heightOffset") ?? 0);
        double slopeDegrees = p.Double("slope") ?? 0;
        if (slopeDegrees < 0 || slopeDegrees >= 90) throw new BridgeException("slope must be at least 0 and less than 90 degrees.");
        var specs = Specs(p, "roofs");

        var plans = new List<(string At, List<XYZ> Corners, RoofType Type, double Slope)>();
        for (int i = 0; i < specs.Count; i++)
        {
            string at = $"roofs[{i}]";
            var type = TypeOf<RoofType>(doc, specs[i].Long("roofTypeId"), ElementTypeGroup.RoofType, at, "roof type");
            double slope = specs[i].Double("slope") ?? slopeDegrees;
            if (slope < 0 || slope >= 90) throw new BridgeException($"{at}: slope must be at least 0 and less than 90 degrees.");
            plans.Add((at, Polygon(specs[i], at, ToFt(1), tolerance, level.Elevation), type, slope));
        }

        return RevitTransactions.Run(doc, "MCP: Create roofs", () =>
        {
            var created = new JsonArray();
            foreach (var (at, corners, type, slope) in plans)
            {
                var footprint = new CurveArray();
                foreach (var edge in Edges(corners)) footprint.Append(edge);

                FootPrintRoof roof;
                var mapping = new ModelCurveArray();
                try
                {
                    roof = doc.Create.NewFootPrintRoof(footprint, level, type, out mapping);
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new BridgeException($"{at}: Revit could not create the roof: {ex.Message}");
                }

                // Every edge slopes by the same angle; 0 gives a flat roof.
                foreach (ModelCurve edge in mapping)
                {
                    roof.set_DefinesSlope(edge, slope > 0);
                    if (slope > 0) roof.set_SlopeAngle(edge, Math.Tan(slope * Math.PI / 180.0));
                }
                SetOffset(roof, BuiltInParameter.ROOF_LEVEL_OFFSET_PARAM, offset, at);
                created.Add(new JsonObject { ["id"] = roof.Id.IdValue(), ["type"] = type.Name, ["slopeDegrees"] = RevitJson.R(slope) });
            }
            return Result(created);
        });
    }

    // ---------------------------------------------------------------- beams

    public static JsonNode CreateBeams(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var level = LevelOf(doc, p);
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        double tolerance = RevitDispatcher.Current.Application.ShortCurveTolerance;
        var specs = Specs(p, "beams");

        var plans = new List<(string At, FamilySymbol Symbol, Line Line)>();
        for (int i = 0; i < specs.Count; i++)
        {
            string at = $"beams[{i}]";
            long typeId = specs[i].ReqLong("familyTypeId");
            var symbol = doc.GetElement(RevitCompat.ToElementId(typeId)) as FamilySymbol
                         ?? throw new BridgeException($"{at}: familyTypeId {typeId} is not a family type (see revit_list_families).");
            // Beams and braces report CurveDrivenStructural; other line-placed families report CurveBased.
            var placement = symbol.Family.FamilyPlacementType;
            if ((placement != FamilyPlacementType.CurveDrivenStructural && placement != FamilyPlacementType.CurveBased) ||
                symbol.Category is null || symbol.Category.Id.IdValue() != new ElementId(BuiltInCategory.OST_StructuralFraming).IdValue())
                throw new BridgeException($"{at}: '{symbol.Family.Name}' is not a structural framing family placed along a line. " +
                                          "Load one (for example a beam family) with revit_load_families.");

            var s = Params.Point(specs[i]["start"], $"{at}.start");
            var e = Params.Point(specs[i]["end"], $"{at}.end");
            var start = new XYZ(ToFt(s[0]), ToFt(s[1]), level.Elevation + ToFt(s[2]));
            var end = new XYZ(ToFt(e[0]), ToFt(e[1]), level.Elevation + ToFt(e[2]));
            if (start.DistanceTo(end) <= tolerance) throw new BridgeException($"{at} is too short.");
            plans.Add((at, symbol, Line.CreateBound(start, end)));
        }

        return RevitTransactions.Run(doc, "MCP: Create beams", () =>
        {
            var created = new JsonArray();
            foreach (var (at, symbol, line) in plans)
            {
                if (!symbol.IsActive)
                {
                    symbol.Activate();
                    doc.Regenerate();
                }
                FamilyInstance beam;
                try
                {
                    beam = doc.Create.NewFamilyInstance(line, symbol, level, StructuralType.Beam);
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new BridgeException($"{at}: Revit could not create the beam: {ex.Message}");
                }
                created.Add(new JsonObject { ["id"] = beam.Id.IdValue(), ["family"] = symbol.Family.Name, ["type"] = symbol.Name });
            }
            return Result(created);
        });
    }
}
