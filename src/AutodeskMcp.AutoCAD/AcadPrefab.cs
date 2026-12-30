using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using AutodeskMcp.Bridge.Prefab;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace AutodeskMcp.AutoCAD;

/// <summary>
/// The open drawing for the prefab commands. It only reads and writes objects and converts units; every decision is
/// made in <see cref="PrefabCommands"/>, which is tested without AutoCAD.
/// </summary>
internal sealed class AcadPrefab : IPrefabDrawing
{
    private const string PanelBlock = "MP_PANEL_";

    private readonly Database _db;
    private readonly Transaction _tr;
    private readonly List<string> _warnings = new();

    public AcadPrefab(Database db, Transaction tr, JsonObject p)
    {
        _db = db;
        _tr = tr;
        MmPerUnit = DrawingUnits.MmPerUnit(db.Insunits.ToString(), p.Str("drawingUnits"));
    }

    public double MmPerUnit { get; }
    public IReadOnlyList<string> Warnings => _warnings;

    private Pt Mm(Point3d p) => new(p.X * MmPerUnit, p.Y * MmPerUnit);

    private IEnumerable<Entity> ModelSpace()
    {
        var space = (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead);
        foreach (ObjectId id in space)
            if (_tr.GetObject(id, OpenMode.ForRead) is Entity e) yield return e;
    }

    public IReadOnlyList<Pt> Outline(string handle)
    {
        if (_tr.GetObject(AcadCommands.ParseHandle(_db, handle), OpenMode.ForRead) is not Polyline outline)
            throw new BridgeException($"{handle} is not a polyline. Pass the closed polyline along the outer face of the walls.");
        int n = outline.NumberOfVertices;
        if (!outline.Closed && (n < 2 || Mm(outline.GetPoint3dAt(0)) is var first && (first - Mm(outline.GetPoint3dAt(n - 1))).Length > 1))
            throw new BridgeException($"Polyline {handle} is not closed.");
        for (int i = 0; i < n; i++)
            if (outline.GetBulgeAt(i) != 0) throw new BridgeException($"Polyline {handle} has arcs; only straight walls are supported.");
        return Enumerable.Range(0, n).Select(i => Mm(outline.GetPoint3dAt(i))).ToList();
    }

    public IReadOnlyList<Segment> Lines(string layer)
    {
        var layerId = AcadCommands.RequireLayer(_db, _tr, layer);
        var result = new List<Segment>();
        foreach (var entity in ModelSpace().Where(e => e.LayerId == layerId))
        {
            if (entity is Line line) result.Add(new Segment(Mm(line.StartPoint), Mm(line.EndPoint)));
            else if (entity is Polyline polyline)
            {
                int n = polyline.NumberOfVertices;
                for (int i = 0; i < (polyline.Closed ? n : n - 1); i++)
                    if (polyline.GetBulgeAt(i) == 0)
                        result.Add(new Segment(Mm(polyline.GetPoint3dAt(i)), Mm(polyline.GetPoint3dAt((i + 1) % n))));
            }
        }
        return result;
    }

    public IReadOnlyList<BlockItem> Blocks()
    {
        var result = new List<BlockItem>();
        var layers = new Dictionary<ObjectId, bool>();
        foreach (var entity in ModelSpace())
        {
            if (entity is not BlockReference reference || entity is Table) continue;
            string name = AcadJson.EffectiveName(reference, _tr);
            if (IsPanel(name)) continue;
            if (((BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)).IsFromExternalReference)
            {
                Note($"External reference '{name}' was not searched; its contents are not counted.");
                continue;
            }
            if (reference is MInsertBlock) Note($"Block array '{name}' ({reference.Handle}) was counted as one block.");
            if (!layers.TryGetValue(reference.LayerId, out bool hidden))
            {
                var layer = (LayerTableRecord)_tr.GetObject(reference.LayerId, OpenMode.ForRead);
                layers[reference.LayerId] = hidden = layer.IsOff || layer.IsFrozen;
            }
            result.Add(new BlockItem(name, reference.Layer, reference.Handle.ToString(), ExtentsOf(reference), hidden || !reference.Visible));
        }
        return result;
    }

    private Box ExtentsOf(BlockReference reference)
    {
        Point3d min, max;
        try { (min, max) = (reference.GeometricExtents.MinPoint, reference.GeometricExtents.MaxPoint); }
        // A block without visible lines has no extents.
        catch (Autodesk.AutoCAD.Runtime.Exception) { min = max = reference.Position; }
        return new Box(min.X * MmPerUnit, min.Y * MmPerUnit, max.X * MmPerUnit, max.Y * MmPerUnit);
    }

    private void Note(string warning)
    {
        if (!_warnings.Contains(warning)) _warnings.Add(warning);
    }

    // ---------------------------------------------------------------- panels

    private static bool IsPanel(string blockName) => blockName.StartsWith(PanelBlock, StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<PanelRecord> Panels()
    {
        var result = new List<PanelRecord>();
        foreach (var entity in ModelSpace())
        {
            if (entity is not BlockReference reference || entity is Table || !IsPanel(AcadJson.EffectiveName(reference, _tr))) continue;
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in reference.AttributeCollection)
                if (_tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute) values[attribute.Tag] = attribute.TextString;
            result.Add(PanelRecord.Parse(reference.Handle.ToString(), values));
        }
        return result;
    }

