using System;
using System.Collections.Generic;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif

namespace AutodeskMcp.Bridge;

/// <summary>The one shape every list tool returns: total, offset, returned, nextOffset (null at the end) and the items.</summary>
public static class Paging
{
    public static JsonObject Page<T>(JsonObject parameters, string name, IReadOnlyList<T> all, Func<T, JsonNode?> item,
        int defaultLimit, int maxLimit = 5000)
    {
        int limit = Compat.Clamp(parameters.Int("limit", defaultLimit), 1, maxLimit);
        int offset = Math.Max(0, parameters.Int("offset", 0));
        var items = all.Skip(offset).Take(limit).Select(item).ToArray();
        var result = new JsonObject();
        Describe(result, all.Count, offset, items.Length);
        result[name] = new JsonArray(items);
        return result;
    }

    public static void Describe(JsonObject result, int total, int offset, int returned)
    {
        result["total"] = total;
        result["offset"] = offset;
        result["returned"] = returned;
        int next = offset + returned;
        result["nextOffset"] = returned > 0 && next < total ? JsonValue.Create(next) : null;
    }
}
