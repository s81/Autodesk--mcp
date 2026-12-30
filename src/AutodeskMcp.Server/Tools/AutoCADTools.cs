using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AutodeskMcp.Server.Tools;

public sealed class EntitySpec
{
    [Description("'line' (points[0..1]), 'polyline' (points, closed), 'circle' (center, radius), " +
                 "'arc' (center, radius, startAngle, endAngle in degrees, counter-clockwise), 'point' (points[0]), " +
                 "'text' (points[0] insertion, text, height, rotation), 'mtext' (points[0], text, height, width).")]
    public string Type { get; set; } = "";

    [Description("Points as [x, y] or [x, y, z] in drawing units (WCS).")]
    public List<double[]>? Points { get; set; }

    [Description("Center [x, y] or [x, y, z] for circle/arc.")]
    public double[]? Center { get; set; }

    public double? Radius { get; set; }

    [Description("Arc start angle in degrees.")]
    public double? StartAngle { get; set; }

    [Description("Arc end angle in degrees.")]
    public double? EndAngle { get; set; }

    [Description("Close the polyline.")]
    public bool? Closed { get; set; }

    [Description("Text content for text/mtext.")]
    public string? Text { get; set; }

    [Description("Text height in drawing units (defaults to the current TEXTSIZE). With an annotative text style, height and width are paper sizes.")]
    public double? Height { get; set; }

    [Description("MText box width (0 = no wrapping).")]
    public double? Width { get; set; }

    [Description("Text rotation in degrees.")]
    public double? Rotation { get; set; }

    [Description("Layer name; must exist (create it with autocad_create_layer). Defaults to the current layer.")]
    public string? Layer { get; set; }

    [Description("ACI color 0-256 (256 = ByLayer, 0 = ByBlock). Defaults to ByLayer.")]
    public int? ColorIndex { get; set; }
}

public sealed class DimensionSpec
{
    [Description("'aligned' (points[0..1], linePoint), 'linear' (points[0..1], linePoint, rotation: 0 horizontal, 90 vertical), " +
                 "'angular' (center, points[0..1] on the two sides, linePoint on the arc), 'radial' (center, points[0] on the " +
                 "curve), 'diametric' (points[0..1] opposite each other on the circle).")]
    public string Type { get; set; } = "";

    [Description("Definition points [x, y] or [x, y, z] in drawing units (WCS).")]
    public List<double[]>? Points { get; set; }

    [Description("Where the dimension line (or arc) passes; for aligned, linear and angular.")]
    public double[]? LinePoint { get; set; }

    [Description("Center for angular and radial.")]
    public double[]? Center { get; set; }

    [Description("Linear dimension direction in degrees (default 0).")]
    public double? Rotation { get; set; }

    [Description("Leader length for radial and diametric.")]
    public double? LeaderLength { get; set; }

    [Description("Text override; '<>' stands for the measured value.")]
    public string? Text { get; set; }

    [Description("Dimension style name; defaults to the current one.")]
    public string? Style { get; set; }

    [Description("Layer (must exist). Defaults to the current layer.")]
    public string? Layer { get; set; }
}

public sealed class MLeaderSpec
{
    [Description("Arrowhead points, one leader line each.")]
    public List<double[]> ArrowPoints { get; set; } = new();

    [Description("Where the leader lands and the text sits.")]
    public double[] TextPoint { get; set; } = Array.Empty<double>();

    [Description("MText contents ('\\P' starts a new line).")]
    public string Text { get; set; } = "";

    [Description("Text height in drawing units; defaults to the style. A paper height with an annotative style.")]
    public double? TextHeight { get; set; }

    [Description("Multileader style name; defaults to the current one.")]
    public string? Style { get; set; }

    [Description("Layer (must exist). Defaults to the current layer.")]
    public string? Layer { get; set; }
}

[McpServerToolType]
public sealed class AutoCADTools(HostGateway gateway, ScriptCompiler compiler)
{
    private const string InstanceDesc = "Optional AutoCAD instanceId from list_autodesk_instances; needed only when several AutoCAD sessions are running.";
    private const string SpaceDesc = "'model' (default) or a paper-space layout name.";
    private const string DryRunDesc = "Preview only: run the whole edit, report what it would do (and any refusal), then undo it. Nothing is changed.";

    private Task<string> Call(string? instanceId, string method, object? p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.AutoCAD, instanceId, method, p, ct);

