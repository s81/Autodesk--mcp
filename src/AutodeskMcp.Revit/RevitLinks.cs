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

/// <summary>Linked Revit models. Linked documents are only ever read.</summary>
internal static class RevitLinks
{
    public static JsonNode List(Document doc, JsonObject p)
    {
        string units = p.Str("units") is { Length: > 0 } u ? u : "mm";
        var unit = RevitCommands.LengthUnit(units);
        var instances = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>()
            .ToLookup(i => i.GetTypeId().IdValue());

        var links = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>()
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(type =>
            {
                var o = new JsonObject
                {
                    ["linkTypeId"] = type.Id.IdValue(),
                    ["name"] = type.Name,
                    ["status"] = type.GetLinkedFileStatus().ToString(),
                    ["isNested"] = type.IsNestedLink,
                    ["attachment"] = type.AttachmentType.ToString(),
                };
                AddPath(type, o);
                o["instances"] = new JsonArray(instances[type.Id.IdValue()].Select(i => (JsonNode?)InstanceJson(i, unit)).ToArray());
                return (JsonNode?)o;
            }).ToArray();

        return new JsonObject { ["units"] = units, ["links"] = new JsonArray(links) };
    }

    private static void AddPath(RevitLinkType type, JsonObject o)
    {
        try
        {
            if (!type.IsExternalFileReference()) return; // e.g. cloud models
            var reference = type.GetExternalFileReference();
            o["path"] = ModelPathUtils.ConvertModelPathToUserVisiblePath(reference.GetAbsolutePath());
            o["pathType"] = reference.PathType.ToString();
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException ex)
        {
            o["pathError"] = ex.Message;
        }
    }

    private static JsonObject InstanceJson(RevitLinkInstance instance, ForgeTypeId unit)
    {
        var transform = instance.GetTotalTransform();
        var linked = instance.GetLinkDocument();
        return new JsonObject
        {
            ["instanceId"] = instance.Id.IdValue(),
            ["name"] = instance.Name,
            ["pinned"] = instance.Pinned,
            ["loaded"] = linked is not null,
            ["linkedDocument"] = linked?.Title,
            ["origin"] = Point(transform.Origin, unit),
            ["rotationDegrees"] = RevitJson.R(Math.Atan2(transform.BasisX.Y, transform.BasisX.X) * 180 / Math.PI),
            ["mirrored"] = transform.HasReflection,
        };
    }

    public static JsonNode Elements(Document doc, JsonObject p)
    {
        long id = p.ReqLong("linkInstanceId");
        var instance = doc.GetElement(RevitCompat.ToElementId(id)) as RevitLinkInstance
                       ?? throw new BridgeException($"Element {id} is not a link instance (see revit_list_links).");
        var linked = instance.GetLinkDocument()
                     ?? throw new BridgeException($"'{instance.Name}' is not loaded, so its elements cannot be read.");

        string units = p.Str("units") is { Length: > 0 } u ? u : "mm";
        var unit = RevitCommands.LengthUnit(units);
        int limit = Compat.Clamp(p.Int("limit", 100), 1, 2000);
        int offset = Math.Max(0, p.Int("offset", 0));
        bool includeParameters = p.Bool("includeParameters", false);
        string category = p.Str("category") ?? "";
        string className = p.Str("className") ?? "";
        if (category.Length == 0 && className.Length == 0) throw new BridgeException("Pass category or className.");

        var collector = new FilteredElementCollector(linked).WhereElementIsNotElementType();
        if (category.Length > 0) collector = collector.OfCategoryId(RevitCommands.ResolveCategory(linked, category));
        IEnumerable<Element> elements = collector;
        if (className.Length > 0)
        {
            var type = RevitCommands.ResolveClass(className);
            elements = collector.Where(type.IsInstanceOfType);
        }
        if (p.Str("nameContains") is { Length: > 0 } fragment)
            elements = elements.Where(e => Compat.ContainsIgnoreCase(RevitJson.SafeName(e), fragment));

        var all = elements.ToList();
        var transform = instance.GetTotalTransform();
        var page = all.Skip(offset).Take(limit).Select(e =>
        {
            var o = RevitJson.Summary(e);
            o.Remove("location"); // Summary gives the link's own coordinates in feet
            // These ids mean other elements in the host, so they must not look like ids the host tools accept.
            Rename(o, "id", "linkedElementId");
            Rename(o, "typeId", "linkedTypeId");
            Rename(o, "levelId", "linkedLevelId");
            switch (e.Location)
            {
                case LocationPoint point:
                    o["location"] = new JsonObject { ["point"] = Point(transform.OfPoint(point.Point), unit) };
                    break;
                case LocationCurve curve when curve.Curve.IsBound:
                    o["location"] = new JsonObject
                    {
                        ["start"] = Point(transform.OfPoint(curve.Curve.GetEndPoint(0)), unit),
                        ["end"] = Point(transform.OfPoint(curve.Curve.GetEndPoint(1)), unit),
                    };
                    break;
            }
            if (e.get_BoundingBox(null) is { } box) o["boundingBox"] = Box(transform.Multiply(box.Transform), box, unit);
            if (includeParameters) o["parameters"] = RevitJson.Parameters(e);
            return (JsonNode?)o;
        }).ToArray();

        return new JsonObject
        {
            ["linkedDocument"] = linked.Title,
            ["units"] = units,
            ["coordinates"] = "Locations and bounding boxes are in the host model's coordinates. linked...Id values (and element ids in parameters) belong to the linked model: never pass them to other revit_ tools. Parameter raw values are in feet.",
            ["total"] = all.Count,
            ["offset"] = offset,
            ["returned"] = page.Length,
            ["elements"] = new JsonArray(page),
        };
    }

