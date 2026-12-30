using System;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif

namespace AutodeskMcp.Bridge;

/// <summary>A preview: the edit runs in full and is then undone, so the reply says what would happen.</summary>
public static class DryRun
{
    /// <summary>
    /// What an AutoCAD add-in lists in <see cref="InstanceInfo.Features"/> once it honours <c>dryRun</c>. An older
    /// add-in ignores the parameter and would make the change, so the server must not send it a preview.
    /// </summary>
    public const string Feature = "dry-run";

    public static bool SupportedBy(InstanceInfo instance) =>
        Array.IndexOf((instance.Features ?? "").Split(','), Feature) >= 0;

    public static bool Requested(JsonObject? parameters)
    {
        if (parameters?["dryRun"] is not { } node) return false;
        // Reading anything else as "false" would make the change the caller asked only to see.
        return node is JsonValue value && value.TryGetValue(out bool dry)
            ? dry
            : throw new BridgeException("'dryRun' must be true or false. Nothing was changed.");
    }

    public static JsonObject Finish(JsonObject parameters, JsonObject result, Action commit, Action undo)
    {
        if (!Requested(parameters))
        {
            commit();
            return result;
        }
        undo();
        result["dryRun"] = true;
        result["dryRunNote"] = "Dry run: nothing was changed. Handles of objects this edit would have created do not exist; " +
                               "run again without dryRun to make the change.";
        return result;
    }
}
