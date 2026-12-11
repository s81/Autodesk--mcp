using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AutodeskMcp.Revit;

/// <summary>Bridge methods implemented against the Revit API. Every handler runs on Revit's API thread.</summary>
internal static class RevitCommands
{
    /// <summary>Tools that accept <c>dryRun</c>: all that change the model through one RevitTransactions.Run.</summary>
    private static readonly HashSet<string> DryRunCommands = new(StringComparer.Ordinal)
    {
        "create_views", "create_sheets", "place_views", "move_viewports", "tag_elements", "load_families", "create_schedule",
        "create_levels", "create_grids", "create_rooms", "create_family_instances", "create_floors", "create_roofs",
        "create_beams", "create_dimensions", "set_parameters", "create_walls", "delete_elements",
    };

    public static IEnumerable<BridgeCommand> Create(RevitDispatcher dispatcher, BridgeConfig config) => CreateAll(dispatcher, config)
        .Select(c => DryRunCommands.Contains(c.Name)
            ? new BridgeCommand(c.Name, p => RevitTransactions.WithDryRun(p, c.Handler)) { Modifies = c.Modifies, ExecutesCode = c.ExecutesCode, RequiresMainThread = c.RequiresMainThread }
            : c)
        .ToList();

    private static IEnumerable<BridgeCommand> CreateAll(RevitDispatcher dispatcher, BridgeConfig config) => new[]
    {
        new BridgeCommand("session_info", _ => SessionInfo()),
        new BridgeCommand("list_elements", ListElements),
        new BridgeCommand("get_elements", GetElements),
        new BridgeCommand("get_selection", GetSelection),
        new BridgeCommand("set_selection", SetSelection),
        new BridgeCommand("list_views", ListViews),
        new BridgeCommand("list_levels", _ => ListLevels()),
        new BridgeCommand("get_schedule_data", GetScheduleData),
        // Exports leave the model unchanged, so they stay available when modifications are disabled.
        new BridgeCommand("export_pdf", p => RevitExports.Pdf(Doc, config, p)),
        new BridgeCommand("export_dwg", p => RevitExports.Dwg(Doc, config, p)),
        new BridgeCommand("export_ifc", p => RevitExports.Ifc(Doc, config, p)),
        new BridgeCommand("export_nwc", p => RevitExports.Nwc(Doc, config, p)),
        new BridgeCommand("export_schedule", p => RevitExports.Schedule(Doc, config, p)),
        new BridgeCommand("get_sheet", p => RevitDocumentation.GetSheet(Doc, p)),
        new BridgeCommand("open_view", p => RevitDocumentation.OpenView(UiDoc, p)),
        new BridgeCommand("create_views", p => RevitDocumentation.CreateViews(Doc, p)) { Modifies = true },
        new BridgeCommand("create_sheets", p => RevitDocumentation.CreateSheets(Doc, p)) { Modifies = true },
        new BridgeCommand("place_views", p => RevitDocumentation.PlaceViews(Doc, p)) { Modifies = true },
        new BridgeCommand("move_viewports", p => RevitDocumentation.MoveViewports(Doc, p)) { Modifies = true },
        new BridgeCommand("tag_elements", p => RevitDocumentation.Tag(Doc, p)) { Modifies = true },
        new BridgeCommand("list_families", p => RevitFamilies.List(Doc, p)),
        new BridgeCommand("audit_families", p => RevitFamilies.Audit(Doc, p)),
        new BridgeCommand("list_family_files", p => RevitFamilies.ListFiles(FamilyFolders(config), p)),
        new BridgeCommand("load_families", p => RevitFamilies.Load(Doc, FamilyFolders(config), p)) { Modifies = true },
        new BridgeCommand("list_links", p => RevitLinks.List(Doc, p)),
        new BridgeCommand("list_linked_elements", p => RevitLinks.Elements(Doc, p)),
        new BridgeCommand("reload_links", p => RevitLinks.Reload(Doc, p)) { Modifies = true },
        new BridgeCommand("list_warnings", p => RevitHealth.Warnings(Doc, p)),
        new BridgeCommand("model_statistics", p => RevitHealth.Statistics(Doc, p)),
        new BridgeCommand("parameter_fill_check", p => RevitHealth.ParameterFill(Doc, p)),
        new BridgeCommand("model_health", p => RevitHealth.Health(Doc, p)),
        new BridgeCommand("quantity_takeoff", p => RevitQuantities.Takeoff(Doc, p)),
        new BridgeCommand("create_schedule", p => RevitQuantities.CreateSchedule(Doc, p)) { Modifies = true },
        new BridgeCommand("create_levels", p => RevitDatums.CreateLevels(Doc, p)) { Modifies = true },
        new BridgeCommand("create_grids", p => RevitDatums.CreateGrids(Doc, p)) { Modifies = true },
        new BridgeCommand("create_rooms", p => RevitDatums.CreateRooms(Doc, p)) { Modifies = true },
        new BridgeCommand("create_family_instances", p => RevitInstances.Create(Doc, p)) { Modifies = true },
        new BridgeCommand("create_floors", p => RevitShapes.CreateFloors(Doc, p)) { Modifies = true },
        new BridgeCommand("create_roofs", p => RevitShapes.CreateRoofs(Doc, p)) { Modifies = true },
        new BridgeCommand("create_beams", p => RevitShapes.CreateBeams(Doc, p)) { Modifies = true },
        new BridgeCommand("create_dimensions", p => RevitDimensions.Create(Doc, p)) { Modifies = true },
        new BridgeCommand("save_document", p => RevitSave.Save(Doc, config, p)) { Modifies = true },
        new BridgeCommand("sync_with_central", p => RevitSave.Sync(Doc, config, p)) { Modifies = true },
        new BridgeCommand("set_parameters", SetParameters) { Modifies = true },
        new BridgeCommand("create_walls", CreateWalls) { Modifies = true },
        new BridgeCommand("delete_elements", DeleteElements) { Modifies = true },
        new BridgeCommand("execute_script", ExecuteScript) { Modifies = true, ExecutesCode = true },
    };

