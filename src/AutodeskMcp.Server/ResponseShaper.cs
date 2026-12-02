using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using AutodeskMcp.Bridge;

namespace AutodeskMcp.Server;

/// <summary>
/// Turns a tool result into compact JSON no longer than the cap. This is the backstop behind paging: the largest
/// lists are shortened and the reply says so. It never fails a call, because the work (possibly a change to the
/// model) has already happened.
/// </summary>
internal static class ResponseShaper
{
    public const string MaxCharsVar = "AUTODESK_MCP_MAX_RESPONSE_CHARS";
    // Claude Code saves a longer text result to a file instead of reading it (above 50,000 characters).
    public const int DefaultMaxChars = 48_000;
    private const int MinMaxChars = 4_000;
    private const string Hint =
        "The reply was shortened to fit the size limit. If this call changed something, the change was applied: do not " +
        "repeat it. To see the rest, page with offset/limit, or ask for less (fewer ids, parameterNames, a filter).";

    // Non-ASCII text (Arabic names, for instance) stays readable instead of costing six characters per letter.
    private static readonly JsonSerializerOptions Compact = new(BridgeJson.Options)
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int MaxChars { get; } = ParseMax(Environment.GetEnvironmentVariable(MaxCharsVar));

    internal static int ParseMax(string? value) =>
        int.TryParse(value, out int n) && n > 0 ? Math.Max(MinMaxChars, n) : DefaultMaxChars;

    public static string Render(JsonNode? result) => Render(result, MaxChars);

    internal static string Render(JsonNode? result, int maxChars)
    {
        if (result is null) return "null";
        string text = Text(result);
        if (text.Length <= maxChars) return text;
        try
        {
            return Shorten(result.DeepClone(), text, maxChars);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Excerpt(text, maxChars);
        }
    }

    private static string Text(JsonNode? node) => node is null ? "null" : node.ToJsonString(Compact);

    private static string Shorten(JsonNode root, string original, int maxChars)
    {
        // A bare list is wrapped so there is somewhere to say that it was shortened.
        if (root is JsonArray bare) root = new JsonObject { ["items"] = bare };
        if (root is not JsonObject top) return Excerpt(original, maxChars);

        var notes = new JsonArray();
        var info = new JsonObject { ["hint"] = Hint, ["lists"] = notes };
        top["truncated"] = info;

        var done = new HashSet<JsonArray>();
        for (int round = 0; round < 8; round++)
        {
            string current = Text(top);
            if (current.Length <= maxChars) return current;

            var target = Arrays(top, "", 0)
                .Where(a => a.Array != notes && a.Array.Count > 0 && !done.Contains(a.Array))
                .Select(a => (a.Array, a.Path, a.Parent, Size: Text(a.Array).Length))
                .OrderByDescending(a => a.Size)
                .FirstOrDefault();
            if (target.Array is null) break;
            done.Add(target.Array);

            int total = target.Array.Count;
            var sizes = target.Array.Select(i => Text(i).Length + 1).ToList();
            // Room for everything else, plus the note about this list.
            int budget = maxChars - (current.Length - sizes.Sum()) - 300;
            int keep = 0, used = 0;
            while (keep < total && used + sizes[keep] <= budget) used += sizes[keep++];
            if (keep == total) continue;
            while (target.Array.Count > keep) target.Array.RemoveAt(target.Array.Count - 1);

            var note = new JsonObject { ["path"] = target.Path, ["kept"] = keep, ["of"] = total };
            notes.Add(note);

            if (IsPagedList(top, target.Parent, target.Path, total) && top["offset"] is JsonValue o && o.TryGetValue(out int offset))
            {
                // A single item too big to send would otherwise be asked for again forever.
                if (keep == 0)
                    note["skipped"] = $"The item at offset {offset} is too large on its own; ask for it with narrower options.";
                top["returned"] = keep;
                top["nextOffset"] = offset + Math.Max(1, keep);
            }
            else if (keep == 0)
            {
                note["skipped"] = "Even one item is too large; ask for fewer ids or narrower options.";
            }
        }

        string shortened = Text(top);
        return shortened.Length <= maxChars ? shortened : Excerpt(original, maxChars);
    }

    /// <summary>Whether a list is the one offset/returned/nextOffset describe, not a side list such as a header.</summary>
    private static bool IsPagedList(JsonObject top, JsonObject? parent, string name, int count) =>
        parent == top && name is not ("header" or "folders" or "warnings") &&
        top["returned"] is JsonValue r && r.TryGetValue(out int returned) && returned == count;

    private static IEnumerable<(JsonArray Array, string Path, JsonObject? Parent)> Arrays(JsonObject o, string prefix, int depth)
    {
        foreach (var (key, value) in o)
        {
            if (key == "truncated") continue;
            if (value is JsonArray a) yield return (a, prefix + key, o);
            else if (value is JsonObject child && depth < 3)
                foreach (var nested in Arrays(child, prefix + key + ".", depth + 1))
                    yield return nested;
        }
    }

    private static string Excerpt(string text, int maxChars)
    {
        // Escaping can double the excerpt's length, so take well under half.
        int length = Math.Min(text.Length, Math.Max(0, maxChars / 2 - 600));
        return Text(new JsonObject
        {
            ["truncated"] = new JsonObject { ["hint"] = Hint, ["originalChars"] = text.Length },
            ["excerpt"] = text.Substring(0, length),
        });
    }
}
