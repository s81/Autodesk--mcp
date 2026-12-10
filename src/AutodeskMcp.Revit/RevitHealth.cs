using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.Revit.DB;

namespace AutodeskMcp.Revit;

/// <summary>Read-only model checks: warnings, statistics, empty parameters and an overall health summary.</summary>
internal static class RevitHealth
{
    private static JsonArray Ids(IEnumerable<long> ids, int max) => new(ids.Take(max).Select(i => (JsonNode?)i).ToArray());

    // ---------------------------------------------------------------- warnings

    public static JsonNode Warnings(Document doc, JsonObject p)
    {
        string? contains = p.Str("descriptionContains");
        var all = doc.GetWarnings()
            .Select(w => new { Text = w.GetDescriptionText(), Failing = w.GetFailingElements(), Additional = w.GetAdditionalElements() })
            .Where(w => string.IsNullOrEmpty(contains) || Compat.ContainsIgnoreCase(w.Text, contains!))
            .OrderBy(w => w.Text, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = Paging.Page(p, "warnings", all, w => (JsonNode?)new JsonObject
        {
            ["description"] = w.Text,
            ["elementIds"] = new JsonArray(w.Failing.Select(i => (JsonNode?)i.IdValue()).ToArray()),
            ["additionalElementIds"] = new JsonArray(w.Additional.Select(i => (JsonNode?)i.IdValue()).ToArray()),
        }, 100, 2000);

        result["byDescription"] = new JsonArray(all.GroupBy(w => w.Text)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Take(25)
            .Select(g => (JsonNode?)new JsonObject { ["description"] = g.Key, ["count"] = g.Count() }).ToArray());
        return result;
    }

    // ---------------------------------------------------------------- statistics

    private sealed class RoomCheck
    {
        public int Total;
        public readonly List<long> NotPlaced = new();
        public readonly List<long> NotEnclosed = new();
        public int Placed => Total - NotPlaced.Count - NotEnclosed.Count;
    }

    private static RoomCheck Rooms(Document doc)
    {
        var check = new RoomCheck();
        foreach (var room in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms)
                     .WhereElementIsNotElementType().OfType<Autodesk.Revit.DB.Architecture.Room>())
        {
            check.Total++;
            if (room.Location is null) check.NotPlaced.Add(room.Id.IdValue());
            else if (room.Area <= 0) check.NotEnclosed.Add(room.Id.IdValue());
        }
        return check;
    }

    private static int Count(Document doc, Type type) => new FilteredElementCollector(doc).OfClass(type).GetElementCount();