    private static UIApplication App => RevitDispatcher.Current;

    private static UIDocument UiDoc =>
        App.ActiveUIDocument ?? throw new BridgeException("No active Revit document. Open a project or family first.");

    private static Document Doc => UiDoc.Document;

    private static IReadOnlyList<string> FamilyFolders(BridgeConfig config) => FamilyFiles.Folders(config,
        new[] { FamilyFiles.DefaultFolder }.Concat(App.Application.GetLibraryPaths().Values));

    private static ElementId Id(long value) => RevitCompat.ToElementId(value);

    private static JsonArray Arr(IEnumerable<JsonNode?> items) => new(items.ToArray());

    // ---------------------------------------------------------------- read

    private static JsonNode SessionInfo()
    {
        var app = App.Application;
        var info = new JsonObject
        {
            ["versionNumber"] = app.VersionNumber,
            ["versionName"] = app.VersionName,
            ["versionBuild"] = app.VersionBuild,
            ["subVersionNumber"] = app.SubVersionNumber,
            ["language"] = app.Language.ToString(),
            ["internalUnits"] = "Revit API values are in feet (length), square feet, cubic feet and radians.",
        };

        var active = App.ActiveUIDocument?.Document;
        info["documents"] = Arr(app.Documents.Cast<Document>().Select(d => (JsonNode?)new JsonObject
        {
            ["title"] = d.Title,
            ["path"] = d.PathName,
            ["isActive"] = active is not null && d.Equals(active),
            ["isFamilyDocument"] = d.IsFamilyDocument,
            ["isWorkshared"] = d.IsWorkshared,
            ["isLinked"] = d.IsLinked,
            ["isModified"] = d.IsModified,
        }));

        if (active is not null)
        {
            var view = App.ActiveUIDocument!.ActiveView;
            info["activeDocument"] = active.Title;
            info["activeView"] = view is null ? null : new JsonObject
            {
                ["id"] = view.Id.IdValue(),
                ["name"] = view.Name,
                ["viewType"] = view.ViewType.ToString(),
            };
            var lengthUnit = active.GetUnits().GetFormatOptions(SpecTypeId.Length).GetUnitTypeId();
            info["projectLengthUnit"] = new JsonObject
            {
                ["typeId"] = lengthUnit.TypeId,
                ["label"] = LabelUtils.GetLabelForUnit(lengthUnit),
            };
            info["selectionCount"] = App.ActiveUIDocument.Selection.GetElementIds().Count;
        }
        return info;
    }

