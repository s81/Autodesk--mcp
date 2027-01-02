#if !NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AutodeskMcp.Server;
using Xunit;

namespace AutodeskMcp.Tests;

/// <summary>
/// docs/tools.md is generated from the server's own tools/list and the add-ins' command registrations.
/// Regenerate it by running the tests with AUTODESK_MCP_UPDATE_DOCS=1.
/// </summary>
[Collection("bridge")]
public sealed class ToolCatalogTests
{
    /// <summary>Tools that were already in v0.4.0; the rest are new in 0.5.0.</summary>
    private static readonly HashSet<string> InV040 = new(StringComparer.Ordinal)
    {
        "list_autodesk_instances", "revit_get_session_info", "revit_list_elements", "revit_get_elements",
        "revit_get_selection", "revit_set_selection", "revit_list_views", "revit_list_levels", "revit_get_schedule_data",
        "revit_set_parameters", "revit_create_walls", "revit_delete_elements", "revit_execute_csharp",
        "autocad_get_session_info", "autocad_list_layers", "autocad_create_layer", "autocad_list_entities",
        "autocad_get_entities", "autocad_create_entities", "autocad_modify_entities", "autocad_list_blocks",
        "autocad_insert_block", "autocad_send_command", "autocad_execute_csharp",
    };

    /// <summary>Tools added after 0.6.3; they are marked new in 0.7.0.</summary>
    private static readonly HashSet<string> InV070 = new(StringComparer.Ordinal)
    {
        "revit_list_warnings", "revit_model_statistics", "revit_parameter_fill_check", "revit_model_health",
        "revit_create_levels", "revit_create_grids", "revit_create_rooms", "revit_create_family_instances", "revit_create_floors", "revit_create_roofs", "revit_create_beams", "revit_create_dimensions",
    };

    /// <summary>Tools added after 0.7.1; they are marked new in 0.8.0.</summary>
    private static readonly HashSet<string> InV080 = new(StringComparer.Ordinal)
    {
        "revit_save_document", "revit_sync_with_central", "revit_export_nwc",
    };

    /// <summary>Tools added after 1.0.0; they are marked new in 1.1.0.</summary>
    private static readonly HashSet<string> InV110 = new(StringComparer.Ordinal)
    {
        "autocad_prefab_takeoff", "autocad_prefab_check", "autocad_prefab_register_panels", "autocad_prefab_list_panels",
        "autocad_prefab_validate", "autocad_prefab_number", "autocad_prefab_quantities",
    };

    private sealed record Command(bool Modifies, bool ExecutesCode);

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AutodeskMcp.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static Dictionary<string, Command> Commands(string file) =>
        File.ReadLines(Path.Combine(Root(), "src", file))
            .Select(line => (Line: line, Match: Regex.Match(line, "new BridgeCommand\\(\"([a-z_]+)\"")))
            .Where(l => l.Match.Success)
            .ToDictionary(l => l.Match.Groups[1].Value,
                l => new Command(l.Line.Contains("Modifies = true"), l.Line.Contains("ExecutesCode = true")));

    private static Dictionary<string, Command> Revit() => Commands("AutodeskMcp.Revit/RevitCommands.cs");
    private static Dictionary<string, Command> AutoCad() => Commands("AutodeskMcp.AutoCAD/AcadCommands.cs");

    /// <summary>The add-in command behind a tool; null for tools the server answers itself.</summary>
    private static Command? Behind(string tool, Dictionary<string, Command> revit, Dictionary<string, Command> autocad)
    {
        var (prefix, commands) = tool.StartsWith("revit_", StringComparison.Ordinal) ? ("revit_", revit)
            : tool.StartsWith("autocad_", StringComparison.Ordinal) ? ("autocad_", autocad)
            : ("", null);
        if (commands is null) return null;
        string method = tool.Substring(prefix.Length) switch
        {
            "get_session_info" => "session_info",
            "execute_csharp" => "execute_script",
            var other => other,
        };
        Assert.True(commands.TryGetValue(method, out var command), $"{tool}: no add-in command '{method}'");
        return command;
    }

    [Fact]
    public void Everything_that_can_run_arbitrary_code_obeys_the_code_execution_switch()
    {
        Assert.True(Revit()["execute_script"].ExecutesCode);
        Assert.True(AutoCad()["execute_script"].ExecutesCode);
        // The AutoCAD command line runs AutoLISP.
        Assert.True(AutoCad()["send_command"].ExecutesCode);
    }

