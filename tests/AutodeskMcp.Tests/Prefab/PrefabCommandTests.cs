#if !NETFRAMEWORK
using System.Text.Json.Nodes;
using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

/// <summary>A drawing in metres that holds the sample cabin, so every call also crosses the unit conversion.</summary>
internal sealed class FakeDrawing : IPrefabDrawing
{
    public List<PanelRecord> Stored = new();
    public List<BlockItem> Symbols = new();
    private int _next = 100;

    public double MmPerUnit => 1000;
    public IReadOnlyList<string> Warnings => Array.Empty<string>();
    public IReadOnlyList<Pt> Outline(string handle) => handle == "2A" ? Sample.Outline : throw new BridgeException($"No object with handle '{handle}'.");
    public IReadOnlyList<Segment> Lines(string layer) => layer == "WALLS" ? Sample.WallLines : throw new BridgeException($"Layer '{layer}' does not exist.");
    public IReadOnlyList<BlockItem> Blocks() => Symbols;
    public IReadOnlyList<PanelRecord> Panels() => Stored;
    public void Erase(string handle) => Stored.RemoveAll(p => p.Handle == handle);
    public void SetMark(string handle, string mark) => Stored = Stored.Select(p => p.Handle == handle ? p with { Mark = mark } : p).ToList();

    public string AddPanel(PanelRecord panel, Pt centre, double angle, string layer)
    {
        Assert.Equal("PANELS", layer);
        string handle = (_next++).ToString();
        Stored.Add(panel with { Handle = handle });
        return handle;
    }
}

[Collection("bridge")]
public sealed class PrefabCommandTests : IDisposable
{
    private const string Rules = """
        { "version": "T7", "approvedBy": "Test Engineer", "layer": "PANELS", "doorBlocks": ["DOOR"],
          "items": [ { "name": "Light", "blocks": ["LAMP"] }, { "name": "Window", "openings": "window" }, { "name": "Door", "openings": "door" } ],
          "systems": { "TEST": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 100, "weightPerM2": 10, "minPanelWidth": 200,
                                 "insulation": "Foam", "extFinish": "Steel", "intFinish": "Board" } } }
        """;

    private readonly FakeDrawing _drawing = new();
    private readonly FakeHost _host;

    public PrefabCommandTests()
    {
        File.WriteAllText(PrefabRules.FilePath, Rules);
        _drawing.Symbols.Add(new BlockItem("DOOR", "DOORS", "D", Sample.Doors[0], false));
        _drawing.Symbols.Add(new BlockItem("LAMP", "LIGHTS", "L1", new Box(1000, 1000, 1200, 1200), false));
        _drawing.Symbols.Add(new BlockItem("LAMP", "LIGHTS", "L2", new Box(1000, 1000, 1200, 1200), false));
        _drawing.Symbols.Add(new BlockItem("LAMP", "LIGHTS", "L3", new Box(3000, 1000, 3200, 1200), false));

        JsonNode? Edit(JsonObject p, Func<JsonObject, IPrefabDrawing, JsonObject> command)
        {
            var before = _drawing.Stored.ToList();
            return DryRun.Finish(p, command(p, _drawing), commit: () => { }, undo: () => _drawing.Stored = before);
        }
        _host = new FakeHost("autocad", features: DryRun.Feature, extra: new[]
        {
            new BridgeCommand("prefab_takeoff", p => PrefabCommands.Takeoff(p, _drawing)),
            new BridgeCommand("prefab_check", p => PrefabCommands.Check(p, _drawing)),
            new BridgeCommand("prefab_list_panels", p => PrefabCommands.ListPanels(p, _drawing)),
            new BridgeCommand("prefab_validate", p => PrefabCommands.Validate(p, _drawing)),
            new BridgeCommand("prefab_quantities", p => PrefabCommands.Quantities(p, _drawing)),
            new BridgeCommand("prefab_register_panels", p => Edit(p, PrefabCommands.RegisterPanels)) { Modifies = true },
            new BridgeCommand("prefab_number", p => Edit(p, PrefabCommands.Number)) { Modifies = true },
        });
    }

    public void Dispose()
    {
        _host.Dispose();
        File.Delete(PrefabRules.FilePath);
    }

    private static async Task<string> Raw(string tool, JsonObject arguments)
    {
        using var server = await ToolsetTests.Server.Start(null);
        return await server.Call("autocad_prefab_" + tool, arguments);
    }

    private static async Task<JsonObject> Call(string tool, JsonObject arguments)
    {
        string text = await Raw(tool, arguments);
        try { return JsonNode.Parse(text)!.AsObject(); }
        catch (System.Text.Json.JsonException) { throw new Xunit.Sdk.XunitException(text); }
    }

    private static JsonObject Cabin(params (string Key, JsonNode Value)[] more)
    {
        var o = new JsonObject { ["outlineHandle"] = "2A", ["wallLayer"] = "WALLS" };
        foreach (var (key, value) in more) o[key] = value;
        return o;
    }

    private static JsonObject Register(params (string Key, JsonNode Value)[] more) => Cabin(more.Append(("unitId", "U1")).ToArray());
    private static int Int(JsonNode? n) => (int)n!.GetValue<double>();