    internal static ElementId ResolveCategory(Document doc, string category)
    {
        string c = category.Trim();
        if (Enum.TryParse(c, true, out BuiltInCategory bic) || Enum.TryParse("OST_" + c, true, out bic))
            return new ElementId(bic);

        foreach (Category cat in doc.Settings.Categories)
        {
            if (string.Equals(cat.Name, c, StringComparison.OrdinalIgnoreCase)) return cat.Id;
            foreach (Category sub in cat.SubCategories)
                if (string.Equals(sub.Name, c, StringComparison.OrdinalIgnoreCase)) return sub.Id;
        }
        throw new BridgeException($"Unknown category '{category}'. Use a BuiltInCategory name like 'OST_Walls' or the category name shown in Revit.");
    }

    internal static Type ResolveClass(string className)
    {
        var asm = typeof(Element).Assembly;
        // The bare name goes last (for full names): RevitAPI.dll has native global types called Level, Floor, Grid and so on.
        string[] namespaces =
        {
            "Autodesk.Revit.DB.", "Autodesk.Revit.DB.Architecture.", "Autodesk.Revit.DB.Structure.",
            "Autodesk.Revit.DB.Mechanical.", "Autodesk.Revit.DB.Plumbing.", "Autodesk.Revit.DB.Electrical.", "",
        };
        return namespaces.Select(ns => asm.GetType(ns + className, false, true))
                   .FirstOrDefault(t => t is not null && typeof(Element).IsAssignableFrom(t))
               ?? throw new BridgeException($"'{className}' is not a Revit Element class.");
    }

    private static JsonNode ListElements(JsonObject p)
    {
        var doc = Doc;
        var viewId = p.Long("viewId");
        var collector = viewId is long v ? new FilteredElementCollector(doc, Id(v)) : new FilteredElementCollector(doc);
        collector = p.Bool("typesOnly", false) ? collector.WhereElementIsElementType() : collector.WhereElementIsNotElementType();

        if (p.Str("category") is { Length: > 0 } category)
            collector = collector.OfCategoryId(ResolveCategory(doc, category));

        IEnumerable<Element> elements;
        if (p.Str("className") is { Length: > 0 } className)
        {
            var type = ResolveClass(className);
            try
            {
                elements = collector.OfClass(type);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                // Some subclasses (e.g. Room) cannot be used with OfClass; filter in memory instead.
                elements = collector.Where(type.IsInstanceOfType);
            }
        }
        else
        {
            elements = collector;
        }

        if (p.Str("nameContains") is { Length: > 0 } fragment)
            elements = elements.Where(e => Compat.ContainsIgnoreCase(RevitJson.SafeName(e), fragment));

        return Paging.Page(p, "elements", elements.ToList(), e => (JsonNode?)RevitJson.Summary(e), 200);
    }

