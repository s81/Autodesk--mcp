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
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;

namespace AutodeskMcp.Revit;

/// <summary>Views, sheets, viewports and tags. Each modifying call is one transaction (one Undo step).</summary>
internal static class RevitDocumentation
{
    // ---------------------------------------------------------------- read

    public static JsonNode GetSheet(Document doc, JsonObject p)
    {
        var sheet = Sheet(doc, p.ReqLong("sheetId"));
        var unit = RevitCommands.LengthUnit(p.Str("units") is { Length: > 0 } u ? u : "mm");

        var titleBlocks = new FilteredElementCollector(doc, sheet.Id)
            .OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsNotElementType()
            .Select(t => (JsonNode?)new JsonObject
            {
                ["id"] = t.Id.IdValue(),
                ["typeId"] = t.GetTypeId().IdValue(),
                ["name"] = RevitJson.SafeName(t),
            });

        var viewports = sheet.GetAllViewports()
            .Select(id => doc.GetElement(id)).OfType<Viewport>()
            .Select(v => (JsonNode?)ViewportJson(doc, v, unit));

        var schedules = new FilteredElementCollector(doc, sheet.Id)
            .OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>()
            .Where(s => !s.IsTitleblockRevisionSchedule)
            .Select(s => (JsonNode?)new JsonObject
            {
                ["id"] = s.Id.IdValue(),
                ["scheduleId"] = s.ScheduleId.IdValue(),
                ["name"] = doc.GetElement(s.ScheduleId)?.Name,
                ["position"] = XY(s.Point.X, s.Point.Y, unit),
            });

        var outline = sheet.Outline;
        return new JsonObject
        {
            ["id"] = sheet.Id.IdValue(),
            ["sheetNumber"] = sheet.SheetNumber,
            ["name"] = sheet.Name,
            ["units"] = p.Str("units") is { Length: > 0 } requested ? requested : "mm",
            ["outline"] = Box(outline.Min.U, outline.Min.V, outline.Max.U, outline.Max.V, unit),
            ["titleBlocks"] = Array(titleBlocks),
            ["viewports"] = Array(viewports),
            ["schedules"] = Array(schedules),
        };
    }

    /// <summary>Which sheets each placed view or schedule is on.</summary>
    public static Dictionary<long, List<ViewSheet>> Placements(Document doc)
    {
        var result = new Dictionary<long, List<ViewSheet>>();
        void Add(ElementId viewId, ElementId sheetId)
        {
            if (doc.GetElement(sheetId) is not ViewSheet sheet) return;
            if (!result.TryGetValue(viewId.IdValue(), out var sheets)) result[viewId.IdValue()] = sheets = new List<ViewSheet>();
            if (!sheets.Any(s => s.Id == sheet.Id)) sheets.Add(sheet);
        }

        foreach (var viewport in new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Cast<Viewport>())
            Add(viewport.ViewId, viewport.SheetId);
        foreach (var schedule in new FilteredElementCollector(doc).OfClass(typeof(ScheduleSheetInstance)).Cast<ScheduleSheetInstance>())
            if (!schedule.IsTitleblockRevisionSchedule)
                Add(schedule.ScheduleId, schedule.OwnerViewId);
        return result;
    }

    public static JsonNode OpenView(UIDocument uidoc, JsonObject p)
    {
        var view = FindView(uidoc.Document, p.ReqLong("viewId"));
        uidoc.RequestViewChange(view);
        return new JsonObject { ["requested"] = view.Name, ["note"] = "Revit switches to the view after this call returns." };
    }

    // ---------------------------------------------------------------- views and sheets

