using System;
using System.Collections.Generic;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace AutodeskMcp.AutoCAD;

/// <summary>Dimensions, multileaders, tables, block explode and attribute edits. Each call is one transaction.</summary>
internal static class AcadAnnotation
{
    private const int MaxTableCells = 5000;
    private const int MaxReported = 500;

    // ---------------------------------------------------------------- dimensions and leaders

    public static JsonNode CreateDimensions(Database db, Transaction tr, JsonObject p)
    {
        var specs = Specs(p, "dimensions");
        var space = Space(db, tr, p);
        var created = new JsonArray();
        for (int i = 0; i < specs.Count; i++)
        {
            var s = specs[i];
            string at = $"dimensions[{i}]";
            Point3d Required(string name) => AcadCommands.Pt(s[name], $"{at}.{name}");
            var points = s.Array("points");
            Point3d Point(int n) => points is not null && points.Count > n
                ? AcadCommands.Pt(points[n], $"{at}.points[{n}]")
                : throw new BridgeException($"{at} needs {n + 1} point(s) in 'points'.");

            string type = s.ReqStr("type").Trim().ToLowerInvariant();
            Dimension dimension = type switch
            {
                "aligned" => new AlignedDimension(),
                "linear" => new RotatedDimension(),
                "angular" => new Point3AngularDimension(),
                "radial" => new RadialDimension(),
                "diametric" => new DiametricDimension(),
                _ => throw new BridgeException($"{at}: unknown type '{type}'. Use aligned, linear, angular, radial or diametric."),
            };
            dimension.SetDatabaseDefaults(db);
            dimension.DimensionStyle = Style(db, tr, db.DimStyleTableId, db.Dimstyle, s.Str("style"), "Dimension style");

            switch (dimension)
            {
                case AlignedDimension a:
                    a.XLine1Point = Point(0);
                    a.XLine2Point = Point(1);
                    a.DimLinePoint = Required("linePoint");
                    break;
                case RotatedDimension r:
                    r.XLine1Point = Point(0);
                    r.XLine2Point = Point(1);
                    r.DimLinePoint = Required("linePoint");
                    r.Rotation = AcadCommands.Rad(s.Double("rotation") ?? 0);
                    break;
                case Point3AngularDimension g:
                    g.CenterPoint = Required("center");
                    g.XLine1Point = Point(0);
                    g.XLine2Point = Point(1);
                    g.ArcPoint = Required("linePoint");
                    break;
                case RadialDimension rad:
                    rad.Center = Required("center");
                    rad.ChordPoint = Point(0);
                    rad.LeaderLength = s.Double("leaderLength") ?? 0;
                    break;
                case DiametricDimension dia:
                    dia.ChordPoint = Point(0);
                    dia.FarChordPoint = Point(1);
                    dia.LeaderLength = s.Double("leaderLength") ?? 0;
                    break;
            }
            if (s.Str("text") is { Length: > 0 } text) dimension.DimensionText = text;
            Append(db, tr, space, dimension, s);
            MakeAnnotativeLikeStyle(db, tr, space, dimension);
            dimension.RecomputeDimensionBlock(true);
            created.Add(new JsonObject { ["handle"] = dimension.Handle.ToString(), ["measurement"] = AcadJson.Measurement(dimension) });
        }
        return new JsonObject { ["created"] = created };
    }

    // A dimension does not become annotative from its style when created through the API.
    private static void MakeAnnotativeLikeStyle(Database db, Transaction tr, BlockTableRecord space, Dimension dimension)
    {
        var style = (DimStyleTableRecord)tr.GetObject(dimension.DimensionStyle, OpenMode.ForRead);
        if (style.Annotative != AnnotativeStates.True) return;

        var current = db.Cannoscale;
        bool paper = space.IsLayout && space.ObjectId != SymbolUtilityServices.GetBlockModelSpaceId(db);
        var scale = paper ? FullScale(db) ?? current : current;
        // Turning the flag on converts the sizes as if the dimension already existed, shrinking them by the scale.
        using var sizes = dimension.GetDimstyleData();
        try
        {
            // The flag also attaches the current scale, so a paper layout needs 1:1 to be current meanwhile.
            if (paper) db.Cannoscale = scale;
            dimension.Annotative = AnnotativeStates.True;
            if (!dimension.HasContext(scale)) dimension.AddContext(scale);
            dimension.SetDimstyleData(sizes);
        }
        finally
        {
            if (paper) db.Cannoscale = current;
        }
    }