    private static JsonNode GetElements(JsonObject p)
    {
        var doc = Doc;
        bool includeParameters = p.Bool("includeParameters", true);
        bool includeType = p.Bool("includeTypeParameters", false);
        var wanted = new HashSet<string>(p.Strings("parameterNames"), StringComparer.OrdinalIgnoreCase);

        return Arr(p.ReqLongs("elementIds").Select(id =>
        {
            var e = doc.GetElement(Id(id));
            if (e is null) return (JsonNode?)new JsonObject { ["id"] = id, ["error"] = "not found" };

            var o = RevitJson.Summary(e);
            var bb = e.get_BoundingBox(null);
            if (bb is not null) o["boundingBox"] = new JsonObject { ["min"] = RevitJson.Xyz(bb.Min), ["max"] = RevitJson.Xyz(bb.Max) };
            if (includeParameters) o["parameters"] = RevitJson.Parameters(e, wanted);
            if (includeType && doc.GetElement(e.GetTypeId()) is ElementType type)
                o["typeParameters"] = RevitJson.Parameters(type, wanted);
            return o;
        }));
    }

    private static JsonNode GetSelection(JsonObject p)
    {
        var doc = Doc;
        var elements = UiDoc.Selection.GetElementIds().Select(id => doc.GetElement(id)).Where(e => e is not null)
            .OrderBy(e => e!.Id.IdValue()).ToList();
        return Paging.Page(p, "elements", elements, e => (JsonNode?)RevitJson.Summary(e!), 200);
    }

    private static JsonNode SetSelection(JsonObject p)
    {
        var ids = p.ReqLongs("elementIds").Select(Id).ToList();
        UiDoc.Selection.SetElementIds(ids);
        return new JsonObject { ["selected"] = ids.Count };
    }

    private static JsonNode ListViews(JsonObject p)
    {
        var doc = Doc;
        ViewType? filter = null;
        if (p.Str("viewType") is { Length: > 0 } vt)
        {
            if (!Enum.TryParse(vt, true, out ViewType parsed))
                throw new BridgeException($"Unknown viewType '{vt}'. Valid: {string.Join(", ", Enum.GetNames(typeof(ViewType)))}");
            filter = parsed;
        }

        bool templatesOnly = p.Bool("templatesOnly", false);
        bool includeTemplates = templatesOnly || p.Bool("includeTemplates", false);
        var placements = RevitDocumentation.Placements(doc);

        var views = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
            .Where(v => (includeTemplates || !v.IsTemplate) && (!templatesOnly || v.IsTemplate) &&
                        (filter is null || v.ViewType == filter))
            .Where(v => p.Str("nameContains") is not { Length: > 0 } fragment || Compat.ContainsIgnoreCase(v.Name, fragment))
            .OrderBy(v => v.ViewType.ToString()).ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase);

