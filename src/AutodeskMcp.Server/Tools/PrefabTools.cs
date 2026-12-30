using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace AutodeskMcp.Server.Tools;

public sealed class ExpectedItemSpec
{
    [Description("Item as named on the price sheet or offer. If the factory rules list an item of this name, its blocks are used.")]
    public string Name { get; set; } = "";

    [Description("Expected quantity.")]
    public double Quantity { get; set; }

    [Description("Block names that draw this item; overrides the factory rules.")]
    public string[]? Blocks { get; set; }

    [Description("'window' or 'door' to count openings in the walls instead of blocks (needs outlineHandle and wallLayer).")]
    public string? Openings { get; set; }
}

/// <summary>Prefabricated buildings in AutoCAD: check a drawing against a price sheet, then set out, mark and count wall panels.</summary>
[McpServerToolType]
public sealed class PrefabTools(HostGateway gateway)
{
    private const string InstanceDesc = "Optional AutoCAD instanceId from list_autodesk_instances; needed only when several AutoCAD sessions are running.";
    private const string OutlineDesc = "Handle of the closed polyline along the OUTER face of the outside walls of one unit (right-angled corners).";
    private const string WallLayerDesc = "Layer of the wall lines that stop at every window and door. Gaps of 100 mm or more become openings.";
    private const string DoorDesc = "Names of the door symbol blocks; a gap with one in it is a door, any other gap a window. Defaults to the factory rules.";
    private const string SystemDesc = "Panel system from the factory rules; needed when they define several and no default.";
    private const string UnitsDesc = "'mm', 'cm', 'm', 'in' or 'ft'. Only for a drawing without units (INSUNITS 0); ask the user.";
    private const string DryRunDesc = "Preview only: run the whole edit, report what it would do (and any refusal), then undo it. Nothing is changed.";
    private const string UnitDesc = "Only the panels of this unit. Omit for all units.";

    private Task<string> Call(string? instanceId, string method, object p, CancellationToken ct) =>
        gateway.CallAsync(HostGateway.AutoCAD, instanceId, method, p, ct, HostGateway.LongTimeout);