    [Fact]
    public void The_save_and_sync_confirmation_is_on_unless_the_config_turns_it_off()
    {
        Assert.True(new AutodeskMcp.Bridge.BridgeConfig().ConfirmSaveAndSync);
        Assert.True(AutodeskMcp.Bridge.BridgeJson.Deserialize<AutodeskMcp.Bridge.BridgeConfig>("{}")!.ConfirmSaveAndSync);
        Assert.False(AutodeskMcp.Bridge.BridgeJson.Deserialize<AutodeskMcp.Bridge.BridgeConfig>("{\"confirmSaveAndSync\":false}")!.ConfirmSaveAndSync);
    }

    [Fact]
    public async Task Every_Revit_tool_that_edits_the_model_through_a_transaction_offers_dry_run()
    {
        // reload_links, save_document and sync_with_central are not transactions, and execute_script can do anything,
        // so none of them can be undone as a preview.
        var expected = Revit().Where(c => c.Value.Modifies && !c.Value.ExecutesCode && c.Key is not ("reload_links" or "save_document" or "sync_with_central"))
            .Select(c => "revit_" + c.Key).ToHashSet();
        using var server = await ToolsetTests.Server.Start(null);
        Assert.Equal(expected.OrderBy(n => n), await Offering("dryRun", "revit_", server));
    }

    [Fact]
    public async Task Every_AutoCAD_tool_that_edits_the_drawing_through_a_transaction_offers_dry_run()
    {
        // send_command and execute_script can do anything, so neither can be undone as a preview.
        var expected = AutoCad().Where(c => c.Value.Modifies && !c.Value.ExecutesCode).Select(c => "autocad_" + c.Key);
        using var server = await ToolsetTests.Server.Start(null);
        Assert.Equal(expected.OrderBy(n => n), await Offering("dryRun", "autocad_", server));
    }

    private static async Task<IEnumerable<string>> Offering(string parameter, string prefix, ToolsetTests.Server server) =>
        (await server.ToolList()).Select(t => t!.AsObject())
            .Where(t => t["inputSchema"]?["properties"]?.AsObject().ContainsKey(parameter) == true)
            .Select(t => t["name"]!.GetValue<string>())
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(n => n).ToList();

    [Fact]
    public async Task The_server_log_does_not_contain_tool_arguments()
    {
        using var server = await ToolsetTests.Server.Start(null);
        // Once with no program running, once forwarded to a (fake) program.
        await server.Call("revit_list_elements", new JsonObject { ["nameContains"] = "ZZSENTINEL42" });
        using (new FakeHost("revit"))
            await server.Call("revit_list_elements", new JsonObject { ["nameContains"] = "ZZSENTINEL42" });
        string log = await server.StopAndReadLog();
        Assert.Contains("list_elements", log);
        Assert.DoesNotContain("ZZSENTINEL42", log);
    }

    [Fact]
    public async Task The_tool_catalog_matches_the_server()
    {
        using var server = await ToolsetTests.Server.Start(null);
        string expected = Build(await server.ToolList(), Revit(), AutoCad());
        string path = Path.Combine(Root(), "docs", "tools.md");
        if (Environment.GetEnvironmentVariable("AUTODESK_MCP_UPDATE_DOCS") == "1")
            File.WriteAllText(path, expected);
        Assert.True(File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == expected,
            "docs/tools.md is out of date: run the tests with AUTODESK_MCP_UPDATE_DOCS=1.");
    }

