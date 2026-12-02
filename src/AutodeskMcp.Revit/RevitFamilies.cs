using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.Revit.DB;

namespace AutodeskMcp.Revit;

/// <summary>Loadable families: list, audit, and load from the allowed family folders.</summary>
internal static class RevitFamilies
{
    // Types in these categories are used by reference (profiles, heads, balusters), so placed instances say nothing.
    private static readonly string[] ReferencedCategories =
    {
        "OST_ProfileFamilies", "OST_LevelHeads", "OST_GridHeads", "OST_SectionHeads", "OST_CalloutHeads",
        "OST_ElevationMarks", "OST_ViewportLabel", "OST_SpotElevSymbols", "OST_StairsRailingBaluster",
        "OST_RailingSupport", "OST_RailingTermination",
    };

    public static JsonNode List(Document doc, JsonObject p)
    {
        int limit = Compat.Clamp(p.Int("limit", 100), 1, 2000);
        int offset = Math.Max(0, p.Int("offset", 0));
        bool includeTypes = p.Bool("includeTypes", true);

        IEnumerable<Family> families = Families(doc);
        if (p.Str("category") is { Length: > 0 } category)
        {
            var id = RevitCommands.ResolveCategory(doc, category);
            families = families.Where(f => f.FamilyCategory is { } c && c.Id == id);
        }
        if (p.Str("nameContains") is { Length: > 0 } fragment)
            families = families.Where(f => Compat.ContainsIgnoreCase(f.Name, fragment));

        var all = families.OrderBy(CategoryName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var counts = InstanceCounts(doc);

        var page = all.Skip(offset).Take(limit).Select(f =>
        {
            var symbols = Symbols(doc, f);
            var o = new JsonObject
            {
                ["id"] = f.Id.IdValue(),
                ["name"] = f.Name,
                ["category"] = CategoryName(f),
                ["isInPlace"] = f.IsInPlace,
                ["isEditable"] = f.IsEditable,
                ["typeCount"] = symbols.Count,
                ["instanceCount"] = symbols.Sum(s => Count(counts, s)),
            };
            if (includeTypes)
                o["types"] = new JsonArray(symbols.Select(s => (JsonNode?)new JsonObject
                {
                    ["id"] = s.Id.IdValue(),
                    ["name"] = s.Name,
                    ["instanceCount"] = Count(counts, s),
                }).ToArray());
            return (JsonNode?)o;
        }).ToArray();

        return new JsonObject
        {
            ["total"] = all.Count,
            ["offset"] = offset,
            ["returned"] = page.Length,
            ["families"] = new JsonArray(page),
        };
    }

    public static JsonNode Audit(Document doc, JsonObject p)
    {
        int limit = Compat.Clamp(p.Int("limit", 100), 1, 2000);
        var counts = InstanceCounts(doc);
        var referenced = new HashSet<long>(ReferencedCategories
            .Where(n => Enum.TryParse(n, out BuiltInCategory _))
            .Select(n => new ElementId((BuiltInCategory)Enum.Parse(typeof(BuiltInCategory), n)).IdValue()));
        var purgeable = Purgeable(doc);

        var families = Families(doc).Select(f => new { Family = f, Category = CategoryName(f), Symbols = Symbols(doc, f) })
            .OrderBy(f => f.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.Family.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var emptyFamilies = new List<JsonNode?>();
        var emptyTypes = new List<JsonNode?>();
        var inPlace = new List<JsonNode?>();
        var copies = new List<JsonNode?>();
        var skippedCategories = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var byCategory = new List<JsonNode?>();

        foreach (var group in families.GroupBy(f => f.Category))
        {
            int types = 0, without = 0;
            var familyNames = new HashSet<string>(group.Select(f => f.Family.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var f in group)
            {
                types += f.Symbols.Count;
                if (f.Family.IsInPlace)
                    inPlace.Add(new JsonObject { ["familyId"] = f.Family.Id.IdValue(), ["family"] = f.Family.Name, ["category"] = f.Category });

                if (FamilyFiles.CopyOf(f.Family.Name, familyNames) is { } original)
                    copies.Add(new JsonObject { ["familyId"] = f.Family.Id.IdValue(), ["family"] = f.Family.Name, ["looksLikeCopyOf"] = original });
                var typeNames = new HashSet<string>(f.Symbols.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
                foreach (var s in f.Symbols)
                    if (FamilyFiles.CopyOf(s.Name, typeNames) is { } originalType)
                        copies.Add(new JsonObject { ["typeId"] = s.Id.IdValue(), ["family"] = f.Family.Name, ["type"] = s.Name, ["looksLikeCopyOf"] = originalType });

                if (f.Family.FamilyCategory is { } c && referenced.Contains(c.Id.IdValue()))
                {
                    skippedCategories.Add(f.Category);
                    continue;
                }

                var unplaced = f.Symbols.Where(s => Count(counts, s) == 0).ToList();
                without += unplaced.Count;
                if (unplaced.Count == f.Symbols.Count)
                    emptyFamilies.Add(new JsonObject { ["familyId"] = f.Family.Id.IdValue(), ["family"] = f.Family.Name, ["category"] = f.Category });
                foreach (var s in unplaced)
                {
                    var o = new JsonObject { ["typeId"] = s.Id.IdValue(), ["family"] = f.Family.Name, ["type"] = s.Name, ["category"] = f.Category };
                    if (purgeable is not null) o["revitSaysUnused"] = purgeable.Contains(s.Id.IdValue());
                    emptyTypes.Add(o);
                }
            }
            byCategory.Add(new JsonObject
            {
                ["category"] = group.Key,
                ["families"] = group.Count(),
                ["types"] = types,
                ["typesWithoutInstances"] = without,
            });
        }

        static JsonObject Capped(List<JsonNode?> items, int max) =>
            new() { ["total"] = items.Count, ["items"] = new JsonArray(items.Take(max).ToArray()) };

        return new JsonObject
        {
            ["families"] = families.Count,
            ["types"] = families.Sum(f => f.Symbols.Count),
            ["byCategory"] = new JsonArray(byCategory.ToArray()),
            ["familiesWithoutInstances"] = Capped(emptyFamilies, limit),
            ["typesWithoutInstances"] = Capped(emptyTypes, limit),
            ["inPlaceFamilies"] = Capped(inPlace, limit),
            ["possibleCopies"] = Capped(copies, limit),
            ["usageNotCounted"] = new JsonArray(skippedCategories.Select(c => (JsonNode?)c).ToArray()),
            ["note"] = "'Without instances' is not proof of 'unused': a type can be referenced by another type, " +
                       "a schedule, a legend or a setting. " + (purgeable is null
                           ? "Check before deleting."
                           : "'revitSaysUnused' is Revit's own purge analysis."),
        };
    }

    /// <summary>Revit's purge analysis, available from Revit 2024; null before that.</summary>
    private static HashSet<long>? Purgeable(Document doc)
    {
#if REVIT2022 || REVIT2023
        return null;
#else
        try
        {
            // An empty category set asks about every category.
            return new HashSet<long>(doc.GetUnusedElements(new HashSet<ElementId>()).Select(id => id.IdValue()));
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException)
        {
            return null; // the audit still reports its own counts
        }
#endif
    }

    public static JsonNode ListFiles(IReadOnlyList<string> folders, JsonObject p)
    {
        int limit = Compat.Clamp(p.Int("limit", 200), 1, 5000);
        var files = FamilyFiles.Find(folders, p.Str("nameContains"));
        return new JsonObject
        {
            ["folders"] = new JsonArray(folders.Select(f => (JsonNode?)new JsonObject { ["path"] = f, ["exists"] = Directory.Exists(f) }).ToArray()),
            ["total"] = files.Count,
            ["files"] = new JsonArray(files.Take(limit).Select(e => (JsonNode?)new JsonObject
            {
                ["folder"] = e.Folder,
                ["file"] = e.File,
                ["bytes"] = e.Bytes,
                ["modified"] = e.Modified.ToString("yyyy-MM-dd"),
            }).ToArray()),
        };
    }

    public static JsonNode Load(Document doc, IReadOnlyList<string> folders, JsonObject p)
    {
        bool overwrite = p.Bool("overwrite", false);
        bool overwriteValues = p.Bool("overwriteParameterValues", false);
        if (overwriteValues && !overwrite) throw new BridgeException("overwriteParameterValues needs overwrite.");

        // Every path is checked before anything is loaded.
        var requests = p.ReqArray("families").Select((n, i) =>
        {
            var spec = Params.Obj(n, $"families[{i}]");
            return (Path: FamilyFiles.Resolve(folders, spec.ReqStr("file"), spec.Str("folder")), Types: spec.Strings("types"));
        }).ToList();
        if (requests.Count == 0) throw new BridgeException("'families' is empty.");

        return RevitTransactions.Run(doc, "MCP: Load families", () =>
        {
            var results = new JsonArray();
            foreach (var (path, types) in requests)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    if (types.Count == 0) results.Add(LoadWhole(doc, path, name, new LoadOptions(overwrite, overwriteValues)));
                    else
                        foreach (string type in types)
                            results.Add(LoadType(doc, path, name, type, new LoadOptions(overwrite, overwriteValues)));
                }
                catch (Exception ex) when (ex is not BridgeException)
                {
                    throw new BridgeException(
                        $"Could not load '{path}': {ex.Message} (A family saved in a newer Revit version cannot be loaded.) Nothing was changed.");
                }
            }
            return results;
        });
    }

    private static JsonNode LoadWhole(Document doc, string path, string name, LoadOptions options)
    {
        bool existed = FindFamily(doc, name) is not null;
        if (doc.LoadFamily(path, options, out Family loaded) && loaded is not null)
            return Result(doc, loaded, path, existed ? "overwritten" : "loaded");

        var present = FindFamily(doc, name) ?? throw new BridgeException($"Revit did not load '{path}'. Nothing was changed.");
        return Result(doc, present, path, options.Declined
            ? "alreadyLoaded: differs from the file and was kept (pass overwrite to replace it)"
            : "alreadyLoaded: nothing to change");
    }

    private static JsonNode LoadType(Document doc, string path, string name, string type, LoadOptions options)
    {
        if (doc.LoadFamilySymbol(path, type, options, out FamilySymbol symbol) && symbol is not null)
            return new JsonObject { ["file"] = path, ["familyId"] = symbol.Family.Id.IdValue(), ["family"] = symbol.Family.Name, ["typeId"] = symbol.Id.IdValue(), ["type"] = symbol.Name, ["status"] = "loaded" };

        var family = FindFamily(doc, name);
        var present = family is null ? null : Symbols(doc, family).FirstOrDefault(s => string.Equals(s.Name, type, StringComparison.OrdinalIgnoreCase));
        if (present is null) throw new BridgeException($"Revit did not load type '{type}' from '{path}'. Check the type name. Nothing was changed.");
        return new JsonObject { ["file"] = path, ["familyId"] = family!.Id.IdValue(), ["family"] = family.Name, ["typeId"] = present.Id.IdValue(), ["type"] = present.Name, ["status"] = "alreadyLoaded" };
    }

    private static JsonObject Result(Document doc, Family family, string path, string status) => new()
    {
        ["file"] = path,
        ["familyId"] = family.Id.IdValue(),
        ["family"] = family.Name,
        ["category"] = CategoryName(family),
        ["status"] = status,
        ["types"] = new JsonArray(Symbols(doc, family)
            .Select(s => (JsonNode?)new JsonObject { ["id"] = s.Id.IdValue(), ["name"] = s.Name }).ToArray()),
    };

    private sealed class LoadOptions : IFamilyLoadOptions
    {
        private readonly bool _overwrite;
        private readonly bool _values;

        public LoadOptions(bool overwrite, bool values)
        {
            _overwrite = overwrite;
            _values = values;
        }

        /// <summary>Revit found a different version in the project and we kept it.</summary>
        public bool Declined { get; private set; }

        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = _values;
            if (!_overwrite) Declined = true;
            return _overwrite;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        {
            // Without overwrite, a nested shared family already in the project stays as it is.
            source = _overwrite ? FamilySource.Family : FamilySource.Project;
            overwriteParameterValues = _values;
            return true;
        }
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerable<Family> Families(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>();

    private static Family? FindFamily(Document doc, string name) =>
        Families(doc).FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));

    private static string CategoryName(Family f) => f.FamilyCategory?.Name ?? "";

    private static List<FamilySymbol> Symbols(Document doc, Family family) =>
        family.GetFamilySymbolIds().Select(id => doc.GetElement(id)).OfType<FamilySymbol>()
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();

    // Counting by type id over all instances also covers tags, which are not FamilyInstance elements.
    private static Dictionary<long, int> InstanceCounts(Document doc)
    {
        var counts = new Dictionary<long, int>();
        foreach (var element in new FilteredElementCollector(doc).WhereElementIsNotElementType())
        {
            var type = element.GetTypeId();
            if (type == ElementId.InvalidElementId) continue;
            counts.TryGetValue(type.IdValue(), out int n);
            counts[type.IdValue()] = n + 1;
        }
        return counts;
    }

    private static int Count(Dictionary<long, int> counts, FamilySymbol symbol) =>
        counts.TryGetValue(symbol.Id.IdValue(), out int n) ? n : 0;
}