    [Fact]
    public async Task Takeoff_reports_size_openings_and_blocks()
    {
        var reply = await Call("takeoff", Cabin());
        Assert.Equal((6000, 2500), (Int(reply["unit"]!["length"]), Int(reply["unit"]!["width"])));
        Assert.Equal((2, 1), (Int(reply["unit"]!["windows"]), Int(reply["unit"]!["doors"])));
        var lamp = reply["blocks"]!.AsArray().Single(b => b!["name"]!.GetValue<string>() == "LAMP")!;
        Assert.Equal(2, Int(lamp["count"]));
        Assert.Equal("L2", lamp["stackedHandles"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task Takeoff_of_a_region_needs_no_factory_rules()
    {
        File.Delete(PrefabRules.FilePath);
        // Drawing units: metres.
        var reply = await Call("takeoff", new JsonObject { ["region"] = new JsonArray(2.5, 0, 6, 2.5) });
        Assert.Equal(1, Int(reply["blocks"]!.AsArray().Single()!["count"]));
        Assert.Contains("rules file", await Raw("takeoff", Cabin()));
        Assert.Contains("outlineHandle or region", await Raw("takeoff", new JsonObject()));
    }

    [Fact]
    public async Task Check_compares_a_price_sheet_with_the_drawing()
    {
        var reply = await Call("check", Cabin(("expected", new JsonArray(
            new JsonObject { ["name"] = "Light", ["quantity"] = 3 }, new JsonObject { ["name"] = "Window", ["quantity"] = 2 },
            new JsonObject { ["name"] = "Exit sign", ["quantity"] = 1, ["blocks"] = new JsonArray("EXIT") }, new JsonObject { ["name"] = "Heater", ["quantity"] = 1 }))));
        Assert.Equal(new[] { "different", "match", "notDrawn", "notMapped" }, reply["items"]!.AsArray().Select(i => i!["status"]!.GetValue<string>()));
        Assert.False(reply["allMatch"]!.GetValue<bool>());
        Assert.Equal("LAMP", reply["stacked"]!.AsArray().Single()!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Registering_stops_for_a_decision_on_leftovers_and_changes_nothing()
    {
        string refusal = await Raw("register_panels", Register());
        Assert.Contains("narrowPanel", refusal);
        Assert.Contains("wall A: 800 mm", refusal);
        Assert.Empty(_drawing.Stored);

        var preview = await Call("register_panels", Register(("dryRun", true)));
        Assert.True(preview["needsDecision"]!.GetValue<bool>());
        Assert.Empty(_drawing.Stored);
    }

    [Fact]
    public async Task The_whole_flow_from_plan_to_cut_list()
    {
        var preview = await Call("register_panels", Register(("leftover", "narrowPanel"), ("dryRun", true)));
        Assert.Equal(18, Int(preview["panels"]));
        Assert.Equal("T7", preview["rulesVersion"]!.GetValue<string>());
        Assert.Empty(_drawing.Stored);

        Assert.Equal(18, Int((await Call("register_panels", Register(("leftover", "narrowPanel"))))["panels"]));
        Assert.Equal(18, _drawing.Stored.Count);
        Assert.Contains("number them first", await Raw("quantities", new JsonObject()));
        Assert.Equal(18, (await Call("validate", new JsonObject()))["byRule"]!["no-mark"]!.GetValue<int>());

        Assert.Equal(18, Int((await Call("number", new JsonObject { ["dryRun"] = true }))["changed"]));
        Assert.All(_drawing.Stored, p => Assert.Equal("", p.Mark));
        Assert.Equal(6, Int((await Call("number", new JsonObject()))["panelTypes"]));
        Assert.Equal(0, Int((await Call("number", new JsonObject()))["changed"]));
        Assert.Equal(0, Int((await Call("validate", new JsonObject()))["findings"]));

        var list = await Call("quantities", new JsonObject { ["unitId"] = "u1" });
        Assert.Equal((18, 2, 1), (Int(list["panels"]), Int(list["windows"]), Int(list["doors"])));
        var table = list["table"]!;
        Assert.All(table["rows"]!.AsArray(), r => Assert.Equal(table["headers"]!.AsArray().Count, r!.AsArray().Count));

        var page = await Call("list_panels", new JsonObject { ["limit"] = 5 });
        Assert.Equal((18, 5, 5), (Int(page["total"]), Int(page["returned"]), Int(page["nextOffset"])));
        Assert.Contains("no panels", await Raw("quantities", new JsonObject { ["unitId"] = "U9" }));
    }

    [Fact]
    public async Task Panels_are_replaced_only_on_request_and_never_once_issued()
    {
        var register = Register(("leftover", "narrowPanel"));
        await Call("register_panels", register.DeepClone().AsObject());
        Assert.Contains("replace", await Raw("register_panels", register.DeepClone().AsObject()));
        register["replace"] = true;
        Assert.Equal(18, Int((await Call("register_panels", register.DeepClone().AsObject()))["replaced"]));
        Assert.Equal(18, _drawing.Stored.Count);

        _drawing.Stored[3] = _drawing.Stored[3] with { Status = "Issued", Mark = "W009" };
        Assert.Contains("issued", await Raw("register_panels", register));
        Assert.Equal(18, _drawing.Stored.Count);
    }

    [Fact]
    public async Task Finishes_given_for_one_unit_override_the_rules()
    {
        await Call("register_panels", Register(("leftover", "narrowPanel"), ("extFinish", "Stone")));
        Assert.All(_drawing.Stored, p => Assert.Equal(("Stone", "Board"), (p.ExtFinish, p.IntFinish)));
    }
}
#endif
