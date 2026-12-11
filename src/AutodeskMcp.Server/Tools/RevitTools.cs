using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AutodeskMcp.Server.Tools;

public sealed class ParameterUpdate
{
    [Description("Element id (integer).")]
    public long ElementId { get; set; }

    [Description("Parameter name as shown in Revit's Properties palette, or a BuiltInParameter name such as 'ALL_MODEL_MARK'.")]
    public string Parameter { get; set; } = "";

    [Description("New value as text. With mode 'display' numbers are read like typing into the Properties palette, " +
                 "using the project's units (e.g. '3000' or '3000 mm'). For element-id parameters pass the id.")]
    public string Value { get; set; } = "";

    [Description("'display' (default): parse like the UI, in project units. 'internal': value is a number in Revit internal units (feet, radians, ...).")]
    public string? Mode { get; set; }
}

public sealed class WallSpec
{
    [Description("Start point [x, y] in the tool's 'units'.")]
    public double[] Start { get; set; } = Array.Empty<double>();

    [Description("End point [x, y] in the tool's 'units'.")]
    public double[] End { get; set; } = Array.Empty<double>();
}

public sealed class LevelSpec
{
    [Description("Elevation in the tool's 'units', measured from the project's internal origin (the same zero as revit_list_levels).")]
    public double Elevation { get; set; }

    [Description("Level name. Must not be used by another level. Revit numbers it itself when omitted.")]
    public string? Name { get; set; }
}

public sealed class GridSpec
{
    [Description("Start point [x, y] in the tool's 'units'.")]
    public double[] Start { get; set; } = Array.Empty<double>();

    [Description("End point [x, y] in the tool's 'units'.")]
    public double[] End { get; set; } = Array.Empty<double>();

    [Description("Grid name or number. Must not be used by another grid. Revit numbers it itself when omitted.")]
    public string? Name { get; set; }
}

public sealed class RoomSpec
{
    [Description("A point [x, y] in the tool's 'units', inside a closed boundary on the level.")]
    public double[] Point { get; set; } = Array.Empty<double>();

    [Description("Room name.")]
    public string? Name { get; set; }

    [Description("Room number.")]
    public string? Number { get; set; }
}

public sealed class InstanceSpec
{
    [Description("Family type id (the id of a type from revit_list_families, not of the family).")]
    public long FamilyTypeId { get; set; }

    [Description("Point [x, y] in the tool's 'units'. An optional third number is the height above the level. " +
                 "For a door or window the point is snapped onto the wall's location line.")]
    public double[] Point { get; set; } = Array.Empty<double>();

    [Description("Rotation in degrees, counterclockwise, for furniture and other free-standing families. Not for doors or windows.")]
    public double? Rotation { get; set; }

    [Description("Wall id to put a door or window in. Omit to use the nearest wall on the level.")]
    public long? HostId { get; set; }
}

public sealed class FloorSpec
{
    [Description("Corners [[x, y], ...] of a closed outline, in the tool's 'units', in order around the edge. At least 3, straight edges, " +
                 "not crossing itself. Do not repeat the first corner at the end.")]
    public List<double[]> Boundary { get; set; } = new();

    [Description("Floor type id (revit_list_elements category 'OST_Floors' typesOnly=true). Defaults to the document's default floor type.")]
    public long? FloorTypeId { get; set; }
}

public sealed class RoofSpec
{
    [Description("Corners [[x, y], ...] of a closed outline, in the tool's 'units', in order around the edge. At least 3, straight edges, " +
                 "not crossing itself. Do not repeat the first corner at the end.")]
    public List<double[]> Boundary { get; set; } = new();

    [Description("Roof type id (revit_list_elements category 'OST_Roofs' typesOnly=true). Defaults to the document's default roof type.")]
    public long? RoofTypeId { get; set; }

    [Description("Slope of every edge in degrees, 0 up to 90 (not including 90). Overrides the call's 'slope' for this roof.")]
    public double? Slope { get; set; }
}

public sealed class BeamSpec
{
    [Description("Type id of a structural framing family, from revit_list_families.")]
    public long FamilyTypeId { get; set; }

    [Description("Start point [x, y] in the tool's 'units'. An optional third number is the height above the level.")]
    public double[] Start { get; set; } = Array.Empty<double>();

    [Description("End point [x, y] in the tool's 'units'. An optional third number is the height above the level.")]
    public double[] End { get; set; } = Array.Empty<double>();
}

public sealed class DimensionReference
{
    [Description("Element id of a grid, a wall, or a family instance (column, door, window, furniture).")]
    public long ElementId { get; set; }

    [Description("Which part to measure to. Wall: 'exterior' (default) or 'interior' face; these are Revit's two sides of the wall, set by the " +
                 "direction it was drawn, not necessarily the inside and outside of a room. Family instance: 'center' (default, the " +
                 "centre plane facing the dimension line), 'left', 'right', 'front' or 'back'. Not used for grids.")]
    public string? Side { get; set; }
}

