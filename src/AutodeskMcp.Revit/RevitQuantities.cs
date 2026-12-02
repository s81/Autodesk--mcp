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
/// Quantity take-off and take-off schedules. Quantities are read through built-in parameters and the material
/// API, never by parameter name, so they work in any Revit language.
/// </summary>
internal static class RevitQuantities
{
    private sealed class Group
    {
        public string Category = "";
        public string? Family, Type, Level, Material;
        public bool Paint;
        public int Count;
        public double Length, Area, Volume;
        public int WithLength, WithArea, WithVolume;

        public void Add(double? length, double? area, double? volume)
        {
            Count++;
            if (length is double l) { Length += l; WithLength++; }
            if (area is double a) { Area += a; WithArea++; }
            if (volume is double v) { Volume += v; WithVolume++; }
        }
    }

    public static JsonNode Takeoff(Document doc, JsonObject p)
    {
        var categories = p.Strings("categories");
        if (categories.Count == 0) throw new BridgeException("Pass at least one category.");
        var groupBy = new HashSet<string>(p.Strings("groupBy").Select(g => g.Trim().ToLowerInvariant()));
        if (groupBy.Count == 0) groupBy.Add("type");
        if (groupBy.FirstOrDefault(g => g is not ("type" or "level" or "material")) is { } bad)
            throw new BridgeException($"Unknown groupBy '{bad}'. Use type, level or material.");

        string units = p.Str("units") is { Length: > 0 } u ? u : "m";
        var lengthUnit = RevitCommands.LengthUnit(units);
        var (areaUnit, volumeUnit) = AreaAndVolume(lengthUnit);
        bool options = p.Bool("includeDesignOptions", false);
        bool nested = p.Bool("includeNested", false);
        bool demolished = p.Bool("includeDemolished", false);
        bool byMaterial = groupBy.Contains("material");
        int maxGroups = Compat.Clamp(p.Int("maxGroups", 500), 1, 5000);

        var groups = new Dictionary<string, Group>(StringComparer.Ordinal);
        int counted = 0, skippedOptions = 0, skippedNested = 0, skippedDemolished = 0, skippedUnplaced = 0, skippedStacked = 0, noMaterial = 0;

        var categoryIds = categories.Select(c => RevitCommands.ResolveCategory(doc, c)).Distinct().ToList();
        foreach (var categoryId in categoryIds)
        {
            foreach (var e in new FilteredElementCollector(doc).OfCategoryId(categoryId).WhereElementIsNotElementType())
            {
                if (!options && e.DesignOption is { IsPrimary: false }) { skippedOptions++; continue; }
                if (!nested && e is FamilyInstance { SuperComponent: not null }) { skippedNested++; continue; }
                if (!demolished && e.DemolishedPhaseId != ElementId.InvalidElementId) { skippedDemolished++; continue; }
                if (e is SpatialElement { Area: <= 0 }) { skippedUnplaced++; continue; }
                // A stacked wall's quantities are those of its member walls, which are listed themselves.
                if (e is Wall { WallType.Kind: WallKind.Stacked }) { skippedStacked++; continue; }
                counted++;

                if (!byMaterial)
                {
                    GroupFor(doc, groups, e, groupBy, null, false).Add(
                        Number(e, BuiltInParameter.CURVE_ELEM_LENGTH, BuiltInParameter.INSTANCE_LENGTH_PARAM),
                        Number(e, BuiltInParameter.HOST_AREA_COMPUTED, BuiltInParameter.ROOM_AREA),
                        Volume(e));
                    continue;
                }

                var solid = e.GetMaterialIds(false);
                var paint = e.GetMaterialIds(true);
                foreach (var m in solid)
                    GroupFor(doc, groups, e, groupBy, MaterialName(doc, m), false)
                        .Add(null, e.GetMaterialArea(m, false), e.GetMaterialVolume(m));
                foreach (var m in paint)
                    GroupFor(doc, groups, e, groupBy, MaterialName(doc, m), true).Add(null, e.GetMaterialArea(m, true), null);
                if (solid.Count == 0 && paint.Count == 0)
                {
                    noMaterial++;
                    GroupFor(doc, groups, e, groupBy, "(no material data)", false).Add(null, null, null);
                }
            }
        }

        var ordered = groups.OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.Value).ToList();
        JsonNode? Measure(double total, int contributors, ForgeTypeId unit) =>
            contributors == 0 ? null : JsonValue.Create(RevitJson.R(UnitUtils.ConvertFromInternalUnits(total, unit)));