    private static AnnotationScale? FullScale(Database db) =>
        db.ObjectContextManager.GetContextCollection("ACDB_ANNOTATIONSCALES")
            .Cast<ObjectContext>().OfType<AnnotationScale>()
            .FirstOrDefault(s => Math.Abs(s.Scale - 1) < 1e-9);

    public static JsonNode CreateMLeaders(Database db, Transaction tr, JsonObject p)
    {
        var specs = Specs(p, "leaders");
        var space = Space(db, tr, p);
        var created = new JsonArray();
        for (int i = 0; i < specs.Count; i++)
        {
            var s = specs[i];
            string at = $"leaders[{i}]";
            var arrows = s.Array("arrowPoints");
            if (arrows is null || arrows.Count == 0) throw new BridgeException($"{at} needs at least one point in 'arrowPoints'.");
            var textPoint = AcadCommands.Pt(s["textPoint"], at + ".textPoint");

            var leader = new MLeader();
            leader.SetDatabaseDefaults(db);
            leader.MLeaderStyle = Style(db, tr, db.MLeaderStyleDictionaryId, db.MLeaderstyle, s.Str("style"), "Multileader style");
            leader.ContentType = ContentType.MTextContent;
            using (var text = new MText())
            {
                text.SetDatabaseDefaults(db);
                text.Contents = s.ReqStr("text");
                text.Location = textPoint;
                leader.MText = text;
            }
            int cluster = leader.AddLeader();
            for (int n = 0; n < arrows.Count; n++)
            {
                int line = leader.AddLeaderLine(cluster);
                leader.AddFirstVertex(line, AcadCommands.Pt(arrows[n], $"{at}.arrowPoints[{n}]"));
                // The lines of a cluster share its connection point; setting it again throws eInvalidContext.
                if (n == 0) leader.AddLastVertex(line, textPoint);
            }
            if (s.Double("textHeight") is double height)
            {
                if (height <= 0) throw new BridgeException($"{at}.textHeight must be positive.");
                leader.TextHeight = height;
            }
            Append(db, tr, space, leader, s);
            created.Add(leader.Handle.ToString());
        }
        return new JsonObject { ["createdHandles"] = created };
    }

    // ---------------------------------------------------------------- tables

    public static JsonNode CreateTable(Database db, Transaction tr, JsonObject p)
    {
        string? title = p.Str("title") is { Length: > 0 } t ? t : null;
        var headers = p.Array("headers")?.Select(h => h?.ToString() ?? "").ToList();
        if (headers is { Count: 0 }) headers = null;
        var rows = (p.Array("rows") ?? new JsonArray())
            .Select((r, i) => r is JsonArray cells
                ? cells.Select(c => c?.ToString() ?? "").ToList()
                : throw new BridgeException($"rows[{i}] must be an array of cell texts."))
            .ToList();

        var body = new List<(string Style, List<string> Cells)>();
        if (headers is not null) body.Add(("_HEADER", headers));
        body.AddRange(rows.Select(r => ("_DATA", r)));
        if (body.Count == 0) throw new BridgeException("Pass 'headers' and/or 'rows'.");
        int columns = body.Max(r => r.Cells.Count);
        if (columns == 0) throw new BridgeException("The table has no columns.");
        int total = body.Count + (title is null ? 0 : 1);
        if ((long)total * columns > MaxTableCells)
            throw new BridgeException($"The table would have {(long)total * columns} cells; the limit is {MaxTableCells}.");

        var widths = p.Array("columnWidths");
        if (widths is not null && widths.Count != columns)
            throw new BridgeException($"columnWidths needs {columns} values, one per column.");

        var table = new Table();
        table.SetDatabaseDefaults(db);
        table.TableStyle = Style(db, tr, db.TableStyleDictionaryId, db.Tablestyle, p.Str("style"), "Table style");
        table.Position = AcadCommands.Pt(p["position"], "position");
        table.SetSize(total, columns);

        double textHeight = Positive(p, "textHeight") ?? db.Textsize;
        table.SetRowHeight(Positive(p, "rowHeight") ?? textHeight * 1.8);
        if (widths is null)
        {
            int longest = body.SelectMany(r => r.Cells).Select(c => c.Length).DefaultIfEmpty(0).Max();
            table.SetColumnWidth(textHeight * Math.Max(6, Math.Min(longest, 40)) * 0.9);
        }
        else
        {
            for (int c = 0; c < columns; c++)
            {
                double width = Params.ToDouble(widths[c] ?? throw new BridgeException("columnWidths must be numbers."), $"columnWidths[{c}]");
                table.Columns[c].Width = width > 0 ? width : throw new BridgeException("columnWidths must be positive numbers.");
            }
        }

        // The style merges its first row as a title. Undo that, then merge only when there is a title.
        if (table.Cells[0, 0].IsMerged == true)
            table.UnmergeCells(CellRange.Create(table, 0, 0, 0, columns - 1));

        int row = 0;
        if (title is not null)
        {
            Fill(table, 0, "_TITLE", new List<string> { title }, columns, textHeight);
            if (columns > 1) table.MergeCells(CellRange.Create(table, 0, 0, 0, columns - 1));
            row = 1;
        }
        foreach (var (style, cells) in body) Fill(table, row++, style, cells, columns, textHeight);

        var space = Space(db, tr, p);
        Append(db, tr, space, table, p);
        table.GenerateLayout();
        return new JsonObject { ["handle"] = table.Handle.ToString(), ["rows"] = total, ["columns"] = columns };
    }