public sealed class RevitDimensionSpec
{
    [Description("Elements to measure between, in order along the line; at least 2. More than 2 makes a chain of segments.")]
    public List<DimensionReference> References { get; set; } = new();

    [Description("Start of the dimension line [x, y] in the tool's 'units'. The line should run across the elements, square to them.")]
    public double[] Start { get; set; } = Array.Empty<double>();

    [Description("End of the dimension line [x, y] in the tool's 'units'.")]
    public double[] End { get; set; } = Array.Empty<double>();
}

public sealed class ViewSpec
{
    [Description("'floorPlan', 'ceilingPlan', 'structuralPlan', '3d' (isometric), 'drafting' or 'duplicate'.")]
    public string Kind { get; set; } = "";

    [Description("Level id; required for the plan kinds.")]
    public long? LevelId { get; set; }

    [Description("View to copy; required for 'duplicate'.")]
    public long? SourceViewId { get; set; }

    [Description("For 'duplicate': 'plain' (default), 'withDetailing' or 'dependent'.")]
    public string? Duplicate { get; set; }

    [Description("Optional view name; must be unique. Revit names the view if omitted.")]
    public string? Name { get; set; }

    [Description("Optional scale denominator, e.g. 100 for 1:100.")]
    public int? Scale { get; set; }

    [Description("Optional view template id (revit_list_views templatesOnly=true).")]
    public long? TemplateId { get; set; }

    [Description("Optional view family type id; defaults to the first type of the kind.")]
    public long? ViewFamilyTypeId { get; set; }
}

public sealed class SheetSpec
{
    [Description("Sheet number; must be unique.")]
    public string Number { get; set; } = "";

    [Description("Sheet name.")]
    public string Name { get; set; } = "";

    [Description("Title block type id (revit_list_elements category 'OST_TitleBlocks' typesOnly=true). Defaults to the project's default title block, or none.")]
    public long? TitleBlockTypeId { get; set; }
}

public sealed class PlacementSpec
{
    [Description("View, legend or schedule id.")]
    public long ViewId { get; set; }

    [Description("Position [x, y] on the sheet in the tool's 'units': the viewport's center, or a schedule's upper-left corner. Defaults to the sheet's center.")]
    public double[]? Center { get; set; }
}

public sealed class ViewportMove
{
    [Description("Viewport id (see revit_get_sheet), not the view id.")]
    public long ViewportId { get; set; }

    [Description("New viewport center [x, y] on the sheet in the tool's 'units'.")]
    public double[] Center { get; set; } = Array.Empty<double>();
}

public sealed class FamilyLoadSpec
{
    [Description("Family file relative to a family folder, e.g. 'Doors/M_Door-Single.rfa' (see revit_list_family_files).")]
    public string File { get; set; } = "";

    [Description("Which family folder; only needed if the same file name exists in several.")]
    public string? Folder { get; set; }

    [Description("Load only these types (for families with type catalogs). Omit to load the family.")]
    public string[]? Types { get; set; }
}

[McpServerToolType]
public sealed class RevitTools(HostGateway gateway, ScriptCompiler compiler)
{
    private const string DryRunDesc = "Preview only: run the whole edit, report what it would do (and any Revit refusal), then undo it. Nothing is changed or added to the Undo list. Default false.";
    private const string InstanceDesc = "Optional Revit instanceId from list_autodesk_instances; needed only when several Revit sessions are running.";

    private Task<string> Call(string? instanceId, string method, object? p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.Revit, instanceId, method, p, ct);