    public string AddPanel(PanelRecord panel, Pt centre, double angle, string layer)
    {
        var definition = (BlockTableRecord)_tr.GetObject(Definition(panel), OpenMode.ForRead);
        var space = (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForWrite);
        var reference = new BlockReference(new Point3d(centre.X / MmPerUnit, centre.Y / MmPerUnit, 0), definition.ObjectId)
        {
            Rotation = AcadCommands.Rad(angle),
        };
        reference.SetDatabaseDefaults(_db);
        reference.LayerId = Layer(layer);
        space.AppendEntity(reference);
        _tr.AddNewlyCreatedDBObject(reference, true);

        var values = panel.ToAttributes();
        foreach (ObjectId id in definition)
        {
            if (_tr.GetObject(id, OpenMode.ForRead) is not AttributeDefinition attributeDefinition) continue;
            var attribute = new AttributeReference();
            attribute.SetAttributeFromBlock(attributeDefinition, reference.BlockTransform);
            reference.AttributeCollection.AppendAttribute(attribute);
            _tr.AddNewlyCreatedDBObject(attribute, true);
            if (values.TryGetValue(attributeDefinition.Tag, out string? value)) AcadAnnotation.SetText(_db, attribute, value);
        }
        return reference.Handle.ToString();
    }

    public void Erase(string handle)
    {
        var entity = (Entity)_tr.GetObject(AcadCommands.ParseHandle(_db, handle), OpenMode.ForRead);
        AcadAnnotation.RequireUnlocked(_tr, entity);
        entity.UpgradeOpen();
        entity.Erase();
    }

    public void SetMark(string handle, string mark)
    {
        var reference = (BlockReference)_tr.GetObject(AcadCommands.ParseHandle(_db, handle), OpenMode.ForRead);
        AcadAnnotation.RequireUnlocked(_tr, reference);
        foreach (ObjectId id in reference.AttributeCollection)
        {
            if (_tr.GetObject(id, OpenMode.ForRead) is not AttributeReference attribute || !attribute.Tag.Equals("MP_MARK", StringComparison.OrdinalIgnoreCase)) continue;
            AcadAnnotation.RequireUnlocked(_tr, attribute);
            attribute.UpgradeOpen();
            AcadAnnotation.SetText(_db, attribute, mark);
            reference.UpgradeOpen();
            reference.RecordGraphicsModified(true);
            return;
        }
        throw new BridgeException($"Panel {handle} has no MP_MARK attribute. Nothing was changed.");
    }

    private ObjectId Layer(string name)
    {
        var table = (LayerTable)_tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
        if (table.Has(name))
        {
            if (((LayerTableRecord)_tr.GetObject(table[name], OpenMode.ForRead)).IsLocked)
                throw new BridgeException($"Layer '{name}' is locked. Unlock it with autocad_create_layer, then retry. Nothing was changed.");
            return table[name];
        }
        try { SymbolUtilityServices.ValidateSymbolName(name, false); }
        catch (Exception) { throw new BridgeException($"'{name}' in the factory rules is not a valid layer name."); }
        table.UpgradeOpen();
        var layer = new LayerTableRecord { Name = name };
        var id = table.Add(layer);
        _tr.AddNewlyCreatedDBObject(layer, true);
        return id;
    }

    /// <summary>One definition per panel size: a rectangle around the insertion point, with the mark shown and the rest of the data hidden.</summary>
    private ObjectId Definition(PanelRecord panel)
    {
        string name = PanelBlock + string.Format(CultureInfo.InvariantCulture, "{0:0.#}x{1:0.#}", panel.Width, panel.Thickness);
        var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
        if (table.Has(name))
        {
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(table[name], OpenMode.ForRead))
                if (_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition { Constant: false } a) tags.Add(a.Tag);
            var missing = PanelRecord.Tags.Where(t => !tags.Contains(t)).ToList();
            if (missing.Count > 0)
                throw new BridgeException($"Block '{name}' in this drawing lacks the attributes {string.Join(", ", missing)}. Rename or purge it. Nothing was changed.");
            return table[name];
        }

        double halfWidth = panel.Width / 2 / MmPerUnit, halfDepth = panel.Thickness / 2 / MmPerUnit;
        table.UpgradeOpen();
        var definition = new BlockTableRecord { Name = name, Origin = Point3d.Origin };
        var result = table.Add(definition);
        _tr.AddNewlyCreatedDBObject(definition, true);

        void Add(Entity entity)
        {
            // Layer 0 takes the layer of each inserted panel.
            entity.LayerId = _db.LayerZero;
            definition.AppendEntity(entity);
            _tr.AddNewlyCreatedDBObject(entity, true);
        }

        var outline = new Polyline();
        outline.SetDatabaseDefaults(_db);
        outline.AddVertexAt(0, new Point2d(-halfWidth, -halfDepth), 0, 0, 0);
        outline.AddVertexAt(1, new Point2d(halfWidth, -halfDepth), 0, 0, 0);
        outline.AddVertexAt(2, new Point2d(halfWidth, halfDepth), 0, 0, 0);
        outline.AddVertexAt(3, new Point2d(-halfWidth, halfDepth), 0, 0, 0);
        outline.Closed = true;
        Add(outline);

        foreach (string tag in PanelRecord.Tags)
        {
            var attribute = new AttributeDefinition();
            attribute.SetDatabaseDefaults(_db);
            attribute.Tag = tag;
            attribute.Prompt = tag;
            attribute.TextString = "";
            attribute.Height = halfDepth * 1.4;
            attribute.Invisible = tag != "MP_MARK";
            attribute.Position = Point3d.Origin;
            attribute.Justify = AttachmentPoint.MiddleCenter;
            attribute.AlignmentPoint = Point3d.Origin;
            Add(attribute);
            attribute.AdjustAlignment(_db);
        }
        return result;
    }
}
