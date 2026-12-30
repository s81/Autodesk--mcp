using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace AutodeskMcp.Server;

/// <summary>
/// Which tools are offered to the client, so it only carries the descriptions it needs. This saves context; it is
/// not a security control (allowModifications and allowCodeExecution are, and the add-ins enforce them).
/// </summary>
public sealed class ToolsetManager
{
    public const string SettingVar = "AUTODESK_MCP_TOOLSETS";
    private const string Common = "common";

    /// <summary>Every tool belongs to exactly one set; a test enforces it.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> Sets = new Dictionary<string, string[]>
    {
        [Common] = new[] { "list_autodesk_instances", "list_toolsets", "enable_toolsets" },
        ["revit-core"] = new[]
        {
            "revit_get_session_info", "revit_list_elements", "revit_get_elements", "revit_get_selection",
            "revit_set_selection", "revit_list_views", "revit_list_levels", "revit_set_parameters", "revit_delete_elements",
            "revit_list_warnings", "revit_model_statistics", "revit_parameter_fill_check", "revit_model_health",
        },
        ["revit-model"] = new[] { "revit_create_walls", "revit_create_levels", "revit_create_grids", "revit_create_rooms", "revit_create_family_instances", "revit_create_floors", "revit_create_roofs", "revit_create_beams", "revit_quantity_takeoff", "revit_create_schedule", "revit_get_schedule_data" },
        ["revit-docs"] = new[]
        {
            "revit_get_sheet", "revit_open_view", "revit_create_views", "revit_create_sheets", "revit_place_views",
            "revit_move_viewports", "revit_tag_elements", "revit_create_dimensions",
        },
        ["revit-families"] = new[]
        {
            "revit_list_families", "revit_audit_families", "revit_list_family_files", "revit_load_families",
            "revit_list_links", "revit_list_linked_elements", "revit_reload_links",
        },
        ["revit-save"] = new[] { "revit_save_document", "revit_sync_with_central" },
        ["revit-export"] = new[] { "revit_export_pdf", "revit_export_dwg", "revit_export_ifc", "revit_export_nwc", "revit_export_schedule" },
        ["revit-script"] = new[] { "revit_execute_csharp" },
        ["autocad-core"] = new[]
        {
            "autocad_get_session_info", "autocad_list_layers", "autocad_create_layer", "autocad_list_entities",
            "autocad_get_entities", "autocad_create_entities", "autocad_modify_entities", "autocad_list_blocks",
            "autocad_insert_block",
        },
        ["autocad-annotation"] = new[]
        {
            "autocad_create_dimensions", "autocad_create_mleaders", "autocad_create_table", "autocad_set_attributes",
            "autocad_explode_blocks",
        },
        ["autocad-prefab"] = new[]
        {
            "autocad_prefab_takeoff", "autocad_prefab_check", "autocad_prefab_register_panels", "autocad_prefab_list_panels",
            "autocad_prefab_validate", "autocad_prefab_number", "autocad_prefab_quantities",
        },
        ["autocad-export"] = new[] { "autocad_export_pdf", "autocad_export_dwg" },
        ["autocad-script"] = new[] { "autocad_execute_csharp", "autocad_send_command" },
    };

    /// <summary>Names that stand for several sets.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> Shortcuts = new Dictionary<string, string[]>
    {
        ["all"] = Sets.Keys.ToArray(),
        ["revit"] = Sets.Keys.Where(k => k.StartsWith("revit-", StringComparison.Ordinal)).ToArray(),
        ["autocad"] = Sets.Keys.Where(k => k.StartsWith("autocad-", StringComparison.Ordinal)).ToArray(),
        ["core"] = new[] { "revit-core", "autocad-core" },
        ["export"] = new[] { "revit-export", "autocad-export" },
        ["scripts"] = new[] { "revit-script", "autocad-script" },
    };