    public static JsonNode Statistics(Document doc, JsonObject p)
    {
        bool includeAnnotations = p.Bool("includeAnnotations", false);
        int limit = Compat.Clamp(p.Int("limit", 50), 1, 500);

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int elementTotal = 0;
        foreach (var e in new FilteredElementCollector(doc).WhereElementIsNotElementType())
        {
            var category = e.Category;
            if (category is null) continue;
            // Not model content: sketch lines, materials and their assets, sun settings, views and sheets, project settings
            // and points, and anything that belongs to one view (legend components, detail lines).
            if (category.Name.StartsWith("<", StringComparison.Ordinal) || e.ViewSpecific || e.OwnerViewId != ElementId.InvalidElementId ||
                e is View || e is Material || e is AppearanceAssetElement || e is PropertySetElement || e is SunAndShadowSettings ||
                e is ProjectInfo || e is BasePoint || e is InternalOrigin) continue;
            // Camera markers and legend components are plain elements in these internal categories.
            string builtIn = RevitCompat.BuiltInCategoryName(category);
            if (builtIn == "OST_Cameras" || builtIn == "OST_PreviewLegendComponents" || builtIn == "OST_LegendComponents") continue;
            bool wanted = category.CategoryType == CategoryType.Model ||
                          (includeAnnotations && category.CategoryType == CategoryType.Annotation);
            if (!wanted) continue;
            elementTotal++;
            counts[category.Name] = counts.TryGetValue(category.Name, out int n) ? n + 1 : 1;
        }

        var views = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().ToList();
        int templates = views.Count(v => v.IsTemplate);
        int sheets = views.Count(v => v is ViewSheet);
        int schedules = views.Count(v => v is ViewSchedule && !v.IsTemplate);
        int plainViews = views.Count(v => !v.IsTemplate && v is not ViewSheet && v is not ViewSchedule &&
                                          v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser &&
                                          v.ViewType != ViewType.Internal);

        var rooms = Rooms(doc);
        int inPlace = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().Count(f => f.IsInPlace);
        int cadImports = new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().Count(i => !i.IsLinked);
        int cadLinks = new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>().Count(i => i.IsLinked);

        var result = new JsonObject
        {
            ["document"] = doc.Title,
            ["path"] = doc.PathName,
            ["isWorkshared"] = doc.IsWorkshared,
            ["modelElements"] = elementTotal,
            ["elementTypes"] = new FilteredElementCollector(doc).WhereElementIsElementType().GetElementCount(),
            ["categoriesInUse"] = counts.Count,
            ["byCategory"] = new JsonArray(counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
                .Take(limit).Select(c => (JsonNode?)new JsonObject { ["category"] = c.Key, ["count"] = c.Value }).ToArray()),
            ["categoriesListed"] = Math.Min(limit, counts.Count),
            ["includesAnnotations"] = includeAnnotations,
            ["levels"] = Count(doc, typeof(Level)),
            ["grids"] = Count(doc, typeof(Grid)),
            ["views"] = plainViews,
            ["viewTemplates"] = templates,
            ["schedules"] = schedules,
            ["sheets"] = sheets,
            ["rooms"] = new JsonObject
            {
                ["total"] = rooms.Total,
                ["placed"] = rooms.Placed,
                ["notPlaced"] = rooms.NotPlaced.Count,
                ["notEnclosed"] = rooms.NotEnclosed.Count,
            },
            ["revitLinks"] = Count(doc, typeof(RevitLinkInstance)),
            ["cadImports"] = cadImports,
            ["cadLinks"] = cadLinks,
            ["groupTypes"] = Count(doc, typeof(GroupType)),
            ["inPlaceFamilies"] = inPlace,
            ["warnings"] = doc.GetWarnings().Count,
        };

        if (doc.IsWorkshared)
            result["userWorksets"] = new FilteredWorksetCollector(doc).OfKind(WorksetKind.UserWorkset).Count();

        if (!string.IsNullOrEmpty(doc.PathName) && File.Exists(doc.PathName))
            result["fileSizeBytes"] = new FileInfo(doc.PathName).Length;
        return result;
    }

    // ---------------------------------------------------------------- parameter fill

    private static Parameter? Lookup(Element e, string name)
    {
        var named = e.GetParameters(name);
        if (named.Count > 0) return named.FirstOrDefault(x => x.HasValue && !IsBlank(x)) ?? named[0];
        return Enum.TryParse(name, true, out BuiltInParameter bip) ? e.get_Parameter(bip) : null;
    }

    /// <summary>True when the parameter holds nothing: no value, blank text or an empty element reference. Zero numbers count as filled.</summary>
    private static bool IsBlank(Parameter parameter)
    {
        if (!parameter.HasValue) return true;
        return parameter.StorageType switch
        {
            StorageType.String => string.IsNullOrWhiteSpace(parameter.AsString()),
            StorageType.ElementId => parameter.AsElementId().IdValue() < 0,
            _ => false,
        };
    }

    public static JsonNode ParameterFill(Document doc, JsonObject p)
    {
        var categories = p.Strings("categories");
        var names = p.Strings("parameterNames");
        if (categories.Count == 0) throw new BridgeException("'categories' is empty.");
        if (names.Count == 0) throw new BridgeException("'parameterNames' is empty.");
        if (categories.Count > 20 || names.Count > 20) throw new BridgeException("Use at most 20 categories and 20 parameter names per call.");

        int limit = Compat.Clamp(p.Int("limit", 100), 1, 1000);
        bool includeType = p.Bool("includeTypeParameters", true);
        long? viewId = p.Long("viewId");

        var checks = new List<JsonNode?>();
        foreach (string category in categories)
        {
            var id = RevitCommands.ResolveCategory(doc, category);
            var collector = viewId is long v
                ? new FilteredElementCollector(doc, RevitCompat.ToElementId(v))
                : new FilteredElementCollector(doc);
            var elements = collector.OfCategoryId(id).WhereElementIsNotElementType().ToList();

            foreach (string name in names)
            {
                int filled = 0;
                var empty = new List<long>();
                var missing = new List<long>();
                foreach (var e in elements)
                {
                    var parameter = Lookup(e, name);
                    if (parameter is null && includeType && doc.GetElement(e.GetTypeId()) is ElementType type)
                        parameter = Lookup(type, name);

                    if (parameter is null) missing.Add(e.Id.IdValue());
                    else if (IsBlank(parameter)) empty.Add(e.Id.IdValue());
                    else filled++;
                }

                checks.Add(new JsonObject
                {
                    ["category"] = category,
                    ["parameter"] = name,
                    ["checked"] = elements.Count,
                    ["filled"] = filled,
                    ["empty"] = empty.Count,
                    ["missing"] = missing.Count,
                    ["emptyIds"] = Ids(empty, limit),
                    ["missingIds"] = Ids(missing, limit),
                    ["idsTruncated"] = empty.Count > limit || missing.Count > limit,
                });
            }
        }

        return new JsonObject
        {
            ["checks"] = new JsonArray(checks.ToArray()),
            ["note"] = "'empty' means the parameter exists but has no value (blank text or no element chosen); 'missing' means the " +
                       "element has no parameter with that name. A number of 0 counts as filled.",
        };
    }