    public static JsonNode Reload(Document doc, JsonObject p)
    {
        if (doc.IsReadOnly) throw new BridgeException("The active document is read-only.");
        if (doc.IsModifiable) throw new BridgeException("The document has an open transaction; finish the active edit in Revit first.");

        var types = p.ReqLongs("linkTypeIds").Distinct().Select(id =>
        {
            var type = doc.GetElement(RevitCompat.ToElementId(id)) as RevitLinkType
                       ?? throw new BridgeException($"Element {id} is not a link type (use linkTypeId from revit_list_links).");
            if (type.IsNestedLink) throw new BridgeException($"'{type.Name}' is a nested link; reload the link that contains it.");
            return type;
        }).ToList();
        if (types.Count == 0) throw new BridgeException("'linkTypeIds' is empty.");

        // Reloading cannot be rolled back, so each link reports its own outcome.
        var results = new JsonArray();
        foreach (var type in types)
        {
            var o = new JsonObject { ["linkTypeId"] = type.Id.IdValue(), ["name"] = type.Name };
            try
            {
                var outcome = type.Reload();
                o["result"] = outcome.LoadResult.ToString();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException ex)
            {
                o["error"] = ex.Message;
            }
            o["status"] = type.GetLinkedFileStatus().ToString();
            results.Add(o);
        }
        return results;
    }

    private static void Rename(JsonObject o, string from, string to)
    {
        if (o[from] is not { } value) return;
        var copy = value.DeepClone();
        o.Remove(from);
        o[to] = copy;
    }

    private static JsonArray Point(XYZ p, ForgeTypeId unit) => new(
        RevitJson.R(UnitUtils.ConvertFromInternalUnits(p.X, unit)),
        RevitJson.R(UnitUtils.ConvertFromInternalUnits(p.Y, unit)),
        RevitJson.R(UnitUtils.ConvertFromInternalUnits(p.Z, unit)));

    // A rotated link turns the box, so take the axis-aligned box around its transformed corners.
    private static JsonObject Box(Transform transform, BoundingBoxXYZ box, ForgeTypeId unit)
    {
        var corners = (from x in new[] { box.Min.X, box.Max.X }
                       from y in new[] { box.Min.Y, box.Max.Y }
                       from z in new[] { box.Min.Z, box.Max.Z }
                       select transform.OfPoint(new XYZ(x, y, z))).ToList();
        return new JsonObject
        {
            ["min"] = Point(new XYZ(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Min(c => c.Z)), unit),
            ["max"] = Point(new XYZ(corners.Max(c => c.X), corners.Max(c => c.Y), corners.Max(c => c.Z)), unit),
        };
    }
}