    public static JsonNode CreateViews(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var specs = Specs(p, "views");
        return RevitTransactions.Run(doc, "MCP: Create views", () =>
        {
            var created = new JsonArray();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                string at = $"views[{i}]";
                var view = CreateView(doc, spec, at);
                if (spec.Str("name") is { Length: > 0 } name) Rename(() => view.Name = name, $"{at}: view name '{name}'");
                if (spec.Long("templateId") is long templateId)
                {
                    var id = RevitCompat.ToElementId(templateId);
                    if (!view.IsValidViewTemplate(id)) throw new BridgeException($"{at}: element {templateId} is not a view template for this kind of view.");
                    view.ViewTemplateId = id;
                }
                if (spec["scale"] is not null)
                {
                    int scale = spec.Int("scale", 0);
                    if (scale < 1) throw new BridgeException($"{at}: scale must be a positive whole number, e.g. 100 for 1:100.");
                    // The API accepts a scale the template controls, and the template does not always take it back.
                    if (ScaleTemplate(doc, view) is { } template && template.Scale != scale)
                        throw new BridgeException(
                            $"{at}: view template '{template.Name}' controls the scale (1:{template.Scale}), " +
                            $"so 1:{scale} cannot be set. Omit scale or use another template. Nothing was changed.");
                    view.Scale = scale;
                }
                created.Add(new JsonObject
                {
                    ["id"] = view.Id.IdValue(),
                    ["name"] = view.Name,
                    ["viewType"] = view.ViewType.ToString(),
                });
            }
            return created;
        });
    }

    /// <summary>The view's template, if it controls the scale.</summary>
    private static View? ScaleTemplate(Document doc, View view)
    {
        if (doc.GetElement(view.ViewTemplateId) is not View template) return null;
        var included = template.GetTemplateParameterIds();
        var free = template.GetNonControlledTemplateParameterIds();
        // "View Scale" in the template's include list is one of the two scale pull-downs.
        bool controls = new[] { BuiltInParameter.VIEW_SCALE_PULLDOWN_IMPERIAL, BuiltInParameter.VIEW_SCALE_PULLDOWN_METRIC }
            .Select(parameter => new ElementId(parameter))
            .Any(id => included.Contains(id) && !free.Contains(id));
        return controls ? template : null;
    }

    private static View CreateView(Document doc, JsonObject spec, string at)
    {
        string kind = spec.ReqStr("kind").Trim().ToLowerInvariant();
        switch (kind)
        {
            case "floorplan":
            case "ceilingplan":
            case "structuralplan":
                var family = kind == "floorplan" ? ViewFamily.FloorPlan
                    : kind == "ceilingplan" ? ViewFamily.CeilingPlan : ViewFamily.StructuralPlan;
                var level = doc.GetElement(RevitCompat.ToElementId(
                    spec.Long("levelId") ?? throw new BridgeException($"{at}: {kind} needs levelId."))) as Level
                    ?? throw new BridgeException($"{at}: levelId is not a Level.");
                return ViewPlan.Create(doc, ViewFamilyType(doc, spec, family, at), level.Id);
            case "3d":
                return View3D.CreateIsometric(doc, ViewFamilyType(doc, spec, ViewFamily.ThreeDimensional, at));
            case "drafting":
                return ViewDrafting.Create(doc, ViewFamilyType(doc, spec, ViewFamily.Drafting, at));
            case "duplicate":
                var source = FindView(doc, spec.Long("sourceViewId") ?? throw new BridgeException($"{at}: duplicate needs sourceViewId."));
                string how = (spec.Str("duplicate") is { Length: > 0 } d ? d : "plain").Trim().ToLowerInvariant();
                var option = how switch
                {
                    "plain" => ViewDuplicateOption.Duplicate,
                    "withdetailing" => ViewDuplicateOption.WithDetailing,
                    "dependent" => ViewDuplicateOption.AsDependent,
                    _ => throw new BridgeException($"{at}: duplicate must be 'plain', 'withDetailing' or 'dependent'."),
                };
                if (!source.CanViewBeDuplicated(option)) throw new BridgeException($"{at}: '{source.Name}' cannot be duplicated that way.");
                return (View)doc.GetElement(source.Duplicate(option));
            default:
                throw new BridgeException($"{at}: unknown kind '{kind}'. Use floorPlan, ceilingPlan, structuralPlan, 3d, drafting or duplicate.");
        }
    }

    private static ElementId ViewFamilyType(Document doc, JsonObject spec, ViewFamily family, string at)
    {
        var types = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .Where(t => t.ViewFamily == family).ToList();
        if (spec.Long("viewFamilyTypeId") is long wanted)
            return types.FirstOrDefault(t => t.Id.IdValue() == wanted)?.Id
                   ?? throw new BridgeException($"{at}: viewFamilyTypeId {wanted} is not a {family} view type.");
        return types.FirstOrDefault()?.Id ?? throw new BridgeException($"{at}: the project has no {family} view type.");
    }

    public static JsonNode CreateSheets(Document doc, JsonObject p)
    {
        RequireProject(doc);
        var specs = Specs(p, "sheets");
        return RevitTransactions.Run(doc, "MCP: Create sheets", () =>
        {
            var created = new JsonArray();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                string at = $"sheets[{i}]";
                string number = spec.ReqStr("number");
                string name = spec.ReqStr("name");
                var titleBlock = TitleBlockType(doc, spec, at);
                var sheet = ViewSheet.Create(doc, titleBlock?.Id ?? ElementId.InvalidElementId);
                Rename(() => sheet.SheetNumber = number, $"{at}: sheet number '{number}'");
                Rename(() => sheet.Name = name, $"{at}: sheet name '{name}'");
                created.Add(new JsonObject
                {
                    ["id"] = sheet.Id.IdValue(),
                    ["sheetNumber"] = sheet.SheetNumber,
                    ["name"] = sheet.Name,
                    ["titleBlock"] = titleBlock is null ? null : $"{titleBlock.FamilyName}: {titleBlock.Name}",
                });
            }
            return created;
        });
    }

    /// <summary>The requested title block type, else the project's default, else none.</summary>
    private static FamilySymbol? TitleBlockType(Document doc, JsonObject spec, string at)
    {
        FamilySymbol? symbol;
        if (spec.Long("titleBlockTypeId") is long wanted)
        {
            symbol = doc.GetElement(RevitCompat.ToElementId(wanted)) as FamilySymbol;
            if (symbol?.Category is null || symbol.Category.Id.IdValue() != (long)BuiltInCategory.OST_TitleBlocks)
                throw new BridgeException($"{at}: element {wanted} is not a title block type.");
        }
        else
        {
            symbol = doc.GetElement(doc.GetDefaultFamilyTypeId(new ElementId(BuiltInCategory.OST_TitleBlocks))) as FamilySymbol;
        }
        if (symbol is { IsActive: false }) symbol.Activate();
        return symbol;
    }

    // ---------------------------------------------------------------- viewports

    public static JsonNode PlaceViews(Document doc, JsonObject p)
    {
        var sheet = Sheet(doc, p.ReqLong("sheetId"));
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        var specs = Specs(p, "placements");
        return RevitTransactions.Run(doc, "MCP: Place views on sheet", () =>
        {
            var placed = new JsonArray();
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                string at = $"placements[{i}]";
                var view = FindView(doc, spec.ReqLong("viewId"));
                if (view is ViewSheet) throw new BridgeException($"{at}: a sheet cannot be placed on a sheet.");
                var outline = sheet.Outline;
                var center = spec["center"] is { } c
                    ? Point(c, unit, at + ".center")
                    : new XYZ((outline.Min.U + outline.Max.U) / 2, (outline.Min.V + outline.Max.V) / 2, 0);

                if (view is ViewSchedule schedule)
                {
                    var instance = ScheduleSheetInstance.Create(doc, sheet.Id, schedule.Id, center);
                    placed.Add(new JsonObject
                    {
                        ["scheduleInstanceId"] = instance.Id.IdValue(),
                        ["viewId"] = schedule.Id.IdValue(),
                        ["name"] = schedule.Name,
                        ["position"] = XY(instance.Point.X, instance.Point.Y, unit),
                    });
                    continue;
                }

                if (!Viewport.CanAddViewToSheet(doc, sheet.Id, view.Id))
                {
                    var on = Placements(doc).TryGetValue(view.Id.IdValue(), out var sheets)
                        ? $" It is already on sheet {string.Join(", ", sheets.Select(s => s.SheetNumber))}."
                        : "";
                    throw new BridgeException($"{at}: '{view.Name}' cannot be placed on this sheet.{on}");
                }
                var viewport = Viewport.Create(doc, sheet.Id, view.Id, center);
                doc.Regenerate(); // the box outline is only known after regeneration
                placed.Add(ViewportJson(doc, viewport, unit));
            }
            return placed;
        });
    }

    public static JsonNode MoveViewports(Document doc, JsonObject p)
    {
        var unit = RevitCommands.LengthUnit(p.ReqStr("units"));
        var specs = Specs(p, "moves");
        return RevitTransactions.Run(doc, "MCP: Move viewports", () =>
        {
            var moved = new JsonArray();
            for (int i = 0; i < specs.Count; i++)
            {
                long id = specs[i].ReqLong("viewportId");
                var viewport = doc.GetElement(RevitCompat.ToElementId(id)) as Viewport
                               ?? throw new BridgeException($"moves[{i}]: element {id} is not a viewport (see revit_get_sheet).");
                viewport.SetBoxCenter(Point(specs[i]["center"], unit, $"moves[{i}].center"));
                doc.Regenerate();
                moved.Add(ViewportJson(doc, viewport, unit));
            }
            return moved;
        });
    }

    private static JsonObject ViewportJson(Document doc, Viewport viewport, ForgeTypeId unit)
    {
        var center = viewport.GetBoxCenter();
        var box = viewport.GetBoxOutline();
        return new JsonObject
        {
            ["id"] = viewport.Id.IdValue(),
            ["viewId"] = viewport.ViewId.IdValue(),
            ["name"] = doc.GetElement(viewport.ViewId)?.Name,
            ["detailNumber"] = viewport.get_Parameter(BuiltInParameter.VIEWPORT_DETAIL_NUMBER)?.AsString(),
            ["center"] = XY(center.X, center.Y, unit),
            ["outline"] = Box(box.MinimumPoint.X, box.MinimumPoint.Y, box.MaximumPoint.X, box.MaximumPoint.Y, unit),
        };
    }

    // ---------------------------------------------------------------- tags

    public static JsonNode Tag(Document doc, JsonObject p)
    {
        var view = FindView(doc, p.ReqLong("viewId"));
        if (view is ViewSheet or ViewSchedule) throw new BridgeException($"Elements cannot be tagged in '{view.Name}' ({view.ViewType}).");
        if (view is View3D { IsLocked: false }) throw new BridgeException("A 3D view must be locked (saved orientation) before it can be tagged.");

        var visible = new HashSet<long>(new FilteredElementCollector(doc, view.Id)
            .WhereElementIsNotElementType().ToElementIds().Select(id => id.IdValue()));

        List<long> targets;
        string category = p.Str("category") ?? "";
        if (p["elementIds"] is not null) targets = p.ReqLongs("elementIds");
        else if (category.Length > 0)
            targets = new FilteredElementCollector(doc, view.Id)
                .OfCategoryId(RevitCommands.ResolveCategory(doc, category)).WhereElementIsNotElementType()
                .ToElementIds().Select(id => id.IdValue()).ToList();
        else throw new BridgeException("Pass elementIds or category.");
        if (targets.Count == 0) throw new BridgeException("No elements to tag in this view.");

        ElementId? tagType = p.Long("tagTypeId") is long t ? RevitCompat.ToElementId(t) : null;
        if (tagType is not null && doc.GetElement(tagType) is not ElementType)
            throw new BridgeException("tagTypeId is not an element type.");

        bool leader = p.Bool("leader", false);
        string facing = (p.Str("orientation") is { Length: > 0 } o ? o : "horizontal").Trim().ToLowerInvariant();
        var orientation = facing switch
        {
            "horizontal" => TagOrientation.Horizontal,
            "vertical" => TagOrientation.Vertical,
            _ => throw new BridgeException("orientation must be 'horizontal' or 'vertical'."),
        };
        var offset = XYZ.Zero;
        if (p["offset"] is { } shift)
        {
            var unit = RevitCommands.LengthUnit(p.Str("units") ?? throw new BridgeException("offset needs 'units'."));
            offset = Point(shift, unit, "offset");
        }

        var tagged = AlreadyTagged(doc, view);
        return RevitTransactions.Run(doc, "MCP: Tag elements", () =>
        {
            if (tagType is not null && doc.GetElement(tagType) is FamilySymbol { IsActive: false } symbol) symbol.Activate();

            var created = new JsonArray();
            var skipped = new JsonArray();
            void Skip(long id, string reason) => skipped.Add(new JsonObject { ["elementId"] = id, ["reason"] = reason });
            // Revit places the head of a tag with a leader itself, so a requested offset is applied afterwards.
            var heads = new List<(IndependentTag Tag, XYZ Head)>();

            foreach (long id in targets.Distinct())
            {
                var element = doc.GetElement(RevitCompat.ToElementId(id)) ?? throw new BridgeException($"Element {id} not found.");
                if (tagged.Contains(id)) { Skip(id, "already tagged in this view"); continue; }
                if (element is SpatialElement { Location: null }) { Skip(id, "not placed"); continue; }
                // Their tags are positioned in plan coordinates, which mean nothing in a section or 3D view.
                if (element is SpatialElement && view is not ViewPlan) { Skip(id, "rooms, spaces and areas are only tagged in plan views"); continue; }
                if (!visible.Contains(id)) { Skip(id, "not visible in this view"); continue; }
                var anchor = Anchor(element, view);
                if (anchor is null) { Skip(id, "no location to put a tag at"); continue; }

                Element tag;
                try
                {
                    tag = CreateTag(doc, view, element, anchor + offset, leader, orientation, tagType);
                }
                catch (Exception ex) when (ex is not BridgeException)
                {
                    throw new BridgeException(
                        $"Could not tag element {id} ({element.Category?.Name}): {ex.Message} " +
                        "Check that a tag family for this category is loaded and that tagTypeId matches it. Nothing was changed.");
                }
                if (leader && p["offset"] is not null && tag is IndependentTag independent) heads.Add((independent, anchor + offset));
                created.Add(new JsonObject { ["elementId"] = id, ["tagId"] = tag.Id.IdValue() });
            }
            if (heads.Count > 0)
            {
                doc.Regenerate();
                foreach (var (tag, head) in heads) tag.TagHeadPosition = head;
            }
            return new JsonObject { ["created"] = created, ["skipped"] = skipped };
        });
    }

    private static Element CreateTag(Document doc, View view, Element element, XYZ point, bool leader,
        TagOrientation orientation, ElementId? tagType)
    {
        // Rooms, spaces and areas have their own tag classes.
        var flat = new UV(point.X, point.Y);
        SpatialElementTag? spatial = element switch
        {
            Room room => doc.Create.NewRoomTag(new LinkElementId(room.Id), flat, view.Id),
            Space space => doc.Create.NewSpaceTag(space, flat, view),
            Area area => doc.Create.NewAreaTag(view as ViewPlan ?? throw new BridgeException("Areas can only be tagged in an area plan."), area, flat),
            _ => null,
        };
        if (spatial is not null)
        {
            if (tagType is not null) spatial.ChangeTypeId(tagType);
            spatial.HasLeader = leader;
            return spatial;
        }

        var reference = new Reference(element);
        return tagType is null
            ? IndependentTag.Create(doc, view.Id, reference, leader, TagMode.TM_ADDBY_CATEGORY, orientation, point)
            : IndependentTag.Create(doc, tagType, view.Id, reference, leader, orientation, point);
    }

    private static HashSet<long> AlreadyTagged(Document doc, View view)
    {
        var result = new HashSet<long>();
        foreach (var tag in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            foreach (var id in tag.GetTaggedLocalElementIds())
                result.Add(id.IdValue());

        // Room, space and area tags cannot be collected by class.
        var spatial = new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType()
            .WherePasses(new ElementMulticategoryFilter(new[]
            {
                BuiltInCategory.OST_RoomTags, BuiltInCategory.OST_MEPSpaceTags, BuiltInCategory.OST_AreaTags,
            }));
        foreach (var element in spatial)
        {
            Element? target = element switch
            {
                RoomTag t => t.Room,
                SpaceTag t => t.Space,
                AreaTag t => t.Area,
                _ => null,
            };
            if (target is not null) result.Add(target.Id.IdValue());
        }
        return result;
    }

    private static XYZ? Anchor(Element element, View view)
    {
        switch (element.Location)
        {
            case LocationPoint point: return point.Point;
            case LocationCurve curve: return curve.Curve.Evaluate(0.5, true);
        }
        var box = element.get_BoundingBox(view) ?? element.get_BoundingBox(null);
        return box is null ? null : (box.Min + box.Max) / 2;
    }

    // ---------------------------------------------------------------- helpers

    private static View FindView(Document doc, long id)
    {
        var view = doc.GetElement(RevitCompat.ToElementId(id)) as View ?? throw new BridgeException($"Element {id} is not a view or sheet.");
        if (view.IsTemplate) throw new BridgeException($"'{view.Name}' is a view template.");
        return view;
    }

    private static ViewSheet Sheet(Document doc, long id) =>
        doc.GetElement(RevitCompat.ToElementId(id)) as ViewSheet
        ?? throw new BridgeException($"Element {id} is not a sheet (see revit_list_views viewType 'DrawingSheet').");

    private static void RequireProject(Document doc)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("This needs a project document, not a family.");
    }

    private static List<JsonObject> Specs(JsonObject p, string name)
    {
        var specs = p.ReqArray(name).Select((n, i) => Params.Obj(n, $"{name}[{i}]")).ToList();
        return specs.Count > 0 ? specs : throw new BridgeException($"'{name}' is empty.");
    }

    // Revit enforces unique view names and sheet numbers; model content is never renamed to work around it.
    internal static void Rename(Action set, string what)
    {
        try { set(); }
        catch (Autodesk.Revit.Exceptions.ArgumentException ex)
        {
            throw new BridgeException($"{what} was rejected: {ex.Message} Nothing was changed.");
        }
    }

    private static XYZ Point(JsonNode? node, ForgeTypeId unit, string what)
    {
        var p = Params.Point(node, what);
        return new XYZ(UnitUtils.ConvertToInternalUnits(p[0], unit), UnitUtils.ConvertToInternalUnits(p[1], unit), 0);
    }

    private static JsonArray XY(double x, double y, ForgeTypeId unit) => new(
        RevitJson.R(UnitUtils.ConvertFromInternalUnits(x, unit)),
        RevitJson.R(UnitUtils.ConvertFromInternalUnits(y, unit)));

    private static JsonObject Box(double minX, double minY, double maxX, double maxY, ForgeTypeId unit) =>
        new() { ["min"] = XY(minX, minY, unit), ["max"] = XY(maxX, maxY, unit) };

    private static JsonArray Array(IEnumerable<JsonNode?> items) => new(items.ToArray());
}