    // ---------------------------------------------------------------- health

    public static JsonNode Health(Document doc, JsonObject p)
    {
        int limit = Compat.Clamp(p.Int("limit", 50), 1, 500);
        var checks = new List<JsonNode?>();
        int attention = 0;

        void Add(string id, string label, int count, IEnumerable<long>? ids = null, string? hint = null)
        {
            if (count > 0) attention++;
            var o = new JsonObject { ["id"] = id, ["label"] = label, ["count"] = count, ["status"] = count == 0 ? "ok" : "attention" };
            if (ids is not null && count > 0) o["ids"] = Ids(ids, limit);
            if (hint is not null && count > 0) o["hint"] = hint;
            checks.Add(o);
        }

        var warnings = doc.GetWarnings();
        Add("warnings", "Model warnings", warnings.Count,
            hint: "Use revit_list_warnings for the details.");

        var rooms = Rooms(doc);
        Add("roomsNotPlaced", "Rooms not placed", rooms.NotPlaced.Count, rooms.NotPlaced);
        Add("roomsNotEnclosed", "Rooms not enclosed or redundant", rooms.NotEnclosed.Count, rooms.NotEnclosed);

        var inPlace = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().Where(f => f.IsInPlace)
            .Select(f => f.Id.IdValue()).ToList();
        Add("inPlaceFamilies", "In-place families", inPlace.Count, inPlace,
            "In-place families are hard to reuse and slow the model; revit_audit_families lists them.");

        var imports = new FilteredElementCollector(doc).OfClass(typeof(ImportInstance)).Cast<ImportInstance>()
            .Where(i => !i.IsLinked).Select(i => i.Id.IdValue()).ToList();
        Add("cadImports", "Imported (not linked) CAD files", imports.Count, imports,
            "Imported CAD adds weight and cannot be reloaded; prefer links.");

        var unloaded = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)).Cast<RevitLinkType>()
            .Where(t => t.GetLinkedFileStatus() != LinkedFileStatus.Loaded && t.GetLinkedFileStatus() != LinkedFileStatus.LocallyUnloaded)
            .Select(t => t.Id.IdValue()).ToList();
        Add("linkProblems", "Revit links that are not loaded (missing or not found)", unloaded.Count, unloaded,
            "revit_list_links shows each link's status and path.");

        var placements = RevitDocumentation.Placements(doc);
        var unplacedViews = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
            .Where(v => !v.IsTemplate && v is not ViewSheet && v.ViewType != ViewType.ProjectBrowser &&
                        v.ViewType != ViewType.SystemBrowser && v.ViewType != ViewType.Internal &&
                        v.ViewType != ViewType.Undefined && v.ViewType != ViewType.ThreeD &&
                        !placements.ContainsKey(v.Id.IdValue()))
            .Select(v => v.Id.IdValue()).ToList();
        Add("viewsNotOnSheets", "Views and schedules not placed on any sheet (3D views excluded)", unplacedViews.Count, unplacedViews,
            "Often working views; check before issuing the model.");

        return new JsonObject
        {
            ["document"] = doc.Title,
            ["checksRun"] = checks.Count,
            ["needAttention"] = attention,
            ["checks"] = new JsonArray(checks.ToArray()),
            ["notChecked"] = "Unused families and types (revit_audit_families), empty parameters (revit_parameter_fill_check) " +
                             "and model size (revit_model_statistics).",
        };
    }
}
