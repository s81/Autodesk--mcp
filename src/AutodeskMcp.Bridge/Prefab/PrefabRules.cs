using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif

namespace AutodeskMcp.Bridge.Prefab;

/// <summary>One way of building walls from panels, in millimetres and kilograms. A limit that is not given is not checked.</summary>
public sealed record PanelSystem
{
    public string Name { get; init; } = "";
    public double PanelWidth { get; init; }
    public double PanelHeight { get; init; }
    public double Thickness { get; init; }
    public LeftoverRule Leftover { get; init; }
    public double? MinPanelWidth { get; init; }
    public double? MaxPanelWidth { get; init; }
    public double? MaxPanelHeight { get; init; }
    public double? MaxPanelWeight { get; init; }
    public double? WeightPerM2 { get; init; }
    public string Insulation { get; init; } = "";
    public string FireType { get; init; } = "";
    public string ExtFinish { get; init; } = "";
    public string IntFinish { get; init; } = "";
}

/// <summary>What an item on a price sheet looks like in a drawing: blocks by name, or the windows or doors in the walls.</summary>
public sealed record PrefabItem(string Name, IReadOnlyList<string> Blocks, OpeningKind? Openings);

/// <summary>
/// The factory's rules, read from one versioned file. Anything missing, misspelt or out of range stops the tool:
/// a guessed limit would become wasted material.
/// </summary>
public sealed class PrefabRules
{
    public string Version { get; private init; } = "";
    public string ApprovedBy { get; private init; } = "";
    public string MarkPrefix { get; private init; } = "W";
    public int MarkDigits { get; private init; } = 3;
    public string Layer { get; private init; } = "PREFAB-PANELS";
    public IReadOnlyList<string> DoorBlocks { get; private init; } = Array.Empty<string>();
    public IReadOnlyList<PrefabItem> Items { get; private init; } = Array.Empty<PrefabItem>();
    private IReadOnlyList<PanelSystem> Systems { get; init; } = Array.Empty<PanelSystem>();
    private string DefaultSystem { get; init; } = "";

    public static string FilePath => Path.Combine(InstanceRegistry.RootDirectory, "prefab-rules.json");

