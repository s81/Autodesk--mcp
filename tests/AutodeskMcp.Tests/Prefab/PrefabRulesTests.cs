using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Xunit;

namespace AutodeskMcp.Tests.Prefab;

[Collection("bridge")]
public sealed class PrefabRulesTests
{
    private const string Minimal = """
        { "version": "T1", "systems": { "TEST": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 100 } } }
        """;

    [Fact]
    public void The_smallest_file_has_safe_defaults()
    {
        var rules = PrefabRules.Parse(Minimal);
        var system = rules.System(null);
        Assert.Equal(("TEST", 1000.0, 2400.0, 100.0), (system.Name, system.PanelWidth, system.PanelHeight, system.Thickness));
        Assert.Equal(LeftoverRule.Unresolved, system.Leftover);
        Assert.Null(system.WeightPerM2);
        Assert.Equal("T1", rules.Version);
    }

    [Fact]
    public void A_full_file_is_read()
    {
        var rules = PrefabRules.Parse("""
            { "version": "T2", "approvedBy": "Test Engineer", "defaultSystem": "B", "markPrefix": "P", "markDigits": 2, "layer": "PANELS",
              "doorBlocks": ["DOOR-1"],
              "items": [ { "name": "Light", "blocks": ["LAMP", "LAMP-2"] }, { "name": "Window", "openings": "window" } ],
              "systems": {
                "A": { "panelWidth": 900, "panelHeight": 2400, "thickness": 50 },
                "B": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 100, "leftover": "widenLast", "minPanelWidth": 200, "maxPanelWidth": 1500,
                       "maxPanelHeight": 3000, "maxPanelWeight": 80, "weightPerM2": 10, "insulation": "Foam", "fireType": "none", "extFinish": "Steel", "intFinish": "Board" } } }
            """);
        var system = rules.System(null);
        Assert.Equal(("B", LeftoverRule.WidenLast, 10.0, "Steel"), (system.Name, system.Leftover, system.WeightPerM2!.Value, system.ExtFinish));
        Assert.Equal("A", rules.System("a").Name);
        Assert.Equal(new[] { "LAMP", "LAMP-2" }, rules.Items[0].Blocks);
        Assert.Equal(OpeningKind.Window, rules.Items[1].Openings);
        Assert.Equal(("P", 2, "PANELS"), (rules.MarkPrefix, rules.MarkDigits, rules.Layer));
    }

    [Theory]
    [InlineData("not json", "not valid JSON")]
    [InlineData("[]", "not valid JSON")]
    [InlineData("""{ "systems": { "A": { "panelWidth": 1, "panelHeight": 1, "thickness": 1 } } }""", "version")]
    [InlineData("""{ "version": "1" }""", "systems")]
    [InlineData("""{ "version": "1", "systems": {} }""", "systems")]
    [InlineData("""{ "version": "1", "systems": { "A": { "panelHeight": 2400, "thickness": 50 } } }""", "panelWidth")]
    [InlineData("""{ "version": "1", "systems": { "A": { "panelWidth": -5, "panelHeight": 2400, "thickness": 50 } } }""", "panelWidth")]
    [InlineData("""{ "version": "1", "systems": { "A": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50, "leftover": "maybe" } } }""", "leftover")]
    [InlineData("""{ "version": "1", "systems": { "A": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50, "maxWidth": 3 } } }""", "maxWidth")]
    [InlineData("""{ "version": "1", "aprovedBy": "x", "systems": { "A": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50 } } }""", "aprovedBy")]
    [InlineData("""{ "version": "1", "defaultSystem": "Z", "systems": { "A": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50 } } }""", "'Z'")]
    [InlineData("""{ "version": "1", "items": [ { "name": "Light" } ], "systems": { "A": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50 } } }""", "Light")]
    public void A_file_that_is_wrong_or_misspelt_stops_with_the_reason(string json, string reason) =>
        Assert.Contains(reason, Assert.Throws<BridgeException>(() => PrefabRules.Parse(json)).Message);

    [Fact]
    public void Several_systems_without_a_default_must_be_chosen_from()
    {
        var rules = PrefabRules.Parse("""
            { "version": "1", "systems": { "A": { "panelWidth": 900, "panelHeight": 2400, "thickness": 50 }, "B": { "panelWidth": 1000, "panelHeight": 2400, "thickness": 50 } } }
            """);
        Assert.Contains("A, B", Assert.Throws<BridgeException>(() => rules.System(null)).Message);
        Assert.Contains("A, B", Assert.Throws<BridgeException>(() => rules.System("C")).Message);
    }

    [Fact]
    public void A_missing_file_stops_and_says_where_it_belongs()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "prefab-rules.json");
        Assert.Contains(path, Assert.Throws<BridgeException>(() => PrefabRules.Load(path)).Message);
        Assert.Null(PrefabRules.LoadOptional(path));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Minimal);
        Assert.Equal("T1", PrefabRules.Load(path).Version);
        Assert.Equal("T1", PrefabRules.LoadOptional(path)!.Version);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }

    [Fact]
    public void The_example_file_is_valid()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AutodeskMcp.sln"))) dir = dir.Parent;
        var rules = PrefabRules.Load(Path.Combine(dir!.FullName, "deploy", "prefab-rules.example.json"));
        Assert.Equal(LeftoverRule.Unresolved, rules.System(null).Leftover);
    }
}
