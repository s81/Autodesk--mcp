using System;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace AutodeskMcp.AutoCAD;

/// <summary>
/// The annotation scale a new annotative object gets: the current one in model space, 1:1 in a paper layout. Creating
/// an object attaches whatever scale is current, so for a paper layout 1:1 is made current until disposal.
/// </summary>
internal sealed class AnnotationScope : IDisposable
{
    private const string AutoScale = "ANNOAUTOSCALE";

    private readonly Database _db;
    private readonly AnnotationScale? _previous;
    private readonly short? _autoScale;

    public AnnotationScope(Database db, BlockTableRecord space)
    {
        _db = db;
        var current = db.Cannoscale;
        Scale = current;

        bool paper = space.IsLayout && space.ObjectId != SymbolUtilityServices.GetBlockModelSpaceId(db);
        if (!paper) return;
        var full = db.ObjectContextManager.GetContextCollection("ACDB_ANNOTATIONSCALES")
            .Cast<ObjectContext>().OfType<AnnotationScale>()
            .FirstOrDefault(s => Math.Abs(s.Scale - 1) < 1e-9);
        if (full is null) return;

        // While ANNOAUTOSCALE is on, changing the current scale adds it to the annotative objects already drawn.
        short auto = Convert.ToInt16(AcApp.GetSystemVariable(AutoScale));
        if (auto > 0)
        {
            AcApp.SetSystemVariable(AutoScale, (short)-auto);
            _autoScale = auto;
        }
        _previous = current;
        db.Cannoscale = Scale = full;
    }

    public AnnotationScale Scale { get; }

    public void Attach(DBObject target)
    {
        if (!target.HasContext(Scale)) target.AddContext(Scale);
    }

    public void Dispose()
    {
        if (_previous is not null) _db.Cannoscale = _previous;
        if (_autoScale is short auto) AcApp.SetSystemVariable(AutoScale, auto);
    }

    // The two cases below turn the flag on for an object already in the drawing. AutoCAD then treats its sizes as
    // model sizes and divides them by the scale, so the intended paper sizes are written back afterwards.

    /// <summary>A dimension does not become annotative from its style when created through the API.</summary>
    public static void FollowDimensionStyle(Database db, Transaction tr, BlockTableRecord space, Dimension dimension)
    {
        var style = (DimStyleTableRecord)tr.GetObject(dimension.DimensionStyle, OpenMode.ForRead);
        if (style.Annotative != AnnotativeStates.True) return;

        using var scope = new AnnotationScope(db, space);
        using var sizes = dimension.GetDimstyleData();
        dimension.Annotative = AnnotativeStates.True;
        scope.Attach(dimension);
        dimension.SetDimstyleData(sizes);
    }

    /// <summary>The same for text and mtext whose text style is annotative; other entities are left alone.</summary>
    public static void FollowTextStyle(Database db, Transaction tr, BlockTableRecord space, Entity entity,
        double? height, double? width)
    {
        var styleId = entity switch { DBText t => t.TextStyleId, MText m => m.TextStyleId, _ => ObjectId.Null };
        if (styleId.IsNull) return;
        var style = (TextStyleTableRecord)tr.GetObject(styleId, OpenMode.ForRead);
        if (style.Annotative != AnnotativeStates.True) return;

        double paperHeight = height ?? (style.TextSize > 0 ? style.TextSize : db.Textsize);
        using var scope = new AnnotationScope(db, space);
        entity.Annotative = AnnotativeStates.True;
        scope.Attach(entity);
        double factor = scope.Scale.Scale;
        if (entity is DBText text) text.Height = paperHeight / factor;
        else if (entity is MText multiline)
        {
            multiline.TextHeight = paperHeight / factor;
            if (width is double w && w > 0) multiline.Width = w / factor;
        }
    }
}