    public static PrefabRules Load(string? path = null)
    {
        path ??= FilePath;
        string json;
        try { json = File.ReadAllText(path); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new BridgeException($"There is no factory rules file. Copy prefab-rules.example.json (in %APPDATA%\\Autodesk\\ApplicationPlugins\\AutodeskMcp.bundle) to {path} and have a factory engineer fill it in.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BridgeException($"The factory rules file {path} could not be read: {ex.Message}");
        }
        return Parse(json);
    }

    /// <summary>Null when there is no file. A file that is wrong still stops.</summary>
    public static PrefabRules? LoadOptional(string? path = null) => File.Exists(path ?? FilePath) ? Load(path) : null;

    public static PrefabRules Parse(string json)
    {
        JsonObject? root;
        try { root = JsonNode.Parse(json) as JsonObject; }
        catch (Exception) { root = null; }
        if (root is null) throw new BridgeException("The factory rules file is not valid JSON.");

        Known(root, "the factory rules file", "version", "approvedBy", "defaultSystem", "markPrefix", "markDigits", "layer", "doorBlocks", "items", "systems");
        if (root["systems"] is not JsonObject { Count: > 0 } systems)
            throw Bad("needs at least one entry in 'systems'");
        var rules = new PrefabRules
        {
            Version = Text(root, "version") is { Length: > 0 } version ? version : throw Bad("needs a 'version'"),
            ApprovedBy = Text(root, "approvedBy"),
            DefaultSystem = Text(root, "defaultSystem"),
            MarkPrefix = root["markPrefix"] is null ? "W" : Text(root, "markPrefix"),
            MarkDigits = root["markDigits"] is null ? 3 : Compat.Clamp(root.Int("markDigits", 3), 1, 6),
            Layer = Text(root, "layer") is { Length: > 0 } layer ? layer : "PREFAB-PANELS",
            DoorBlocks = root.Strings("doorBlocks"),
            Items = (root.Array("items") ?? new JsonArray()).Select((n, i) => Item(Params.Obj(n, $"items[{i}]"))).ToList(),
            Systems = systems.Select(s => System(s.Key, Params.Obj(s.Value, $"systems.{s.Key}"))).ToList(),
        };
        if (rules.DefaultSystem.Length > 0) rules.System(null);
        return rules;
    }

    /// <summary>The named system, or the default one.</summary>
    public PanelSystem System(string? name)
    {
        string wanted = string.IsNullOrWhiteSpace(name) ? DefaultSystem : name!.Trim();
        if (wanted.Length == 0 && Systems.Count == 1) return Systems[0];
        string all = string.Join(", ", Systems.Select(s => s.Name));
        if (wanted.Length == 0) throw new BridgeException($"Several panel systems are defined; pass panelSystem, one of: {all}");
        return Find(wanted)
               ?? throw new BridgeException($"The factory rules have no panel system '{wanted}'. Defined: {all}");
    }

    public PanelSystem? Find(string name) =>
        Systems.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

    private static PanelSystem System(string name, JsonObject s)
    {
        string where = $"panel system '{name}'";
        Known(s, where, "panelWidth", "panelHeight", "thickness", "leftover", "minPanelWidth", "maxPanelWidth", "maxPanelHeight",
            "maxPanelWeight", "weightPerM2", "insulation", "fireType", "extFinish", "intFinish");
        double? Positive(string key)
        {
            if (s[key] is null) return null;
            double value = s.ReqDouble(key);
            return Compat.IsFinite(value) && value > 0 ? value : throw Bad($"has {where} with '{key}' that is not a positive number");
        }
        double Required(string key) => Positive(key) ?? throw Bad($"has {where} without '{key}'");

        return new PanelSystem
        {
            Name = name,
            PanelWidth = Required("panelWidth"),
            PanelHeight = Required("panelHeight"),
            Thickness = Required("thickness"),
            Leftover = ParseLeftover(Text(s, "leftover")),
            MinPanelWidth = Positive("minPanelWidth"),
            MaxPanelWidth = Positive("maxPanelWidth"),
            MaxPanelHeight = Positive("maxPanelHeight"),
            MaxPanelWeight = Positive("maxPanelWeight"),
            WeightPerM2 = Positive("weightPerM2"),
            Insulation = Text(s, "insulation"),
            FireType = Text(s, "fireType"),
            ExtFinish = Text(s, "extFinish"),
            IntFinish = Text(s, "intFinish"),
        };
    }

    public static LeftoverRule ParseLeftover(string? value) => value switch
    {
        null or "" or "unresolved" => LeftoverRule.Unresolved,
        "narrowPanel" => LeftoverRule.NarrowPanel,
        "widenLast" => LeftoverRule.WidenLast,
        _ => throw new BridgeException($"'{value}' is not a leftover rule. Use unresolved, narrowPanel or widenLast for 'leftover'."),
    };

    private static PrefabItem Item(JsonObject o)
    {
        string name = Text(o, "name");
        if (name.Length == 0) throw Bad("has an item without a 'name'");
        Known(o, $"item '{name}'", "name", "blocks", "openings");
        var blocks = o.Strings("blocks");
        var openings = ParseOpenings(Text(o, "openings"));
        if ((blocks.Count == 0) == (openings is null)) throw Bad($"must give either 'blocks' or 'openings' for item '{name}'");
        return new PrefabItem(name, blocks, openings);
    }

    public static OpeningKind? ParseOpenings(string? value) => value switch
    {
        null or "" => null,
        "window" => OpeningKind.Window,
        "door" => OpeningKind.Door,
        _ => throw new BridgeException($"'{value}' is not an opening. Use window or door for 'openings'."),
    };

    private static string Text(JsonObject o, string key) => o.Str(key)?.Trim() ?? "";

    private static void Known(JsonObject o, string where, params string[] keys)
    {
        foreach (var pair in o)
            if (Array.IndexOf(keys, pair.Key) < 0)
                throw new BridgeException($"Unknown setting '{pair.Key}' in {where}. Known: {string.Join(", ", keys)}");
    }

    private static BridgeException Bad(string what) => new($"The factory rules file {what}.");
}