    private static void Fill(Table table, int row, string style, List<string> cells, int columns, double textHeight)
    {
        table.Rows[row].Style = style;
        for (int c = 0; c < columns; c++)
        {
            table.Cells[row, c].TextString = c < cells.Count ? Literal(cells[c]) : "";
            table.Cells[row, c].TextHeight = textHeight;
        }
    }

    // Cell text is MText: escape its format characters so data shows exactly as given.
    private static string Literal(string text) => text.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}")
        .Replace("\r\n", "\n").Replace("\n", "\\P");

    // ---------------------------------------------------------------- attributes

    public static JsonNode SetAttributes(Database db, Transaction tr, JsonObject p)
    {
        if (p["attributes"] is not JsonObject given) throw new BridgeException("Pass 'attributes' as tag-to-value pairs.");
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in given) values[kv.Key] = kv.Value?.ToString() ?? "";
        if (values.Count == 0) throw new BridgeException("'attributes' is empty.");

        var handles = p.Strings("handles").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        string blockName = p.Str("blockName") ?? "";
        if ((handles.Count == 0) == (blockName.Length == 0)) throw new BridgeException("Pass either handles or blockName.");

        var references = handles.Count > 0
            ? handles.Select(h => Reference(db, tr, h)).ToList()
            : ReferencesOf(db, tr, blockName, p.Str("space"));
        if (references.Count == 0) throw new BridgeException($"No references of block '{blockName}' were found.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var constant = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changes = new JsonArray();
        int changed = 0, touched = 0;
        foreach (var reference in references)
        {
            bool any = false;
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (tr.GetObject(id, OpenMode.ForRead) is not AttributeReference attribute) continue;
                if (!values.TryGetValue(attribute.Tag, out string? value)) continue;
                seen.Add(attribute.Tag);
                if (attribute.IsConstant) { constant.Add(attribute.Tag); continue; }
                RequireUnlocked(tr, reference);
                RequireUnlocked(tr, attribute);

                string before = attribute.IsMTextAttribute ? attribute.MTextAttribute.Contents : attribute.TextString;
                if (!attribute.IsWriteEnabled) attribute.UpgradeOpen();
                if (attribute.IsMTextAttribute)
                {
                    var text = attribute.MTextAttribute;
                    text.Contents = value;
                    attribute.MTextAttribute = text;
                    attribute.UpdateMTextAttribute();
                }
                else
                {
                    attribute.TextString = value;
                    // Justified attributes must be re-aligned or they drift from their alignment point.
                    if (attribute.Justify != AttachmentPoint.BaseLeft) attribute.AdjustAlignment(db);
                }
                changed++;
                any = true;
                if (changes.Count < MaxReported)
                    changes.Add(new JsonObject { ["handle"] = reference.Handle.ToString(), ["tag"] = attribute.Tag, ["old"] = before, ["new"] = value });
            }
            if (any)
            {
                if (!reference.IsWriteEnabled) reference.UpgradeOpen();
                reference.RecordGraphicsModified(true);
                touched++;
            }
        }

        // Constant attributes have no per-reference object; find them on the definition.
        foreach (var definitionId in references.Select(r => r.IsDynamicBlock ? r.DynamicBlockTableRecord : r.BlockTableRecord).Distinct())
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(definitionId, OpenMode.ForRead))
                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition { Constant: true } d && values.ContainsKey(d.Tag))
                    constant.Add(d.Tag);

        var unknown = values.Keys.Where(k => !seen.Contains(k) && !constant.Contains(k)).ToList();
        if (changed == 0)
            throw new BridgeException($"Nothing was changed. Unknown tags: {Join(unknown)}; constant tags (edit the block definition): {Join(constant)}.");

        return new JsonObject
        {
            ["blocksChanged"] = touched,
            ["attributesChanged"] = changed,
            ["unknownAttributeTags"] = Strings(unknown),
            ["constantAttributeTags"] = Strings(constant),
            ["changes"] = changes,
        };
    }

    private static List<BlockReference> ReferencesOf(Database db, Transaction tr, string blockName, string? space)
    {
        var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var spaces = new List<ObjectId>();
        if (!string.IsNullOrWhiteSpace(space)) spaces.Add(AcadCommands.SpaceId(db, tr, space));
        else
            foreach (ObjectId id in table)
                if (((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).IsLayout) spaces.Add(id);

        var result = new List<BlockReference>();
        foreach (var spaceId in spaces)
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead))
                if (tr.GetObject(id, OpenMode.ForRead) is BlockReference reference and not Table &&
                    string.Equals(AcadJson.EffectiveName(reference, tr), blockName, StringComparison.OrdinalIgnoreCase))
                    result.Add(reference);
        return result;
    }

    // ---------------------------------------------------------------- explode

    public static JsonNode ExplodeBlocks(Database db, Transaction tr, JsonObject p)
    {
        var handles = p.Strings("handles").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (handles.Count == 0) throw new BridgeException("Pass at least one handle.");
        bool asText = p.Bool("attributesAsText", true);

        var results = new JsonArray();
        foreach (string handle in handles)
        {
            var reference = Reference(db, tr, handle);
            if (reference is MInsertBlock) throw new BridgeException($"{handle} is a block array (MINSERT) and cannot be exploded.");
            var definition = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            string name = AcadJson.EffectiveName(reference, tr);
            if (definition.IsFromExternalReference || definition.IsDependent)
                throw new BridgeException($"{handle} ('{name}') is an external reference; bind it before exploding.");
            if (!definition.Explodable) throw new BridgeException($"Block '{name}' is marked as not explodable.");
            RequireUnlocked(tr, reference);

            var parts = new DBObjectCollection();
            try { reference.Explode(parts); }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                throw new BridgeException($"{handle} ('{name}') cannot be exploded: {ex.Message} (often non-uniform scale). Nothing was changed.");
            }

            var entities = new List<Entity>();
            foreach (DBObject part in parts)
            {
                if (asText && part is AttributeDefinition attributeDefinition)
                {
                    // Variable definitions are replaced by the reference's values below; constant ones keep theirs.
                    if (attributeDefinition.Constant && !attributeDefinition.Invisible)
                        entities.Add(ToText(db, attributeDefinition,
                            attributeDefinition.IsMTextAttributeDefinition ? attributeDefinition.MTextAttributeDefinition : null));
                    part.Dispose();
                }
                else if (part is Entity entity) entities.Add(entity);
                else part.Dispose();
            }
            if (asText)
                foreach (ObjectId id in reference.AttributeCollection)
                    if (tr.GetObject(id, OpenMode.ForRead) is AttributeReference { Invisible: false } attribute)
                        entities.Add(ToText(db, attribute, attribute.IsMTextAttribute ? attribute.MTextAttribute : null));

            var owner = (BlockTableRecord)tr.GetObject(reference.BlockId, OpenMode.ForWrite);
            var created = new JsonArray();
            foreach (var entity in entities)
            {
                owner.AppendEntity(entity);
                tr.AddNewlyCreatedDBObject(entity, true);
                if (created.Count < MaxReported) created.Add(entity.Handle.ToString());
            }
            reference.UpgradeOpen();
            reference.Erase();
            results.Add(new JsonObject
            {
                ["erased"] = handle,
                ["blockName"] = name,
                ["createdCount"] = entities.Count,
                ["createdHandles"] = created,
            });
        }
        return new JsonObject { ["exploded"] = results };
    }

    private static Entity ToText(Database db, DBText source, MText? multiline)
    {
        if (multiline is not null)
        {
            var copy = (MText)multiline.Clone();
            copy.SetPropertiesFrom(source);
            return copy;
        }
        var text = new DBText();
        text.SetDatabaseDefaults(db);
        text.SetPropertiesFrom(source);
        text.TextStyleId = source.TextStyleId;
        text.Normal = source.Normal;
        text.Height = source.Height;
        text.WidthFactor = source.WidthFactor;
        text.Oblique = source.Oblique;
        text.Rotation = source.Rotation;
        text.Position = source.Position;
        text.TextString = source.TextString;
        if (source.Justify != AttachmentPoint.BaseLeft)
        {
            text.Justify = source.Justify;
            text.AlignmentPoint = source.AlignmentPoint;
            text.AdjustAlignment(db);
        }
        return text;
    }

    // ---------------------------------------------------------------- helpers

    private static BlockReference Reference(Database db, Transaction tr, string handle) =>
        tr.GetObject(AcadCommands.ParseHandle(db, handle), OpenMode.ForRead) is BlockReference reference and not Table
            ? reference
            : throw new BridgeException($"{handle} is not a block reference.");

    // Opening an entity on a locked layer for write fails with a bare eOnLockedLayer.
    private static void RequireUnlocked(Transaction tr, Entity entity)
    {
        var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
        if (layer.IsLocked)
            throw new BridgeException($"Layer '{layer.Name}' is locked. Unlock it with autocad_create_layer, then retry. Nothing was changed.");
    }

    /// <summary>A named style from a style table or dictionary, or <paramref name="current"/> when no name is given.</summary>
    private static ObjectId Style(Database db, Transaction tr, ObjectId containerId, ObjectId current, string? name, string what)
    {
        if (string.IsNullOrWhiteSpace(name)) return current;
        var names = new List<string>();
        var container = tr.GetObject(containerId, OpenMode.ForRead);
        if (container is DimStyleTable table)
        {
            if (table.Has(name!)) return table[name!];
            foreach (ObjectId id in table) names.Add(((DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name);
        }
        else
        {
            foreach (DBDictionaryEntry entry in (DBDictionary)container)
            {
                if (string.Equals(entry.Key, name, StringComparison.OrdinalIgnoreCase)) return entry.Value;
                names.Add(entry.Key);
            }
        }
        throw new BridgeException($"{what} '{name}' does not exist. Available: {string.Join(", ", names)}");
    }

    private static BlockTableRecord Space(Database db, Transaction tr, JsonObject p) =>
        (BlockTableRecord)tr.GetObject(AcadCommands.SpaceId(db, tr, p.Str("space")), OpenMode.ForWrite);

    private static void Append(Database db, Transaction tr, BlockTableRecord space, Entity entity, JsonObject spec)
    {
        if (spec.Str("layer") is { Length: > 0 } layer) entity.LayerId = AcadCommands.RequireLayer(db, tr, layer);
        space.AppendEntity(entity);
        tr.AddNewlyCreatedDBObject(entity, true);
    }

    private static List<JsonObject> Specs(JsonObject p, string name)
    {
        var specs = p.ReqArray(name).Select((n, i) => Params.Obj(n, $"{name}[{i}]")).ToList();
        return specs.Count > 0 ? specs : throw new BridgeException($"'{name}' is empty.");
    }

    private static double? Positive(JsonObject p, string name) =>
        p.Double(name) is double v ? v > 0 ? v : throw new BridgeException($"{name} must be positive.") : null;

    private static string Join(IEnumerable<string> items) => string.Join(", ", items.DefaultIfEmpty("none"));

    private static JsonArray Strings(IEnumerable<string> items) => new(items.Select(s => (JsonNode?)s).ToArray());
}