        return Paging.Page(p, "views", views.ToList(), v =>
        {
            var o = new JsonObject
            {
                ["id"] = v.Id.IdValue(),
                ["name"] = v.Name,
                ["viewType"] = v.ViewType.ToString(),
            };
            if (v.GenLevel is { } level) o["levelName"] = level.Name;
            if (v is ViewSheet sheet) o["sheetNumber"] = sheet.SheetNumber;
            if (v.IsTemplate) o["isTemplate"] = true;
            if (placements.TryGetValue(v.Id.IdValue(), out var on))
                o["placedOn"] = Arr(on.Select(s => (JsonNode?)new JsonObject { ["sheetId"] = s.Id.IdValue(), ["sheetNumber"] = s.SheetNumber }));
            return (JsonNode?)o;
        }, 200);
    }

    private static JsonNode ListLevels()
    {
        var doc = Doc;
        var units = doc.GetUnits();
        return Arr(new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>()
            .OrderBy(l => l.Elevation)
            .Select(l => (JsonNode?)new JsonObject
            {
                ["id"] = l.Id.IdValue(),
                ["name"] = l.Name,
                ["elevationFeet"] = RevitJson.R(l.Elevation),
                ["elevationDisplay"] = UnitFormatUtils.Format(units, SpecTypeId.Length, l.Elevation, false),
            }));
    }

    internal static ViewSchedule FindSchedule(Document doc, JsonObject p)
    {
        ViewSchedule? schedule = null;
        if (p.Long("scheduleId") is long id) schedule = doc.GetElement(Id(id)) as ViewSchedule;
        else if (p.Str("scheduleName") is { Length: > 0 } name)
            schedule = new FilteredElementCollector(doc).OfClass(typeof(ViewSchedule)).Cast<ViewSchedule>()
                .FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        else throw new BridgeException("Pass scheduleId or scheduleName.");

        return schedule ?? throw new BridgeException("Schedule not found.");
    }

    /// <summary>Up to <paramref name="max"/> rows of a schedule section, as displayed.</summary>
    internal static List<string[]> ReadSection(ViewSchedule schedule, SectionType type, int max, int skip = 0)
    {
        var rows = new List<string[]>();
        var section = schedule.GetTableData().GetSectionData(type);
        if (section is null) return rows;
        for (int r = section.FirstRowNumber + skip; r <= section.LastRowNumber && rows.Count < max; r++)
        {
            var row = new List<string>();
            for (int c = section.FirstColumnNumber; c <= section.LastColumnNumber; c++)
                row.Add(schedule.GetCellText(type, r, c));
            rows.Add(row.ToArray());
        }
        return rows;
    }

    /// <summary>Body rows that are column headings, the first data row and the number of data rows.</summary>
    internal static (int Headings, int FirstData, int DataRows) BodyLayout(ViewSchedule schedule)
    {
        var body = schedule.GetTableData().GetSectionData(SectionType.Body);
        if (body is null) return (0, 0, 0);
        bool All(int row, Func<int, int, bool> test)
        {
            for (int c = body.FirstColumnNumber; c <= body.LastColumnNumber; c++)
                if (!test(body.FirstRowNumber + row, c)) return false;
            return true;
        }
        var (headings, firstData) = ScheduleRows.Split(schedule.Definition.ShowHeaders, body.NumberOfRows,
            row => All(row, (r, c) => body.GetCellType(r, c) == CellType.Text),
            row => All(row, (r, c) => string.IsNullOrEmpty(schedule.GetCellText(SectionType.Body, r, c))));
        return (headings, firstData, Math.Max(0, body.NumberOfRows - firstData));
    }

    private static JsonNode GetScheduleData(JsonObject p)
    {
        var schedule = FindSchedule(Doc, p);
        int maxRows = Math.Max(1, p.Int("maxRows", 1000));

        int offset = Math.Max(0, p.Int("offset", 0));
        JsonArray Section(SectionType type, int max, int skip = 0) =>
            Arr(ReadSection(schedule, type, max, skip).Select(row => (JsonNode?)Arr(row.Select(cell => (JsonNode?)cell))));

        var (headings, firstData, dataRows) = BodyLayout(schedule);
        var rows = Section(SectionType.Body, maxRows, firstData + offset);
        var result = new JsonObject
        {
            ["id"] = schedule.Id.IdValue(),
            ["name"] = schedule.Name,
            ["header"] = Section(SectionType.Header, 100),
            ["columnHeadings"] = Section(SectionType.Body, headings),
            ["totalBodyRows"] = dataRows,
        };
        Paging.Describe(result, dataRows, offset, rows.Count);
        result["body"] = rows;
        return result;
    }

    // ---------------------------------------------------------------- write

    private static Parameter FindParameter(Element e, string name)
    {
        // LookupParameter returns just one of several parameters with this name, without saying so.
        var named = e.GetParameters(name);
        Parameter? parameter = null;
        if (named.Count > 0)
        {
            int pick = ParameterChoice.Pick(named.Select(x => x.IsReadOnly).ToList());
            if (pick < 0)
                throw new BridgeException(
                    $"Element {e.Id.IdValue()} has several writable parameters named '{name}': " +
                    $"{string.Join(", ", named.Where(x => !x.IsReadOnly).Select(Describe))}. " +
                    "Pass a BuiltInParameter name if one is listed; otherwise use revit_execute_csharp. Nothing was changed.");
            parameter = named[pick];
        }
        if (parameter is null && Enum.TryParse(name, true, out BuiltInParameter bip)) parameter = e.get_Parameter(bip);
        if (parameter is not null) return parameter;

        bool onType = e.Document.GetElement(e.GetTypeId()) is ElementType type &&
                      (type.LookupParameter(name) is not null ||
                       (Enum.TryParse(name, true, out BuiltInParameter tb) && type.get_Parameter(tb) is not null));
        throw new BridgeException(onType
            ? $"Parameter '{name}' is a type parameter of element {e.Id.IdValue()}; set it on type id {e.GetTypeId().IdValue()} instead."
            : $"Element {e.Id.IdValue()} has no parameter '{name}'.");
    }

    private static string Describe(Parameter p) =>
        p.Definition is InternalDefinition { BuiltInParameter: var bip } && bip != BuiltInParameter.INVALID ? bip.ToString()
        : p.IsShared ? $"shared {p.GUID}"
        : $"project or family parameter {p.Id.IdValue()}";

    private static void SetValue(Parameter parameter, string value, bool internalMode)
    {
        string name = parameter.Definition.Name;
        bool ok;
        switch (parameter.StorageType)
        {
            case StorageType.String:
                ok = parameter.Set(value);
                break;
            case StorageType.ElementId:
                if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
                    throw new BridgeException($"'{name}' expects an element id.");
                ok = parameter.Set(RevitCompat.ToElementId(id));
                break;
            case StorageType.Integer:
                if (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase)) ok = parameter.Set(1);
                else if (value.Equals("false", StringComparison.OrdinalIgnoreCase) || value.Equals("no", StringComparison.OrdinalIgnoreCase)) ok = parameter.Set(0);
                else if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) ok = parameter.Set(i);
                else ok = !internalMode && parameter.SetValueString(value);
                break;
            case StorageType.Double:
                if (internalMode)
                {
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                        throw new BridgeException($"'{name}' expects a number in internal units.");
                    ok = parameter.Set(d);
                }
                else
                {
                    ok = parameter.SetValueString(value);
                }
                break;
            default:
                throw new BridgeException($"'{name}' has no settable value.");
        }
        if (!ok) throw new BridgeException($"Revit rejected value '{value}' for '{name}' ({parameter.StorageType}).");
    }

    private static JsonNode SetParameters(JsonObject p)
    {
        var doc = Doc;
        var updates = p.ReqArray("updates");
        return RevitTransactions.Run(doc, "MCP: Set parameters", () =>
        {
            var results = new JsonArray();
            foreach (var node in updates)
            {
                var u = Params.Obj(node, "updates[]");
                long id = u.ReqLong("elementId");
                string name = u.ReqStr("parameter");
                string value = u.Str("value") ?? throw new BridgeException("Each update needs 'value'.");
                bool internalMode = string.Equals(u.Str("mode"), "internal", StringComparison.OrdinalIgnoreCase);

                var e = doc.GetElement(Id(id)) ?? throw new BridgeException($"Element {id} not found.");
                var parameter = FindParameter(e, name);
                if (parameter.IsReadOnly) throw new BridgeException($"Parameter '{name}' on element {id} is read-only.");
                SetValue(parameter, value, internalMode);
                results.Add(new JsonObject
                {
                    ["elementId"] = id,
                    ["parameter"] = parameter.Definition.Name,
                    ["newValue"] = parameter.AsValueString() ?? parameter.AsString(),
                });
            }
            return results;
        });
    }

    internal static ForgeTypeId LengthUnit(string units) => units.Trim().ToLowerInvariant() switch
    {
        "mm" or "millimeter" or "millimeters" => UnitTypeId.Millimeters,
        "cm" or "centimeter" or "centimeters" => UnitTypeId.Centimeters,
        "m" or "meter" or "meters" => UnitTypeId.Meters,
        "ft" or "feet" or "foot" => UnitTypeId.Feet,
        "in" or "inch" or "inches" => UnitTypeId.Inches,
        _ => throw new BridgeException($"Unsupported units '{units}'. Use mm, cm, m, ft or in."),
    };

    private static JsonNode CreateWalls(JsonObject p)
    {
        var doc = Doc;
        if (doc.IsFamilyDocument) throw new BridgeException("Walls can only be created in a project document.");

        var unit = LengthUnit(p.ReqStr("units"));
        double ToFt(double v) => UnitUtils.ConvertToInternalUnits(v, unit);

        var level = doc.GetElement(Id(p.ReqLong("levelId"))) as Level ?? throw new BridgeException("levelId is not a Level.");
        double height = ToFt(p.ReqDouble("height"));
        if (height <= 0) throw new BridgeException("height must be positive.");

        var wallTypeId = p.Long("wallTypeId") is long wt ? Id(wt) : doc.GetDefaultElementTypeId(ElementTypeGroup.WallType);
        if (doc.GetElement(wallTypeId) is not WallType) throw new BridgeException("wallTypeId is not a WallType.");
        bool structural = p.Bool("structural", false);
        double tolerance = App.Application.ShortCurveTolerance;

        var walls = p.ReqArray("walls");
        return RevitTransactions.Run(doc, "MCP: Create walls", () =>
        {
            var created = new JsonArray();
            int index = 0;
            foreach (var node in walls)
            {
                var w = Params.Obj(node, $"walls[{index}]");
                var s = Params.Point(w["start"], $"walls[{index}].start");
                var e = Params.Point(w["end"], $"walls[{index}].end");
                var start = new XYZ(ToFt(s[0]), ToFt(s[1]), level.Elevation);
                var end = new XYZ(ToFt(e[0]), ToFt(e[1]), level.Elevation);
                if (start.DistanceTo(end) <= tolerance) throw new BridgeException($"walls[{index}] is too short.");

                var wall = Wall.Create(doc, Line.CreateBound(start, end), wallTypeId, level.Id, height, 0, false, structural);
                created.Add(wall.Id.IdValue());
                index++;
            }
            return new JsonObject { ["createdIds"] = created };
        });
    }

    private static JsonNode DeleteElements(JsonObject p)
    {
        var doc = Doc;
        var ids = p.ReqLongs("elementIds").Select(Id).ToList();
        foreach (var id in ids)
            if (doc.GetElement(id) is null) throw new BridgeException($"Element {id.IdValue()} not found.");

        return RevitTransactions.Run(doc, "MCP: Delete elements", () =>
        {
            var deleted = doc.Delete(ids);
            return new JsonObject
            {
                ["requested"] = ids.Count,
                ["deletedCount"] = deleted.Count,
                ["deletedIds"] = Arr(deleted.Select(d => (JsonNode?)d.IdValue())),
            };
        });
    }

    // ---------------------------------------------------------------- code execution

    private static JsonNode ExecuteScript(JsonObject p)
    {
        byte[] assembly = Convert.FromBase64String(p.ReqStr("assembly"));
        string? transactionName = p.Str("transactionName");
        var output = new StringBuilder();
        var app = App;

        JsonObject response;
        if (string.IsNullOrWhiteSpace(transactionName))
        {
            object? result = ScriptRunner.Run(assembly, new object?[] { app, output });
            response = new JsonObject { ["result"] = RevitJson.ToJson(result) };
        }
        else
        {
            response = RevitTransactions.Run(Doc, transactionName!, () =>
                RevitJson.ToJson(ScriptRunner.Run(assembly, new object?[] { app, output })));
        }

        if (output.Length > 0) response["output"] = output.ToString();
        return response;
    }
}