    [McpServerTool(Name = "autocad_get_session_info", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("AutoCAD version, open drawings, active drawing, units (INSUNITS/LUNITS), current layer, drawing extents and layouts.")]
    public Task<string> SessionInfo([Description(InstanceDesc)] string? instanceId = null, CancellationToken ct = default)
        => Call(instanceId, "session_info", null, ct);

    [McpServerTool(Name = "autocad_list_layers", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists layers with color, linetype, lineweight, on/off, frozen, locked and plottable state.")]
    public Task<string> ListLayers(
        [Description("Optional part of the layer name.")] string? nameContains = null,
        [Description("Maximum layers (default 200).")] int limit = 200,
        [Description("Layers to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_layers", new { nameContains, limit, offset }, ct);

    [McpServerTool(Name = "autocad_create_layer", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Creates a layer, or updates it if it already exists. Only properties you pass are changed.")]
    public Task<string> CreateLayer(
        [Description("Layer name.")] string name,
        [Description("ACI color 1-255.")] int? colorIndex = null,
        [Description("Linetype name; must already be loaded in the drawing.")] string? linetype = null,
        [Description("Turn the layer off.")] bool? isOff = null,
        [Description("Freeze the layer.")] bool? isFrozen = null,
        [Description("Lock the layer.")] bool? isLocked = null,
        [Description("Make it the current layer.")] bool makeCurrent = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_layer", new { name, colorIndex, linetype, isOff, isFrozen, isLocked, makeCurrent, dryRun }, ct);

    [McpServerTool(Name = "autocad_list_entities", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists entities in model space or a layout with handle, type, layer, color and key geometry.")]
    public Task<string> ListEntities(
        [Description(SpaceDesc)] string? space = null,
        [Description("DXF type names to include, e.g. ['LINE','LWPOLYLINE','INSERT','TEXT','MTEXT','CIRCLE','DIMENSION'].")] string[]? types = null,
        [Description("Only entities on this layer (case-insensitive).")] string? layer = null,
        [Description("Max results (default 200, max 10000).")] int limit = 200,
        [Description("Results to skip, for paging.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_entities", new { space, types, layer, limit, offset }, ct);

    [McpServerTool(Name = "autocad_get_entities", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Full details of entities by handle, including geometry, extents, block attributes, table cells as plain text " +
                 "and dynamic block properties. Angular dimensions measure in degrees.")]
    public Task<string> GetEntities(
        [Description("Entity handles (hex strings, e.g. '2A3F').")] string[] handles,
        [Description("Maximum polyline vertices per entity (default 1000).")] int maxVertices = 1000,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "get_entities", new { handles, maxVertices }, ct);

    [McpServerTool(Name = "autocad_create_entities", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates lines, polylines, circles, arcs, points, text and mtext in one undoable operation. Returns new handles.")]
    public Task<string> CreateEntities(
        [Description("Entities to create.")] List<EntitySpec> entities,
        [Description(SpaceDesc)] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "create_entities", new { entities, space, dryRun }, ct);

    [McpServerTool(Name = "autocad_modify_entities", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Changes layer/color, moves (translate), rotates, scales or deletes entities by handle, in one operation.")]
    public Task<string> ModifyEntities(
        [Description("Entity handles.")] string[] handles,
        [Description("New layer (must exist).")] string? layer = null,
        [Description("New ACI color 0-256.")] int? colorIndex = null,
        [Description("Displacement [dx, dy] or [dx, dy, dz] in drawing units.")] double[]? translate = null,
        [Description("Rotation in degrees about basePoint (Z axis).")] double? rotate = null,
        [Description("Uniform scale factor about basePoint.")] double? scale = null,
        [Description("Base point for rotate/scale; default [0,0,0].")] double[]? basePoint = null,
        [Description("Delete the entities (other options are ignored).")] bool delete = false,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "modify_entities", new { handles, layer, colorIndex, translate, rotate, scale, basePoint, delete, dryRun }, ct);

    [McpServerTool(Name = "autocad_list_blocks", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists block definitions (excluding layouts and anonymous blocks unless requested) with attribute tags and reference counts.")]
    public Task<string> ListBlocks(
        [Description("Include anonymous (*U, *D...) blocks.")] bool includeAnonymous = false,
        [Description("Optional part of the block name.")] string? nameContains = null,
        [Description("Maximum blocks (default 200).")] int limit = 200,
        [Description("Blocks to skip.")] int offset = 0,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "list_blocks", new { includeAnonymous, nameContains, limit, offset }, ct);

    [McpServerTool(Name = "autocad_insert_block", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Inserts a block reference of an existing block definition, filling attributes.")]
    public Task<string> InsertBlock(
        [Description("Block definition name.")] string blockName,
        [Description("Insertion point [x, y] or [x, y, z].")] double[] position,
        [Description("Uniform scale (default 1). An annotative block also takes the current annotation scale (1:1 in a paper layout).")] double scale = 1,
        [Description("Rotation in degrees (default 0).")] double rotation = 0,
        [Description("Layer (must exist). Defaults to current layer.")] string? layer = null,
        [Description("Attribute values by tag.")] Dictionary<string, string>? attributes = null,
        [Description(SpaceDesc)] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "insert_block", new { blockName, position, scale, rotation, layer, attributes, space, dryRun }, ct);

    // Large batches can outlast the ordinary limit; a timeout after the change was applied would invite a duplicate retry.
    private Task<string> Batch(string? instanceId, string method, object p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.AutoCAD, instanceId, method, p, ct, HostGateway.LongTimeout);

    [McpServerTool(Name = "autocad_create_dimensions", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates aligned, linear, angular, radial and diametric dimensions in one operation and returns handles with " +
                 "measured values (degrees for angular). An annotative style gives annotative dimensions at the current annotation " +
                 "scale (1:1 in a paper layout).They are not associative: they do not follow later geometry changes.")]
    public Task<string> CreateDimensions(
        [Description("Dimensions to create.")] List<DimensionSpec> dimensions,
        [Description(SpaceDesc)] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_dimensions", new { dimensions, space, dryRun }, ct);

    [McpServerTool(Name = "autocad_create_mleaders", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates multileaders with text, each with one or more arrows, in one operation. Returns handles.")]
    public Task<string> CreateMLeaders(
        [Description("Leaders to create.")] List<MLeaderSpec> leaders,
        [Description(SpaceDesc)] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_mleaders", new { leaders, space, dryRun }, ct);

    [McpServerTool(Name = "autocad_create_table", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a table with an optional title and header row. Cell text is shown literally. At most 5000 cells.")]
    public Task<string> CreateTable(
        [Description("Upper-left insertion point [x, y] or [x, y, z].")] double[] position,
        [Description("Data rows, each an array of cell texts.")] string[][]? rows = null,
        [Description("Column headings.")] string[]? headers = null,
        [Description("Title row across all columns.")] string? title = null,
        [Description("Width per column in drawing units; estimated from the text if omitted.")] double[]? columnWidths = null,
        [Description("Row height in drawing units.")] double? rowHeight = null,
        [Description("Text height in drawing units (default TEXTSIZE).")] double? textHeight = null,
        [Description("Table style name; defaults to the current one.")] string? style = null,
        [Description("Layer (must exist). Defaults to the current layer.")] string? layer = null,
        [Description(SpaceDesc)] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "create_table", new { position, rows, headers, title, columnWidths, rowHeight, textHeight, style, layer, space, dryRun }, ct);

    [McpServerTool(Name = "autocad_set_attributes", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Changes attribute values on existing block references, by handles or for every reference of a block, in one " +
                 "operation. Returns old and new values. Fields in a changed attribute are replaced by the text. Constant " +
                 "attributes and unknown tags are reported. Locked layers cancel the whole call.")]
    public Task<string> SetAttributes(
        [Description("Values by attribute tag.")] Dictionary<string, string> attributes,
        [Description("Block reference handles. Either this or blockName.")] string[]? handles = null,
        [Description("Edit every reference of this block.")] string? blockName = null,
        [Description("With blockName: 'model' or a layout name. Omit for model space and all layouts.")] string? space = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "set_attributes", new { attributes, handles, blockName, space, dryRun }, ct);

    [McpServerTool(Name = "autocad_explode_blocks", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Explodes block references one level: the reference is erased and its parts are created in the same space. " +
                 "Parts on layer 0 or colored ByBlock keep those properties. Refuses external references, block arrays and " +
                 "non-explodable blocks; any failure changes nothing. With attributesAsText, invisible attributes and their values " +
                 "are dropped.")]
    public Task<string> ExplodeBlocks(
        [Description("Block reference handles.")] string[] handles,
        [Description("Keep visible attribute values as text (default true). False leaves attribute definitions, as the EXPLODE command does.")] bool attributesAsText = true,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Batch(instanceId, "explode_blocks", new { handles, attributesAsText, dryRun }, ct);

    private Task<string> Export(string? instanceId, string method, object p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.AutoCAD, instanceId, method, p, ct, HostGateway.LongTimeout);

    [McpServerTool(Name = "autocad_export_pdf", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Plots layouts to one PDF (DWG To PDF.pc3) in the export folder (see list_autodesk_instances). " +
                 "Does not edit the drawing or its saved page setups. 'Model' cannot share a PDF with paper layouts. Returns the path written.")]
    public Task<string> ExportPdf(
        [Description("Layout names in page order ('Model' for model space). Omit for the current layout.")] string[]? layouts = null,
        [Description("Optional file name without folder. Existing files are never overwritten.")] string? fileName = null,
        [Description("Canonical media name, e.g. 'ISO_full_bleed_A1_(841.00_x_594.00_MM)'. Omit to keep each layout's paper " +
                     "size when the PDF plotter has it, else ISO A3.")] string? paperSize = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_pdf", new { layouts, fileName, paperSize }, ct);

    [McpServerTool(Name = "autocad_export_dwg", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Writes a copy of the active drawing to a DWG in the export folder, optionally in an older format. " +
                 "The open drawing is not saved or renamed. Unused definitions are dropped, as with WBLOCK.")]
    public Task<string> ExportDwg(
        [Description("Optional file name without folder. Defaults to the drawing name.")] string? fileName = null,
        [Description("DWG format: '2000', '2004', '2007', '2010', '2013' or '2018'. Omit for this AutoCAD's current format.")] string? version = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Export(instanceId, "export_dwg", new { fileName, version }, ct);

    [McpServerTool(Name = "autocad_send_command", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Queues a command-line string in the active drawing exactly as if typed (e.g. '_.ZOOM _E ', '_.REGEN '). " +
                 "It runs asynchronously after this tool returns, so no result is reported; inspect the drawing afterwards. " +
                 "End with a space or \\n to press Enter. Use English underscore-prefixed command names for language independence. " +
                 "Refused when code execution is disabled, or while AutoCAD is busy with another command.")]
    public Task<string> SendCommand(
        [Description("Command string.")] string command,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "send_command", new { command }, ct);

    [McpServerTool(Name = "autocad_execute_csharp", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Runs a C# method body inside AutoCAD on the main thread with the active document locked, for anything the " +
        "other tools cannot do. Variables in scope: doc (Document), db (Database), ed (Editor), tr (an open " +
        "Transaction on db, committed on success when commit=true, aborted otherwise or on exception), output " +
        "(StringBuilder for log text). Namespaces imported: System, System.Collections.Generic, System.Linq, System.Text, " +
        "Autodesk.AutoCAD.ApplicationServices/DatabaseServices/EditorInput/Geometry. " +
        "Use 'return <value>;' to return data. Do not prompt the user (ed.GetXxx) - there is no interactive command context. " +
        "Code with commit=false is read-only: you may run it straight away, but then put the code in your answer so the user sees what ran. " +
        "Show code that changes the drawing (commit=true) first and wait for a yes. It runs with the user's Windows rights.")]
    public async Task<string> ExecuteCSharp(
        [Description("C# statements forming a method body.")] string code,
        [Description("Commit the transaction on success (default true). Use false for read-only code.")] bool commit = true,
        [Description("Additional using directives, e.g. 'Autodesk.AutoCAD.Colors'.")] string[]? usings = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
    {
        var instance = gateway.Resolve(HostGateway.AutoCAD, instanceId);
        var compiled = await compiler.CompileForAsync(instance, ScriptCompiler.WrapAutoCAD(code, usings), ct);
        if (!compiled.Success) throw new McpException(ScriptCompiler.FormatErrors(compiled));

        var result = await gateway.CallNodeAsync(instance, "execute_script", new JsonObject
        {
            ["assembly"] = Convert.ToBase64String(compiled.Assembly!),
            ["commit"] = commit,
        }, ct);
        return ResponseShaper.Render(result);
    }
}
