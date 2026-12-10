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

/// <summary>
/// Linear dimensions in plan views. The caller gives the dimension line (two points) and the elements to measure between;
/// Revit measures along that line. All dimensions are created in one transaction, or none are.
/// </summary>
internal static class RevitDimensions
{
    private const int MaxBatch = 100;
    private const int MaxReferences = 50;

    private sealed class Plan
    {
        public string At = "";
        public Line Line = null!;
        public List<(long Id, string? Side)> Refs = new();
    }

    public static JsonNode Create(Document doc, JsonObject p)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("Dimensions can only be created in a project document here.");

        var view = doc.GetElement(RevitCompat.ToElementId(p.ReqLong("viewId"))) as View
                   ?? throw new BridgeException("viewId is not a view.");
        if (view is not ViewPlan plan || view.IsTemplate)
            throw new BridgeException($"'{view.Name}' is not a plan view. Dimensions are supported in floor, ceiling, structural and area plans.");

        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);
        double tolerance = RevitDispatcher.Current.Application.ShortCurveTolerance;
        double z = plan.GenLevel?.Elevation ?? view.Origin.Z;

        var array = p.ReqArray("dimensions");
        if (array.Count == 0) throw new BridgeException("'dimensions' is empty.");
        if (array.Count > MaxBatch) throw new BridgeException($"At most {MaxBatch} dimensions per call; got {array.Count}.");

        DimensionType? type = null;
        if (p.Long("dimensionTypeId") is long typeId)
            type = doc.GetElement(RevitCompat.ToElementId(typeId)) as DimensionType
                   ?? throw new BridgeException($"dimensionTypeId {typeId} is not a dimension type.");

        var plans = new List<Plan>();
        for (int i = 0; i < array.Count; i++)
        {
            string at = $"dimensions[{i}]";
            var spec = Params.Obj(array[i], at);
            var s = Params.Point(spec["start"], $"{at}.start");
            var e = Params.Point(spec["end"], $"{at}.end");
            var line = Line.CreateBound(new XYZ(ToFt(s[0]), ToFt(s[1]), z), new XYZ(ToFt(e[0]), ToFt(e[1]), z));
            if (line.Length <= tolerance) throw new BridgeException($"{at}: the dimension line is too short.");

            var refs = spec.ReqArray("references");
            if (refs.Count < 2) throw new BridgeException($"{at}: give at least 2 references to measure between.");
            if (refs.Count > MaxReferences) throw new BridgeException($"{at}: at most {MaxReferences} references.");

            var one = new Plan { At = at, Line = line };
            for (int r = 0; r < refs.Count; r++)
            {
                var item = Params.Obj(refs[r], $"{at}.references[{r}]");
                one.Refs.Add((item.ReqLong("elementId"), item.Str("side")));
            }
            plans.Add(one);
        }

        return RevitTransactions.Run(doc, "MCP: Create dimensions", () =>
        {
            var created = new JsonArray();
            foreach (var item in plans)
            {
                var references = new ReferenceArray();
                for (int r = 0; r < item.Refs.Count; r++)
                    references.Append(ResolveReference(doc, item.Refs[r].Id, item.Refs[r].Side, item.Line.Direction, $"{item.At}.references[{r}]"));

                Dimension dimension;
                try
                {
                    dimension = type is null
                        ? doc.Create.NewDimension(view, item.Line, references)
                        : doc.Create.NewDimension(view, item.Line, references, type);
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException ex)
                {
                    throw new BridgeException($"{item.At}: Revit could not create the dimension: {ex.Message} " +
                                              "The references must be parallel to each other and square to the dimension line, and visible in the view.");
                }
                created.Add(Describe(dimension, unit));
            }
            return new JsonObject
            {
                ["created"] = created,
                ["createdIds"] = new JsonArray(created.Select(c => (JsonNode?)c!["id"]!.GetValue<long>()).ToArray()),
            };
        });
    }

    private static JsonNode Describe(Dimension dimension, ForgeTypeId unit)
    {
        double Out(double feet) => RevitJson.R(UnitUtils.ConvertFromInternalUnits(feet, unit));
        var o = new JsonObject { ["id"] = dimension.Id.IdValue() };
        if (dimension.Segments.Size > 0)
        {
            var values = new JsonArray();
            foreach (DimensionSegment segment in dimension.Segments)
                if (segment.Value is double v) values.Add(Out(v));
            o["segmentValues"] = values;
        }
        else if (dimension.Value is double single)
        {
            o["value"] = Out(single);
        }
        return o;
    }

    private static Reference ResolveReference(Document doc, long id, string? side, XYZ direction, string at)
    {
        var element = doc.GetElement(RevitCompat.ToElementId(id)) ?? throw new BridgeException($"{at}: element {id} not found.");
        string kind = (side ?? "").Trim().ToLowerInvariant();

        switch (element)
        {
            case Grid grid:
                if (kind.Length > 0) throw new BridgeException($"{at}: a grid takes no 'side'.");
                return new Reference(grid);

            case Wall wall:
                var layer = kind switch
                {
                    "" or "exterior" => ShellLayerType.Exterior,
                    "interior" => ShellLayerType.Interior,
                    _ => throw new BridgeException($"{at}: a wall's side is 'exterior' or 'interior'."),
                };
                try
                {
                    var faces = HostObjectUtils.GetSideFaces(wall, layer);
                    if (faces.Count > 0) return faces[0];
                }
                catch (Autodesk.Revit.Exceptions.ApplicationException)
                {
                }
                throw new BridgeException($"{at}: wall {id} has no face to dimension to (curtain walls and stacked walls are not covered).");

            case FamilyInstance instance:
                var referenceType = kind switch
                {
                    "" or "center" => CenterToward(instance, direction),
                    "left" => FamilyInstanceReferenceType.Left,
                    "right" => FamilyInstanceReferenceType.Right,
                    "front" => FamilyInstanceReferenceType.Front,
                    "back" => FamilyInstanceReferenceType.Back,
                    _ => throw new BridgeException($"{at}: a family instance's side is 'center', 'left', 'right', 'front' or 'back'."),
                };
                var found = instance.GetReferences(referenceType);
                if (found.Count == 0)
                    throw new BridgeException($"{at}: '{instance.Symbol.Family.Name}' has no {referenceType} reference to dimension to.");
                return found[0];

            default:
                throw new BridgeException($"{at}: dimensions to {element.GetType().Name} elements are not covered. " +
                                          "Use grids, walls (exterior or interior face) and family instances, or revit_execute_csharp.");
        }
    }

    /// <summary>Picks the centre plane that faces the dimension line, so a column is measured across the way the line runs.</summary>
    private static FamilyInstanceReferenceType CenterToward(FamilyInstance instance, XYZ direction)
    {
        var transform = instance.GetTransform();
        return Math.Abs(direction.DotProduct(transform.BasisX)) >= Math.Abs(direction.DotProduct(transform.BasisY))
            ? FamilyInstanceReferenceType.CenterLeftRight
            : FamilyInstanceReferenceType.CenterFrontBack;
    }
}