    private readonly object _lock = new();
    private readonly HashSet<string> _enabled;
    private readonly Dictionary<string, McpServerTool> _tools = new(StringComparer.Ordinal);
    private McpServerPrimitiveCollection<McpServerTool>? _offered;

    internal ToolsetManager(string? setting, Action<string> warn)
    {
        _enabled = Parse(setting, warn);
    }

    /// <summary>The sets named in the setting; everything when it is empty or names nothing known.</summary>
    internal static HashSet<string> Parse(string? setting, Action<string> warn)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        // An unset extension setting can arrive as the unsubstituted "${user_config...}" placeholder.
        string value = setting is null || setting.Contains("${") ? "" : setting;
        foreach (string name in value.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var expanded = Expand(name);
            if (expanded is null) warn($"Unknown toolset '{name}' in {SettingVar}. Known: {Known()}");
            else result.UnionWith(expanded);
        }
        if (result.Count == 0)
        {
            if (value.Trim().Length > 0) warn("No known toolset was named; offering all tools.");
            result.UnionWith(Sets.Keys);
        }
        result.Add(Common);
        return result;
    }

    private static string[]? Expand(string name)
    {
        string key = name.Trim().ToLowerInvariant();
        if (Shortcuts.TryGetValue(key, out var many)) return many;
        return Sets.ContainsKey(key) ? new[] { key } : null;
    }

    private static string Known() => string.Join(", ", Sets.Keys.Where(k => k != Common).Concat(Shortcuts.Keys));

    /// <summary>Takes over the server's tool collection, removing what is not enabled.</summary>
    internal void Attach(McpServerPrimitiveCollection<McpServerTool> offered)
    {
        lock (_lock)
        {
            _offered = offered;
            foreach (var tool in offered.ToArray()) _tools[tool.ProtocolTool.Name] = tool;
            var wanted = new HashSet<string>(_enabled.SelectMany(s => Sets[s]), StringComparer.Ordinal);
            // A tool missing from every set stays visible rather than silently disappearing.
            var known = new HashSet<string>(Sets.Values.SelectMany(t => t), StringComparer.Ordinal);
            foreach (var tool in _tools.Values)
                if (known.Contains(tool.ProtocolTool.Name) && !wanted.Contains(tool.ProtocolTool.Name))
                    offered.Remove(tool);
        }
    }

    internal JsonObject Describe()
    {
        lock (_lock)
        {
            return new JsonObject
            {
                ["toolsets"] = new JsonArray(Sets.Where(s => s.Key != Common).Select(s => (JsonNode?)new JsonObject
                {
                    ["name"] = s.Key,
                    ["enabled"] = _enabled.Contains(s.Key),
                    ["tools"] = new JsonArray(s.Value.Select(t => (JsonNode?)t).ToArray()),
                }).ToArray()),
                ["shortcuts"] = string.Join(", ", Shortcuts.Keys),
            };
        }
    }

    internal JsonObject Enable(IReadOnlyList<string> names)
    {
        if (names.Count == 0) throw new McpException($"Name at least one toolset: {Known()}");
        var sets = names.SelectMany(n => Expand(n) ?? throw new McpException($"Unknown toolset '{n}'. Known: {Known()}")).ToList();
        lock (_lock)
        {
            var added = new List<string>();
            foreach (string set in sets.Distinct())
            {
                _enabled.Add(set);
                foreach (string name in Sets[set])
                    if (_tools.TryGetValue(name, out var tool) && _offered is not null && _offered.TryAdd(tool))
                        added.Add(name);
            }
            return new JsonObject
            {
                ["added"] = new JsonArray(added.Select(a => (JsonNode?)a).ToArray()),
                ["note"] = "Lasts until the server restarts. If the new tools do not appear, this client does not refresh " +
                           "its tool list: ask the user to add the toolset in the extension settings (or " + SettingVar +
                           ") and restart Claude.",
            };
        }
    }
}