    [McpServerTool(Name = "revit_get_session_info", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Revit version, open documents, active document and view, project length units, and selection count.")]
    public Task<string> SessionInfo([Description(InstanceDesc)] string? instanceId = null, CancellationToken ct = default)
        => Call(instanceId, "session_info", null, ct);

    [McpServerTool(Name = "revit_list_elements", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Finds elements in the active document. Filters combine with AND. Returns id, name, category, " +
                 "type, level and location (feet). Use revit_get_elements for parameters.")]
    public Task<string> ListElements(
        [Description("Category: BuiltInCategory name (e.g. 'OST_Walls') or the category name in the document's language (e.g. 'Walls').")] string? category = null,
        [Description("Revit API class name, e.g. 'Wall', 'FamilyInstance', 'Level', 'ViewSheet'.")] string? className = null,
        [Description("Only elements visible in this view id.")] long? viewId = null,
        [Description("true: element types (wall types, family symbols); false (default): placed instances.")] bool typesOnly = false,
        [Description("Case-insensitive substring of the element name.")] string? nameContains = null,
        [Description("Max results (default 200, max 5000).")] int limit = 200,
        [Description("Results to skip, for paging.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_elements", new { category, className, viewId, typesOnly, nameContains, limit, offset }, ct);

    [McpServerTool(Name = "revit_get_elements", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Full details of elements by id: category, type, level, location, bounding box and parameters " +
                 "(value as shown in the UI plus storage type and raw value).")]
    public Task<string> GetElements(
        [Description("Element ids.")] long[] elementIds,
        [Description("Include instance parameters (default true).")] bool includeParameters = true,
        [Description("Also include the element type's parameters (default false).")] bool includeTypeParameters = false,
        [Description("Return only these parameters (names as in Revit, or BuiltInParameter names). Much smaller replies.")] string[]? parameterNames = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "get_elements", new { elementIds, includeParameters, includeTypeParameters, parameterNames }, ct);

    [McpServerTool(Name = "revit_get_selection", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Ids and summaries of the elements currently selected in the Revit UI.")]
    public Task<string> GetSelection(
        [Description("Maximum elements (default 200).")] int limit = 200,
        [Description("Elements to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "get_selection", new { limit, offset }, ct);

    [McpServerTool(Name = "revit_set_selection", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Selects the given elements in the Revit UI (does not change the model). Pass an empty list to clear.")]
    public Task<string> SetSelection(
        [Description("Element ids to select.")] long[] elementIds,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "set_selection", new { elementIds }, ct);

    [McpServerTool(Name = "revit_list_views", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists views and sheets with id, name, view type, level and sheet number; 'placedOn' gives the sheets a view or schedule is on. View templates are excluded unless asked for.")]
    public Task<string> ListViews(
        [Description("Optional ViewType filter, e.g. 'FloorPlan', 'Section', 'ThreeD', 'DrawingSheet', 'Schedule'.")] string? viewType = null,
        [Description("Also list view templates.")] bool includeTemplates = false,
        [Description("List only view templates.")] bool templatesOnly = false,
        [Description("Optional part of the view name.")] string? nameContains = null,
        [Description("Maximum views (default 200).")] int limit = 200,
        [Description("Views to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_views", new { viewType, includeTemplates, templatesOnly, nameContains, limit, offset }, ct);

    [McpServerTool(Name = "revit_list_levels", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists levels with id, name and elevation (feet and project display units).")]
    public Task<string> ListLevels([Description(InstanceDesc)] string? instanceId = null, CancellationToken ct = default)
        => Call(instanceId, "list_levels", null, ct);

    [McpServerTool(Name = "revit_get_schedule_data", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a schedule's cells as text rows, as displayed in Revit: 'header' (title), 'columnHeadings' and " +
                 "'body' (data rows, including group titles and totals). When a schedule has no blank row under its headings, " +
                 "'columnHeadings' is empty and the headings are the first body rows.")]
    public Task<string> GetScheduleData(
        [Description("Schedule view id. Either this or scheduleName is required.")] long? scheduleId = null,
        [Description("Exact schedule name.")] string? scheduleName = null,
        [Description("Max body rows (default 200).")] int maxRows = 200,
        [Description("Body rows to skip; use the previous reply's nextOffset.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "get_schedule_data", new { scheduleId, scheduleName, maxRows, offset }, ct);

    private Task<string> Batch(string? instanceId, string method, object p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.Revit, instanceId, method, p, ct, HostGateway.LongTimeout);

    [McpServerTool(Name = "revit_get_sheet", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("A sheet's outline, title blocks, viewports (id, view, detail number, center, outline) and placed schedules. " +
                 "Use the outlines to lay out views without overlap.")]
    public Task<string> GetSheet(
        [Description("Sheet id (revit_list_views viewType 'DrawingSheet').")] long sheetId,
        [Description("Unit for returned positions: 'mm' (default), 'cm', 'm', 'ft' or 'in'.")] string units = "mm",
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "get_sheet", new { sheetId, units }, ct);

    [McpServerTool(Name = "revit_open_view", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Switches the Revit window to a view or sheet (does not change the model).")]
    public Task<string> OpenView(
        [Description("View or sheet id.")] long viewId,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "open_view", new { viewId }, ct);

    [McpServerTool(Name = "revit_create_views", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates floor, ceiling and structural plans, isometric 3D and drafting views, or duplicates views, in one undoable " +
                 "transaction. Sections, elevations and area plans are not covered (use revit_execute_csharp). Rename or " +
                 "change views later with revit_set_parameters; remove them with revit_delete_elements. A scale that a view template " +
                 "controls is refused.")]
    public Task<string> CreateViews(
        [Description("Views to create.")] List<ViewSpec> views,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_views", new { views, dryRun }, ct);

    [McpServerTool(Name = "revit_create_sheets", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates sheets with number, name and title block in one undoable transaction; all are created or none. " +
                 "Renumber or rename later with revit_set_parameters.")]
    public Task<string> CreateSheets(
        [Description("Sheets to create.")] List<SheetSpec> sheets,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_sheets", new { sheets, dryRun }, ct);

    [McpServerTool(Name = "revit_place_views", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Places views, legends and schedules on a sheet in one undoable transaction and returns the new viewports with " +
                 "their outlines. A view (other than a legend or schedule) can be on only one sheet. Deleting a viewport with " +
                 "revit_delete_elements takes the view off the sheet; deleting the view also removes its viewport.")]
    public Task<string> PlaceViews(
        [Description("Sheet id.")] long sheetId,
        [Description("Length unit of positions on the paper: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("What to place and where. Without a center, items land on top of each other in the middle.")] List<PlacementSpec> placements,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "place_views", new { sheetId, units, placements, dryRun }, ct);

    [McpServerTool(Name = "revit_move_viewports", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Moves viewports on their sheets in one undoable transaction. Returns the new outlines.")]
    public Task<string> MoveViewports(
        [Description("Length unit of the centers: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Viewports to move.")] List<ViewportMove> moves,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "move_viewports", new { units, moves, dryRun }, ct);

    [McpServerTool(Name = "revit_tag_elements", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Tags elements, rooms, spaces or areas in a view, in one undoable transaction. Pass elementIds, or a category " +
                 "to tag everything of it visible in the view. Rooms, spaces and areas are tagged in plan views only. Elements already tagged there, not visible or not placed are " +
                 "skipped and listed with the reason; any other failure changes nothing. The tag family must be loaded.")]
    public Task<string> TagElements(
        [Description("View to tag in: a plan, section, elevation, drafting or locked 3D view.")] long viewId,
        [Description("Elements to tag. Either this or category.")] long[]? elementIds = null,
        [Description("Category to tag, e.g. 'OST_Doors' or 'OST_Rooms'.")] string? category = null,
        [Description("Tag type id. Omit for Revit's default tag for the category.")] long? tagTypeId = null,
        [Description("Draw a leader (default false).")] bool leader = false,
        [Description("'horizontal' (default) or 'vertical'. Ignored for room, space and area tags.")] string? orientation = null,
        [Description("Shift [x, y] of each tag from the element, in model distances given in 'units'. With a leader it positions the tag head.")] double[]? offset = null,
        [Description("Unit of offset: 'mm', 'cm', 'm', 'ft' or 'in'.")] string? units = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "tag_elements", new { viewId, elementIds, category, tagTypeId, leader, orientation, offset, units, dryRun }, ct);

    [McpServerTool(Name = "revit_list_families", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Loaded families (doors, furniture, tags, ...) with category, types and instance counts; paged. System families " +
                 "such as walls and floors are not families here: use revit_list_elements with typesOnly=true.")]
    public Task<string> ListFamilies(
        [Description("Optional category, e.g. 'OST_Doors'.")] string? category = null,
        [Description("Optional part of the family name.")] string? nameContains = null,
        [Description("Include each family's types (default true).")] bool includeTypes = true,
        [Description("Maximum families (default 100).")] int limit = 100,
        [Description("Families to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "list_families", new { category, nameContains, includeTypes, limit, offset }, ct);

    [McpServerTool(Name = "revit_audit_families", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Audits loaded families: counts per category, families and types without placed instances (with Revit's own " +
                 "purge verdict on 2024 and later), in-place families and names that look like copies. Deletes nothing.")]
    public Task<string> AuditFamilies(
        [Description("Maximum entries listed per finding (default 100); totals are always complete.")] int limit = 100,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "audit_families", new { limit }, ct);

    [McpServerTool(Name = "revit_list_family_files", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("The folders families may be loaded from and the .rfa files in them.")]
    public Task<string> ListFamilyFiles(
        [Description("Optional part of the file or sub-folder name.")] string? nameContains = null,
        [Description("Maximum files (default 200).")] int limit = 200,
        [Description("Files to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "list_family_files", new { nameContains, limit, offset }, ct);

    [McpServerTool(Name = "revit_load_families", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Loads families from the allowed family folders in one undoable transaction. A family already in the project " +
                 "is kept unless overwrite is true. Any file that cannot be loaded cancels the whole call.")]
    public Task<string> LoadFamilies(
        [Description("Families to load.")] List<FamilyLoadSpec> families,
        [Description("Replace families that are already loaded with the file's version (default false).")] bool overwrite = false,
        [Description("With overwrite: also replace parameter values of existing types (default false).")] bool overwriteParameterValues = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "load_families", new { families, overwrite, overwriteParameterValues, dryRun }, ct);

    [McpServerTool(Name = "revit_list_links", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Linked Revit models: load status, path, attachment, nesting, and each placed instance's origin, rotation and " +
                 "pinned state. CAD links are not included.")]
    public Task<string> ListLinks(
        [Description("Unit for origins: 'mm' (default), 'cm', 'm', 'ft' or 'in'.")] string units = "mm",
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_links", new { units }, ct);

    [McpServerTool(Name = "revit_list_linked_elements", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Elements of a loaded linked model, by category or class, with locations and bounding boxes in the host " +
                 "model's coordinates; paged. Linked models cannot be edited, and the returned linked...Id values must not be passed to other revit_ tools.")]
    public Task<string> ListLinkedElements(
        [Description("Link instance id (instanceId under revit_list_links).")] long linkInstanceId,
        [Description("Category, e.g. 'OST_Walls'. This or className is required.")] string? category = null,
        [Description("API class name, e.g. 'Wall' or 'Level'.")] string? className = null,
        [Description("Optional part of the element name.")] string? nameContains = null,
        [Description("Include instance parameters (default false).")] bool includeParameters = false,
        [Description("Unit for coordinates: 'mm' (default), 'cm', 'm', 'ft' or 'in'.")] string units = "mm",
        [Description("Maximum elements (default 100).")] int limit = 100,
        [Description("Elements to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "list_linked_elements",
            new { linkInstanceId, category, className, nameContains, includeParameters, units, limit, offset }, ct);

    [McpServerTool(Name = "revit_reload_links", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Reloads linked Revit models from their current paths. This CANNOT be undone and may clear Revit's Undo " +
                 "history. Each link reports its own result.")]
    public Task<string> ReloadLinks(
        [Description("Link type ids (linkTypeId under revit_list_links).")] long[] linkTypeIds,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "reload_links", new { linkTypeIds }, ct);

    [McpServerTool(Name = "revit_save_document", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Saves the active Revit document in place (it never saves under another name). Revit first shows a Yes/No dialog " +
                 "that only the person at the computer can answer; if they decline, nothing happens. This overwrites the file on disk " +
                 "and CANNOT be undone. For a workshared model it saves the local file only; use revit_sync_with_central to send " +
                 "changes to the central model. Wait for the person to answer before asking again.")]
    public Task<string> SaveDocument(
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "save_document", new { }, ct);

    [McpServerTool(Name = "revit_sync_with_central", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Synchronises the active workshared Revit document with its central model (it then saves the local file). Revit " +
                 "first shows a Yes/No dialog that only the person at the computer can answer; if they decline, nothing happens. " +
                 "Other users see the changes and this CANNOT be undone. Wait for the person to answer before asking again.")]
    public Task<string> SyncWithCentral(
        [Description("Comment stored with the synchronisation (shown in the central model's history).")] string? comment = null,
        [Description("Relinquish everything you borrowed or own after the sync (default false).")] bool relinquishAll = false,
        [Description("Compact the central file, which is slower (default false).")] bool compact = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "sync_with_central", new { comment, relinquishAll, compact }, ct);

    [McpServerTool(Name = "revit_list_warnings", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the model's Revit warnings (the ones in Manage > Inspect > Review Warnings) with the elements involved, plus the " +
                 "most common descriptions with counts. Changes nothing. Paged.")]
    public Task<string> ListWarnings(
        [Description("Only warnings whose description contains this text (any case).")] string? descriptionContains = null,
        [Description("Maximum warnings returned (default 100).")] int limit = 100,
        [Description("Warnings to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "list_warnings", new { descriptionContains, limit, offset }, ct);

    [McpServerTool(Name = "revit_model_statistics", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Size and content of the active model: element counts by category, types, levels, grids, views, sheets, schedules, " +
                 "rooms (placed, not placed, not enclosed), links, CAD imports, in-place families, worksets, warnings and file size. " +
                 "Changes nothing.")]
    public Task<string> ModelStatistics(
        [Description("Also count annotation elements (tags, dimensions, text). Default false: model elements only.")] bool includeAnnotations = false,
        [Description("Maximum categories listed (default 50, largest first).")] int limit = 50,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "model_statistics", new { includeAnnotations, limit }, ct);

    [McpServerTool(Name = "revit_parameter_fill_check", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("For each category and parameter name, counts the elements where the parameter is filled, empty (no value or blank " +
                 "text) or missing (the element has no such parameter), and lists the element ids of the empty and missing ones. " +
                 "Type parameters count when the element itself has none. A number of 0 counts as filled. Changes nothing.")]
    public Task<string> ParameterFillCheck(
        [Description("Categories, e.g. ['OST_Doors','OST_Rooms'] or UI names (at most 20).")] string[] categories,
        [Description("Parameter names to check, as shown in Revit, or BuiltInParameter names (at most 20).")] string[] parameterNames,
        [Description("Also look at type parameters when the element has no such parameter (default true).")] bool includeTypeParameters = true,
        [Description("Only elements visible in this view id.")] long? viewId = null,
        [Description("Maximum ids listed per finding (default 100); counts are always complete.")] int limit = 100,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "parameter_fill_check", new { categories, parameterNames, includeTypeParameters, viewId, limit }, ct);

    [McpServerTool(Name = "revit_model_health", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("A quick health check of the active model: warnings, rooms not placed or not enclosed, in-place families, imported CAD, " +
                 "links that are not loaded, and views not on any sheet. Each check says ok or attention, with a count and some " +
                 "element ids. Changes nothing. For unused families use revit_audit_families; for empty parameters use " +
                 "revit_parameter_fill_check.")]
    public Task<string> ModelHealth(
        [Description("Maximum ids listed per check (default 50).")] int limit = 50,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "model_health", new { limit }, ct);

    [McpServerTool(Name = "revit_quantity_takeoff", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Counts and sums length, area and volume for categories, grouped by type, level and/or material, in the " +
                 "units you ask for. Excludes non-primary design options, nested sub-components, demolished elements and " +
                 "unplaced rooms, and reports how many of each it left out. Linked models are not included.")]
    public Task<string> QuantityTakeoff(
        [Description("Categories, e.g. ['OST_Walls','OST_Floors'] or UI names.")] string[] categories,
        [Description("Any of 'type' (default), 'level', 'material'.")] string[]? groupBy = null,
        [Description("Length unit; area and volume use its square and cube: 'm' (default), 'mm', 'cm', 'ft' or 'in'.")] string units = "m",
        [Description("Include elements in non-primary design options.")] bool includeDesignOptions = false,
        [Description("Include nested sub-components of families.")] bool includeNested = false,
        [Description("Include demolished elements.")] bool includeDemolished = false,
        [Description("Maximum groups returned (default 500).")] int maxGroups = 500,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "quantity_takeoff",
            new { categories, groupBy, units, includeDesignOptions, includeNested, includeDemolished, maxGroups }, ct);

    [McpServerTool(Name = "revit_create_schedule", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a schedule or a material take-off schedule for a category, in one undoable transaction. Field names " +
                 "are the ones Revit shows (in Revit's language); an unknown or empty field list is refused with the available " +
                 "names. Read the result with revit_get_schedule_data, export it with revit_export_schedule, and place it with " +
                 "revit_place_views.")]
    public Task<string> CreateSchedule(
        [Description("Category, e.g. 'OST_Walls'.")] string category,
        [Description("Schedule name; must be unique.")] string name,
        [Description("Field names in column order, e.g. ['Family and Type','Count'] or ['Material: Name','Material: Area'].")] string[] fields,
        [Description("'regular' (default) or 'materialTakeoff'.")] string kind = "regular",
        [Description("Fields (also in 'fields') to sort and group by, in order.")] string[]? sortBy = null,
        [Description("Fields (also in 'fields') to total.")] string[]? totals = null,
        [Description("One row per element (default true). False collapses rows that sort together.")] bool itemize = true,
        [Description("Show a grand total row.")] bool grandTotal = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_schedule", new { category, name, fields, kind, sortBy, totals, itemize, grandTotal, dryRun }, ct);

    private const string FileNameDesc = "Optional file name without folder; the extension is added. Existing files are never overwritten.";

    private Task<string> Export(string? instanceId, string method, object p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.Revit, instanceId, method, p, ct, HostGateway.LongTimeout);

    [McpServerTool(Name = "revit_export_pdf", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Exports views or sheets to PDF in the export folder (see list_autodesk_instances). Does not change the model. " +
                 "Returns the paths written.")]
    public Task<string> ExportPdf(
        [Description("View or sheet ids (see revit_list_views).")] long[] viewIds,
        [Description(FileNameDesc + " Used only when combine is true; otherwise Revit names each file.")] string? fileName = null,
        [Description("true (default): one PDF; false: one PDF per view.")] bool combine = true,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_pdf", new { viewIds, fileName, combine }, ct);

    [McpServerTool(Name = "revit_export_dwg", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Exports views or sheets to DWG in the export folder. Does not change the model. Returns the paths written.")]
    public Task<string> ExportDwg(
        [Description("View or sheet ids (see revit_list_views).")] long[] viewIds,
        [Description(FileNameDesc + " With several views Revit adds each view's name.")] string? fileName = null,
        [Description("Name of a DWG export setup saved in the project. Omit for Revit's defaults.")] string? setupName = null,
        [Description("DWG format, e.g. 'R2013' or 'R2018'. Omit for the setup's or Revit's default.")] string? version = null,
        [Description("true: views on a sheet are merged into the sheet's file; false: written as xref files. Default true without a setupName.")] bool? mergeViews = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_dwg", new { viewIds, fileName, setupName, version, mergeViews }, ct);

    [McpServerTool(Name = "revit_export_ifc", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Exports the active project to IFC in the export folder. The model is left unchanged. Large models take several minutes.")]
    public Task<string> ExportIfc(
        [Description(FileNameDesc)] string? fileName = null,
        [Description("IFC version, e.g. 'IFC2x3CV2', 'IFC4RV' or 'IFC4DTV'. Omit for Revit's default.")] string? version = null,
        [Description("Only export what this view shows.")] long? viewId = null,
        [Description("Include base quantities (default false).")] bool baseQuantities = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_ifc", new { fileName, version, viewId, baseQuantities }, ct);

    [McpServerTool(Name = "revit_export_nwc", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Exports the active project to a Navisworks cache file (.nwc) in the export folder. The model is left unchanged. " +
                 "Needs Autodesk's \"Navisworks NWC Export Utility\" for this Revit year installed in Revit (a separate download); " +
                 "without it the call fails and says so. Large models take several minutes.")]
    public Task<string> ExportNwc(
        [Description(FileNameDesc)] string? fileName = null,
        [Description("Only export what this 3D view shows. Omit for the whole model.")] long? viewId = null,
        [Description("Include linked Revit models (default false).")] bool exportLinks = false,
        [Description("'Shared' or 'Internal' coordinates. Omit for Revit's default.")] string? coordinates = null,
        [Description("Divide the file into one part per level (default false).")] bool divideFileIntoLevels = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_nwc", new { fileName, viewId, exportLinks, coordinates, divideFileIntoLevels }, ct);

    [McpServerTool(Name = "revit_export_schedule", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Writes a whole schedule, as displayed in Revit (title, column headings, then every data row; the blank row " +
                 "under the headings is left out), to a CSV or XLSX file in the export folder. Does not change the model.")]
    public Task<string> ExportSchedule(
        [Description("Schedule view id. Either this or scheduleName is required.")] long? scheduleId = null,
        [Description("Exact schedule name.")] string? scheduleName = null,
        [Description("'csv' (default) or 'xlsx'.")] string format = "csv",
        [Description(FileNameDesc + " Defaults to the schedule name.")] string? fileName = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_schedule", new { scheduleId, scheduleName, format, fileName }, ct);

    [McpServerTool(Name = "revit_set_parameters", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Sets parameter values on elements in one undoable transaction. All updates succeed or none are applied.")]
    public Task<string> SetParameters(
        [Description("Updates to apply.")] List<ParameterUpdate> updates,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "set_parameters", new { updates, dryRun }, ct);

    [McpServerTool(Name = "revit_create_walls", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates straight walls on a level in one undoable transaction. Returns the new element ids.")]
    public Task<string> CreateWalls(
        [Description("Walls to create.")] List<WallSpec> walls,
        [Description("Length unit of all coordinates and height: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Base level id (see revit_list_levels).")] long levelId,
        [Description("Unconnected wall height in 'units'.")] double height,
        [Description("Wall type id (see revit_list_elements category 'OST_Walls' typesOnly=true). Defaults to the document's default wall type.")] long? wallTypeId = null,
        [Description("Create as structural walls (default false).")] bool structural = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_walls", new { walls, units, levelId, height, wallTypeId, structural, dryRun }, ct);

    [McpServerTool(Name = "revit_create_levels", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates levels at given elevations in one undoable transaction; all are created or none. Optionally creates a floor " +
                 "plan view for each. Rename or move levels later with revit_set_parameters.")]
    public Task<string> CreateLevels(
        [Description("Levels to create.")] List<LevelSpec> levels,
        [Description("Length unit of the elevations: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Also create a floor plan view for each new level (default false).")] bool createFloorPlans = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_levels", new { levels, units, createFloorPlans, dryRun }, ct);

    [McpServerTool(Name = "revit_create_grids", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates straight grid lines in one undoable transaction; all are created or none. Arcs and multi-segment grids " +
                 "are not covered (use revit_execute_csharp).")]
    public Task<string> CreateGrids(
        [Description("Grids to create.")] List<GridSpec> grids,
        [Description("Length unit of all coordinates: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_grids", new { grids, units, dryRun }, ct);

    [McpServerTool(Name = "revit_create_rooms", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates rooms on a level in one undoable transaction; all are created or none. Give points inside closed " +
                 "boundaries (walls, room-separation lines), and/or fillLevel to place a room in every closed boundary on the " +
                 "level that has none. A point that is not enclosed makes the whole call fail with its index. Rooms use the " +
                 "active view's phase.")]
    public Task<string> CreateRooms(
        [Description("Level id (see revit_list_levels).")] long levelId,
        [Description("Rooms to create at points. Needs 'units'.")] List<RoomSpec>? rooms = null,
        [Description("Length unit of the points: 'mm', 'cm', 'm', 'ft' or 'in'. Required with 'rooms'.")] string? units = null,
        [Description("Also create a room in every enclosed region on the level that has none (default false). Regions that already have a room are skipped and counted.")] bool fillLevel = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_rooms", new { levelId, rooms, units, fillLevel, dryRun }, ct);

    [McpServerTool(Name = "revit_create_family_instances", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Places loaded family types on a level in one undoable transaction; all are placed or none. Covers furniture, " +
                 "columns, equipment and other families placed by a point, and doors and windows, which go into a wall. " +
                 "Families placed on faces, work planes, along curves (beams) or between levels are refused (use " +
                 "revit_execute_csharp). Load missing families first with revit_load_families.")]
    public Task<string> CreateFamilyInstances(
        [Description("Level id (see revit_list_levels). Walls hosting doors and windows are looked for on this level.")] long levelId,
        [Description("Length unit of all coordinates: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Instances to place.")] List<InstanceSpec> instances,
        [Description("How far a door or window point may be from its wall, in 'units' (default 0.5 m).")] double? maxHostDistance = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_family_instances", new { levelId, units, instances, maxHostDistance, dryRun }, ct);

    [McpServerTool(Name = "revit_create_floors", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates flat floors from closed outlines on a level in one undoable transaction; all are created or none. " +
                 "Straight edges only; sloped floors, openings and curved edges are not covered (use revit_execute_csharp).")]
    public Task<string> CreateFloors(
        [Description("Level id (see revit_list_levels).")] long levelId,
        [Description("Length unit of all coordinates: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Floors to create.")] List<FloorSpec> floors,
        [Description("Height of the floor above the level, in 'units' (default 0).")] double? heightOffset = null,
        [Description("Create as structural floors (default false).")] bool structural = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_floors", new { levelId, units, floors, heightOffset, structural, dryRun }, ct);

    [McpServerTool(Name = "revit_create_roofs", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates roofs by footprint from closed outlines on a level in one undoable transaction; all are created or none. " +
                 "Every edge slopes by the same angle (0 gives a flat roof). Mixed slopes, gables, extrusion roofs and openings " +
                 "are not covered (use revit_execute_csharp).")]
    public Task<string> CreateRoofs(
        [Description("Level id of the roof's base (see revit_list_levels).")] long levelId,
        [Description("Length unit of all coordinates: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Roofs to create.")] List<RoofSpec> roofs,
        [Description("Slope of every edge in degrees (default 0, flat), 0 up to 90 (not including 90).")] double? slope = null,
        [Description("Height of the roof base above the level, in 'units' (default 0).")] double? heightOffset = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_roofs", new { levelId, units, roofs, slope, heightOffset, dryRun }, ct);

    [McpServerTool(Name = "revit_create_beams", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Places straight structural framing (beams) between two points in one undoable transaction; all are placed or none. " +
                 "The family must be loaded (revit_load_families, revit_list_families).")]
    public Task<string> CreateBeams(
        [Description("Level id the beams belong to (see revit_list_levels).")] long levelId,
        [Description("Length unit of all coordinates: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Beams to place.")] List<BeamSpec> beams,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_beams", new { levelId, units, beams, dryRun }, ct);

    [McpServerTool(Name = "revit_create_dimensions", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates linear dimensions in a plan view in one undoable transaction; all are created or none. Each dimension " +
                 "measures between grids, wall faces and family instances (column, door and window centres or edges) along a " +
                 "line you give, which must run square to them (references that are not are refused). Returns the measured values in 'units'. Section, elevation and " +
                 "3D views, and other element kinds, are not covered (use revit_execute_csharp).")]
    public Task<string> CreateDimensions(
        [Description("Plan view id (revit_list_views). The elements must be visible in it.")] long viewId,
        [Description("Length unit of the line points and returned values: 'mm', 'cm', 'm', 'ft' or 'in'.")] string units,
        [Description("Dimensions to create.")] List<RevitDimensionSpec> dimensions,
        [Description("Dimension type id. Defaults to the project's default linear dimension type.")] long? dimensionTypeId = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_dimensions", new { viewId, units, dimensions, dimensionTypeId, dryRun }, ct);

    [McpServerTool(Name = "revit_delete_elements", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Deletes elements in one undoable transaction. Revit also deletes dependents (e.g. hosted doors); " +
                 "all deleted ids are returned.")]
    public Task<string> DeleteElements(
        [Description("Element ids to delete.")] long[] elementIds,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "delete_elements", new { elementIds, dryRun }, ct);

    [McpServerTool(Name = "revit_execute_csharp", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Runs a C# method body inside Revit on the API thread, for anything the other tools cannot do. " +
        "Variables in scope: uiapp (UIApplication), app (Application), uidoc (UIDocument, may be null), " +
        "doc (Document, may be null), output (StringBuilder for log text). Namespaces imported: System, " +
        "System.Collections.Generic, System.Linq, System.Text, Autodesk.Revit.DB, Autodesk.Revit.UI. " +
        "Use 'return <value>;' to return data (primitives, collections, anonymous objects, Elements, XYZ...). " +
        "If transactionName is given the code runs inside that transaction (committed on success, rolled back on " +
        "exception) and must not start its own Transaction. Omit it for read-only code or when managing transactions yourself. " +
        "Revit internal units are feet and radians; convert with UnitUtils. " +
        "Code without a transactionName is read-only: you may run it straight away, but then put the code in your answer so the user sees what ran. " +
        "Show code that changes the model (a transactionName) first and wait for a yes. It runs with the user's Windows rights.")]
    public async Task<string> ExecuteCSharp(
        [Description("C# statements forming a method body.")] string code,
        [Description("Wrap the code in a transaction with this name (shown in Undo).")] string? transactionName = null,
        [Description("Additional using directives, e.g. 'Autodesk.Revit.DB.Structure'.")] string[]? usings = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
    {
        var instance = gateway.Resolve(HostGateway.Revit, instanceId);
        var compiled = await compiler.CompileForAsync(instance, ScriptCompiler.WrapRevit(code, usings), ct);
        if (!compiled.Success) throw new McpException(ScriptCompiler.FormatErrors(compiled));

        var result = await gateway.CallNodeAsync(instance, "execute_script", new JsonObject
        {
            ["assembly"] = Convert.ToBase64String(compiled.Assembly!),
            ["transactionName"] = transactionName,
        }, ct);
        return ResponseShaper.Render(result);
    }
}