        var rows = ordered.Take(maxGroups).Select(g =>
        {
            var o = new JsonObject { ["category"] = g.Category };
            if (g.Type is not null) { o["family"] = g.Family; o["type"] = g.Type; }
            if (g.Level is not null) o["level"] = g.Level;
            if (g.Material is not null) o["material"] = g.Material;
            if (g.Paint) o["paint"] = true;
            o["count"] = g.Count;
            o["length"] = Measure(g.Length, g.WithLength, lengthUnit);
            o["area"] = Measure(g.Area, g.WithArea, areaUnit);
            o["volume"] = Measure(g.Volume, g.WithVolume, volumeUnit);
            // Say when a sum covers only part of the group.
            if (g.WithLength > 0 && g.WithLength < g.Count) o["elementsWithLength"] = g.WithLength;
            if (g.WithArea > 0 && g.WithArea < g.Count) o["elementsWithArea"] = g.WithArea;
            if (g.WithVolume > 0 && g.WithVolume < g.Count) o["elementsWithVolume"] = g.WithVolume;
            return (JsonNode?)o;
        }).ToArray();

        return new JsonObject
        {
            ["units"] = new JsonObject { ["length"] = units, ["area"] = units + "2", ["volume"] = units + "3" },
            ["elementsCounted"] = counted,
            ["excluded"] = new JsonObject
            {
                ["nonPrimaryDesignOptions"] = skippedOptions,
                ["nestedSubComponents"] = skippedNested,
                ["demolished"] = skippedDemolished,
                ["unplacedOrZeroAreaRooms"] = skippedUnplaced,
                ["stackedWallContainers"] = skippedStacked,
            },
            ["elementsWithoutMaterialData"] = byMaterial ? JsonValue.Create(noMaterial) : null,
            ["totalGroups"] = ordered.Count,
            ["groups"] = new JsonArray(rows),
            ["note"] = "Linked models are not included. A null measure means no element in the group has it." +
                       (byMaterial ? " With groupBy material, count is elements containing the material, so counts add up to more than the elements." : ""),
        };
    }

    private static Group GroupFor(Document doc, Dictionary<string, Group> groups, Element e, HashSet<string> groupBy,
        string? material, bool paint)
    {
        string category = e.Category?.Name ?? "";
        string? family = null, type = null;
        if (groupBy.Contains("type"))
        {
            var elementType = doc.GetElement(e.GetTypeId()) as ElementType;
            family = elementType?.FamilyName ?? "";
            type = elementType is null ? "(no type)" : RevitJson.SafeName(elementType);
        }
        string? level = groupBy.Contains("level") ? LevelName(doc, e) : null;

        string key = string.Join("\u001f", category, family, type, level, material, paint ? "paint" : "");
        if (!groups.TryGetValue(key, out var group))
            groups[key] = group = new Group { Category = category, Family = family, Type = type, Level = level, Material = material, Paint = paint };
        return group;
    }

    private static string LevelName(Document doc, Element e)
    {
        if (doc.GetElement(e.LevelId) is Level level) return level.Name;
        foreach (var parameter in new[]
                 {
                     BuiltInParameter.FAMILY_LEVEL_PARAM, BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM,
                     BuiltInParameter.SCHEDULE_LEVEL_PARAM, BuiltInParameter.STAIRS_BASE_LEVEL_PARAM,
                 })
            if (e.get_Parameter(parameter) is { StorageType: StorageType.ElementId } p && doc.GetElement(p.AsElementId()) is Level other)
                return other.Name;
        return "(no level)";
    }

    private static string MaterialName(Document doc, ElementId id) => doc.GetElement(id)?.Name ?? "(unknown material)";

    private static double? Number(Element e, params BuiltInParameter[] candidates)
    {
        foreach (var candidate in candidates)
            if (e.get_Parameter(candidate) is { StorageType: StorageType.Double, HasValue: true } p)
                return p.AsDouble();
        return null;
    }

    // Rooms report a volume of 0 when the project computes areas only: that is no data, not a quantity.
    private static double? Volume(Element e) =>
        Number(e, BuiltInParameter.HOST_VOLUME_COMPUTED, BuiltInParameter.ROOM_VOLUME) is double v && (v > 0 || e is not SpatialElement)
            ? v
            : null;

    private static (ForgeTypeId Area, ForgeTypeId Volume) AreaAndVolume(ForgeTypeId length)
    {
        if (length == UnitTypeId.Millimeters) return (UnitTypeId.SquareMillimeters, UnitTypeId.CubicMillimeters);
        if (length == UnitTypeId.Centimeters) return (UnitTypeId.SquareCentimeters, UnitTypeId.CubicCentimeters);
        if (length == UnitTypeId.Feet) return (UnitTypeId.SquareFeet, UnitTypeId.CubicFeet);
        if (length == UnitTypeId.Inches) return (UnitTypeId.SquareInches, UnitTypeId.CubicInches);
        return (UnitTypeId.SquareMeters, UnitTypeId.CubicMeters);
    }

    // ---------------------------------------------------------------- schedules

    public static JsonNode CreateSchedule(Document doc, JsonObject p)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("This needs a project document, not a family.");
        string kind = (p.Str("kind") is { Length: > 0 } k ? k : "regular").Trim().ToLowerInvariant();
        bool material = kind switch
        {
            "regular" => false,
            "materialtakeoff" => true,
            _ => throw new BridgeException("kind must be 'regular' or 'materialTakeoff'."),
        };
        var categoryId = RevitCommands.ResolveCategory(doc, p.ReqStr("category"));
        bool valid = material ? ViewSchedule.IsValidCategoryForMaterialTakeoff(categoryId) : ViewSchedule.IsValidCategoryForSchedule(categoryId);
        if (!valid) throw new BridgeException($"Revit cannot make a {(material ? "material take-off" : "schedule")} for that category.");

        string name = p.ReqStr("name");
        var fields = p.Strings("fields");
        var sortBy = p.Strings("sortBy");
        var totals = p.Strings("totals");
        bool itemize = p.Bool("itemize", true);
        bool grandTotal = p.Bool("grandTotal", false);

        return RevitTransactions.Run(doc, "MCP: Create schedule", () =>
        {
            var schedule = material ? ViewSchedule.CreateMaterialTakeoff(doc, categoryId) : ViewSchedule.CreateSchedule(doc, categoryId);
            RevitDocumentation.Rename(() => schedule.Name = name, $"Schedule name '{name}'");
            var definition = schedule.Definition;

            var available = definition.GetSchedulableFields().Select(f => (Field: f, Name: f.GetName(doc))).ToList();
            string Choices() => string.Join("; ", available.Select(a => a.Name).Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            if (fields.Count == 0) throw new BridgeException($"Pass 'fields'. Available for this schedule: {Choices()}. Nothing was created.");

            var added = new Dictionary<string, ScheduleField>(StringComparer.OrdinalIgnoreCase);
            foreach (string wanted in fields)
            {
                if (added.ContainsKey(wanted)) continue;
                var match = available.FirstOrDefault(a => string.Equals(a.Name, wanted, StringComparison.OrdinalIgnoreCase));
                if (match.Field is null) throw new BridgeException($"No field '{wanted}'. Available: {Choices()}. Nothing was created.");
                added[wanted] = definition.AddField(match.Field);
            }
            ScheduleField Chosen(string field, string list) => added.TryGetValue(field, out var f)
                ? f
                : throw new BridgeException($"'{list}' field '{field}' must also be listed in 'fields'. Nothing was created.");

            foreach (string field in sortBy) definition.AddSortGroupField(new ScheduleSortGroupField(Chosen(field, "sortBy").FieldId));
            foreach (string field in totals)
            {
                var chosen = Chosen(field, "totals");
                if (!chosen.CanTotal()) throw new BridgeException($"'{field}' cannot be totalled. Nothing was created.");
                chosen.DisplayType = ScheduleFieldDisplayType.Totals;
            }
            definition.IsItemized = itemize;
            definition.ShowGrandTotal = grandTotal;

            doc.Regenerate();
            var body = schedule.GetTableData().GetSectionData(SectionType.Body);
            return new JsonObject
            {
                ["scheduleId"] = schedule.Id.IdValue(),
                ["name"] = schedule.Name,
                ["kind"] = material ? "materialTakeoff" : "regular",
                ["fields"] = new JsonArray(added.Keys.Select(f => (JsonNode?)f).ToArray()),
                ["bodyRows"] = body?.NumberOfRows ?? 0,
            };
        });
    }
}