    private static string Build(JsonArray tools, Dictionary<string, Command> revit, Dictionary<string, Command> autocad)
    {
        var byName = tools.ToDictionary(t => t!["name"]!.GetValue<string>(), t => t!.AsObject(), StringComparer.Ordinal);
        var md = new StringBuilder();
        void Line(string text = "") => md.Append(text).Append('\n');

        Line("# Tool catalog");
        Line();
        Line("<!-- Generated by tests/AutodeskMcp.Tests/ToolCatalogTests.cs. Do not edit by hand. -->");
        Line();
        Line($"All {byName.Count} tools in version 1.1.3, grouped by [toolset](../README.md#toolsets). " +
             $"{byName.Count - InV040.Count - InV070.Count - InV080.Count - InV110.Count} are marked **new in 0.5.0**, {InV070.Count} **new in 0.7.0**, {InV080.Count} **new in 0.8.0** and {InV110.Count} **new in 1.1.0**. Live testing covers Revit 2024 and AutoCAD 2024 by direct " +
             "tool calls, not every tool or case ([results](TEST-results-live-0.5.0.md)). Some older tools also gained parameters " +
             "in 0.5.0 (see the [changelog](../CHANGELOG.md)).");
        Line();
        Line("**Access** says what a tool can do and which setting in `config.json` refuses it. The add-in enforces " +
             "those settings. See the [security and privacy note](SECURITY_PRIVACY.md).");
        Line();
        Line("| Toolset | Tools |");
        Line("|---|---|");
        foreach (var set in ToolsetManager.Sets)
            Line($"| `{set.Key}` | {string.Join(", ", set.Value.Select(t => $"[`{t}`](#{t})"))} |");

        foreach (var set in ToolsetManager.Sets)
        {
            Line();
            Line($"## {set.Key}");
            foreach (string name in set.Value)
            {
                var tool = byName[name];
                Line();
                Line($"### {name}");
                Line();
                if (InV110.Contains(name)) { Line("**new in 1.1.0**"); Line(); }
                else if (InV080.Contains(name)) { Line("**new in 0.8.0**"); Line(); }
                else if (InV070.Contains(name)) { Line("**new in 0.7.0**"); Line(); }
                else if (!InV040.Contains(name)) { Line("**new in 0.5.0**"); Line(); }
                Line(Flat(tool["description"]?.GetValue<string>()));
                Line();
                Line($"**Access:** {Access(name, tool, Behind(name, revit, autocad))}");

                var properties = tool["inputSchema"]?["properties"]?.AsObject();
                if (properties is null || properties.Count == 0) continue;
                var required = tool["inputSchema"]!["required"]?.AsArray().Select(r => r!.GetValue<string>()).ToHashSet()
                               ?? new HashSet<string>();
                Line();
                Line("| Parameter | Type | Required | Description |");
                Line("|---|---|---|---|");
                foreach (var (parameter, schema) in properties)
                    Line($"| `{parameter}` | {Type(schema)} | {(required.Contains(parameter) ? "yes" : "")} | " +
                         $"{Flat(schema?["description"]?.GetValue<string>()).Replace("|", "\\|")} |");
            }
        }
        return md.ToString();
    }

    private static bool ReadOnly(JsonObject tool) => tool["annotations"]?["readOnlyHint"]?.GetValue<bool>() ?? false;

    private static string Access(string name, JsonObject tool, Command? command)
    {
        // The server's annotation and the add-in's registration must agree before either is published.
        if (command is { Modifies: true }) Assert.False(ReadOnly(tool), $"{name} changes things but is annotated read-only");
        if (name == "enable_toolsets") return "Changes only which tools are offered.";
        if (name.Contains("_export_"))
            return "Writes new files into the export folder. Does not change the model or drawing, so it **also works " +
                   "with `allowModifications: false`**. Ctrl+Z does not remove files.";
        if (command is { Modifies: true })
        {
            string refused = command.ExecutesCode
                ? "`allowModifications: false` or `allowCodeExecution: false`"
                : "`allowModifications: false`";
            string undo = command.ExecutesCode
                ? "**Runs arbitrary code with the user's Windows rights.** Undo is not guaranteed."
                : name == "revit_reload_links" ? "Cannot be undone and may clear the Undo history."
                : name is "revit_save_document" or "revit_sync_with_central"
                    ? "Writes the file or the central model, which Ctrl+Z cannot undo. Revit asks the person at the computer first (`confirmSaveAndSync`, default true)."
                : "One Ctrl+Z step.";
            bool preview = tool["inputSchema"]?["properties"]?.AsObject().ContainsKey("dryRun") == true;
            return $"Changes the model or drawing. Refused by {refused}. {undo}" +
                   (preview ? " `dryRun: true` previews it and undoes it." : "");
        }
        if (ReadOnly(tool)) return "Reads only.";
        Assert.True(name is "revit_open_view" or "revit_set_selection", $"{name}: say what this tool can change");
        return "Changes only what is selected or shown on screen.";
    }

    private static string Type(JsonNode? schema)
    {
        var type = schema?["type"];
        string name = type is JsonArray many
            ? many.Select(t => t!.GetValue<string>()).FirstOrDefault(t => t != "null") ?? "any"
            : type?.GetValue<string>() ?? "any";
        return name == "array" ? $"list of {Type(schema!["items"])}" : name;
    }

    private static string Flat(string? text) => Regex.Replace(text ?? "", "\\s+", " ").Trim();
}
#endif