    [McpServerTool(Name = "autocad_prefab_takeoff", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Counts what is drawn in one prefab unit or region of model space: blocks by name, and with outlineHandle and wallLayer " +
                 "also the size, windows and doors. Blocks stacked on a twin are counted once and listed. Blocks inside other blocks are not counted.")]
    public Task<string> Takeoff(
        [Description(OutlineDesc + " Either this or region.")] string? outlineHandle = null,
        [Description("[minX, minY, maxX, maxY] in drawing units, instead of an outline.")] double[]? region = null,
        [Description(WallLayerDesc + " Needs the factory rules file.")] string? wallLayer = null,
        [Description("How far outside the outline blocks still belong to the unit, in mm (default 1500), e.g. outdoor A/C units.")] double? margin = null,
        [Description("Blocks of one name whose centres are closer than this many mm are one item drawn twice (default 50).")] double? stackTolerance = null,
        [Description(DoorDesc)] string[]? doorBlocks = null,
        [Description(SystemDesc)] string? panelSystem = null,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_takeoff", new { outlineHandle, region, wallLayer, margin, stackTolerance, doorBlocks, panelSystem, drawingUnits }, ct);

    [McpServerTool(Name = "autocad_prefab_check", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Compares the quantities of a price sheet or offer with what is drawn, item by item: match, different, notDrawn or " +
                 "notMapped (not checked). Also lists stacked duplicates and drawn blocks the list does not mention. A difference can be intended; report it, do not correct it.")]
    public Task<string> Check(
        [Description("Items with their expected quantities, each item once.")] List<ExpectedItemSpec> expected,
        [Description(OutlineDesc + " Either this or region.")] string? outlineHandle = null,
        [Description("[minX, minY, maxX, maxY] in drawing units, instead of an outline.")] double[]? region = null,
        [Description(WallLayerDesc + " Needs the factory rules file.")] string? wallLayer = null,
        [Description("How far outside the outline blocks still belong to the unit, in mm (default 1500).")] double? margin = null,
        [Description("Blocks of one name whose centres are closer than this many mm are one item drawn twice (default 50).")] double? stackTolerance = null,
        [Description(DoorDesc)] string[]? doorBlocks = null,
        [Description(SystemDesc)] string? panelSystem = null,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_check", new { expected, outlineHandle, region, wallLayer, margin, stackTolerance, doorBlocks, panelSystem, drawingUnits }, ct);

    [McpServerTool(Name = "autocad_prefab_register_panels", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Works out the wall panels of one unit from its outline, wall lines and the factory rules, and adds one block with attributes " +
                 "(MP_...) per panel. Panels are set out from the left or bottom end of each wall, between the corner pieces. The designer's lines are not touched. " +
                 "Always preview with dryRun first. When walls do not divide into full panels, ask the user for 'leftover'; never choose it yourself.")]
    public Task<string> RegisterPanels(
        [Description(OutlineDesc)] string outlineHandle,
        [Description(WallLayerDesc)] string wallLayer,
        [Description("Name of the unit or building the panels belong to.")] string unitId,
        [Description(SystemDesc)] string? panelSystem = null,
        [Description("What the factory does with a leftover strip: 'narrowPanel' (one narrower panel at the right or top end) or 'widenLast' " +
                     "(the last panel takes it). Overrides the factory rules.")] string? leftover = null,
        [Description("Outside finish for this unit; overrides the factory rules.")] string? extFinish = null,
        [Description("Inside finish for this unit; overrides the factory rules.")] string? intFinish = null,
        [Description(DoorDesc)] string[]? doorBlocks = null,
        [Description("Erase the unit's panels and set them out again. Refused once any of them is issued.")] bool replace = false,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_register_panels",
            new { outlineHandle, wallLayer, unitId, panelSystem, leftover, extFinish, intFinish, doorBlocks, replace, drawingUnits, dryRun }, ct);

    [McpServerTool(Name = "autocad_prefab_list_panels", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the registered panels with their handle and attributes: mark, unit, wall, size in mm, openings, finishes, weight and status.")]
    public Task<string> ListPanels(
        [Description(UnitDesc)] string? unitId = null,
        [Description("Maximum panels (default 100).")] int limit = 100,
        [Description("Panels to skip, for paging.")] int offset = 0,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_list_panels", new { unitId, limit, offset, drawingUnits }, ct);

    [McpServerTool(Name = "autocad_prefab_validate", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Checks the registered panels against the factory rules: size and weight limits, missing mark, finish or insulation, one mark on " +
                 "different panels, identical panels with different marks, gaps and overlaps. It reads the attributes, not the outline, so it does not notice a wall changed later.")]
    public Task<string> Validate(
        [Description(UnitDesc)] string? unitId = null,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_validate", new { unitId, drawingUnits }, ct);

    [McpServerTool(Name = "autocad_prefab_number", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("Gives identical panels the same mark across the whole drawing. Panels whose MP_STATUS is anything but Designed or empty count as issued: " +
                 "their marks are never changed or given to another panel. Running it again changes nothing. Preview with dryRun first.")]
    public Task<string> Number(
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(DryRunDesc)] bool dryRun = false,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_number", new { drawingUnits, dryRun }, ct);

    [McpServerTool(Name = "autocad_prefab_quantities", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("The cut list of the registered panels: per mark the quantity, size, openings, gross area and weight, with totals. " +
                 "'table' has headers and rows ready for autocad_create_table. Panels must be numbered first.")]
    public Task<string> Quantities(
        [Description(UnitDesc)] string? unitId = null,
        [Description(UnitsDesc)] string? drawingUnits = null,
        [Description(InstanceDesc)] string? instanceId = null,
        CancellationToken ct = default)
        => Call(instanceId, "prefab_quantities", new { unitId, drawingUnits }, ct);
}
