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

/// <summary>PDF, DWG, IFC and schedule exports. None of them changes the model.</summary>
internal static class RevitExports
{
    public static JsonNode Pdf(Document doc, BridgeConfig config, JsonObject p)
    {
        var views = Views(doc, p);
        bool combine = p.Bool("combine", true);
        string name = ExportFiles.BaseName(p.Str("fileName"), DefaultName(doc, views), "pdf");
        RequireNoTransaction(doc);

        return ExportFiles.Write(config, name, folder =>
        {
            using var options = new PDFExportOptions { Combine = combine };
            if (combine) options.FileName = name;
            if (!doc.Export(folder, views.Select(v => v.Id).ToList(), options))
                throw new BridgeException("Revit could not export these views to PDF.");
        });
    }

    public static JsonNode Dwg(Document doc, BridgeConfig config, JsonObject p)
    {
        var views = Views(doc, p);
        string name = ExportFiles.BaseName(p.Str("fileName"), DefaultName(doc, views), "dwg");
        string setupName = p.Str("setupName")?.Trim() ?? "";
        ACADVersion? version = null;
        if (p.Str("version") is { Length: > 0 } v) version = ParseEnum<ACADVersion>(v, "DWG version");
        RequireNoTransaction(doc);

        using var options = setupName.Length == 0
            ? new DWGExportOptions { MergedViews = true }
            : DWGExportOptions.GetPredefinedOptions(doc, setupName) ?? throw new BridgeException(
                $"No DWG export setup named '{setupName}'. Saved setups: {SetupNames(doc)}");
        if (version is ACADVersion chosen) options.FileVersion = chosen;
        if (p["mergeViews"] is not null) options.MergedViews = p.Bool("mergeViews", true);

        return ExportFiles.Write(config, name, folder =>
        {
            if (!doc.Export(folder, name, views.Select(x => x.Id).ToList(), options))
                throw new BridgeException("Revit could not export these views to DWG.");
        });
    }

    public static JsonNode Ifc(Document doc, BridgeConfig config, JsonObject p)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("IFC export needs a project document.");
        string name = ExportFiles.BaseName(p.Str("fileName"), doc.Title, "ifc");

        using var options = new IFCExportOptions { ExportBaseQuantities = p.Bool("baseQuantities", false) };
        if (p.Str("version") is { Length: > 0 } v) options.FileVersion = ParseEnum<IFCVersion>(v, "IFC version");
        if (p.Long("viewId") is long viewId) options.FilterViewId = FindView(doc, viewId).Id;

        return ExportFiles.Write(config, name, folder =>
            RevitTransactions.RunAndRollBack(doc, "MCP: Export IFC", () =>
            {
                if (!doc.Export(folder, name + ".ifc", options))
                    throw new BridgeException("Revit could not export the project to IFC.");
            }));
    }

    /// <summary>
    /// Navisworks cache (.nwc). Needs Autodesk's "Navisworks NWC Export Utility" for this Revit year, which is a
    /// separate download; without it Revit refuses, and the message says so.
    /// </summary>
    public static JsonNode Nwc(Document doc, BridgeConfig config, JsonObject p)
    {
        if (doc.IsFamilyDocument) throw new BridgeException("NWC export needs a project document.");
        RequireNoTransaction(doc);
        string name = ExportFiles.BaseName(p.Str("fileName"), doc.Title, "nwc");

        var options = new NavisworksExportOptions { ExportScope = NavisworksExportScope.Model };
        if (p.Long("viewId") is long viewId)
        {
            var view = FindView(doc, viewId);
            if (view is not View3D) throw new BridgeException($"'{view.Name}' is not a 3D view; NWC export of a view needs a 3D view.");
            options.ExportScope = NavisworksExportScope.View;
            options.ViewId = view.Id;
        }
        options.ExportLinks = p.Bool("exportLinks", false);
        if (p.Str("coordinates") is { Length: > 0 } c)
            options.Coordinates = ParseEnum<NavisworksCoordinates>(c, "coordinates (Shared or Internal)");
        if (p.Bool("divideFileIntoLevels", false)) options.DivideFileIntoLevels = true;

        return ExportFiles.Write(config, name, folder =>
        {
            try
            {
                doc.Export(folder, name + ".nwc", options);
            }
            catch (Exception ex) when (ex is not BridgeException)
            {
                throw new BridgeException("Revit could not export the NWC file. Navisworks export needs Autodesk's \"Navisworks NWC Export Utility\" for this Revit year " +
                                          "(a separate download from Autodesk), and the model must have a 3D view that is not empty. Revit said: " + ex.Message);
            }
        });
    }

    public static JsonNode Schedule(Document doc, BridgeConfig config, JsonObject p)
    {
        var schedule = RevitCommands.FindSchedule(doc, p);
        string format = (p.Str("format") is { Length: > 0 } f ? f : "csv").Trim().ToLowerInvariant();
        if (format is not ("csv" or "xlsx")) throw new BridgeException($"Unsupported format '{format}'. Use csv or xlsx.");
        string name = ExportFiles.BaseName(p.Str("fileName"), schedule.Name, format);

        // Title rows, column headings, then every data row. The blank row Revit puts under the headings is left out.
        var rows = RevitCommands.ReadSection(schedule, SectionType.Header, int.MaxValue);
        var (headings, firstData, _) = RevitCommands.BodyLayout(schedule);
        rows.AddRange(RevitCommands.ReadSection(schedule, SectionType.Body, headings));
        int headerRows = rows.Count;
        rows.AddRange(RevitCommands.ReadSection(schedule, SectionType.Body, int.MaxValue, firstData));

        var result = ExportFiles.Write(config, name, folder =>
        {
            string path = Path.Combine(folder, name + "." + format);
            if (format == "xlsx") TableWriter.WriteXlsx(path, schedule.Name, rows);
            else TableWriter.WriteCsv(path, rows);
        });
        result["schedule"] = schedule.Name;
        result["headerRows"] = headerRows;
        result["bodyRows"] = rows.Count - headerRows;
        return result;
    }

    private static View FindView(Document doc, long id)
    {
        var view = doc.GetElement(RevitCompat.ToElementId(id)) as View
                   ?? throw new BridgeException($"Element {id} is not a view or sheet.");
        if (view.IsTemplate) throw new BridgeException($"'{view.Name}' is a view template and cannot be exported.");
        return view;
    }

    private static List<View> Views(Document doc, JsonObject p)
    {
        var views = p.ReqLongs("viewIds").Select(id => FindView(doc, id)).ToList();
        if (views.Count == 0) throw new BridgeException("viewIds is empty.");
        var unprintable = views.Where(v => !v.CanBePrinted).Select(v => v.Name).ToList();
        if (unprintable.Count > 0)
            throw new BridgeException($"These views cannot be printed or exported: {string.Join(", ", unprintable)}");
        return views;
    }

    private static string DefaultName(Document doc, List<View> views) =>
        views.Count == 1 ? $"{doc.Title} - {views[0].Name}" : doc.Title;

    private static void RequireNoTransaction(Document doc)
    {
        if (doc.IsModifiable) throw new BridgeException("The document has an open transaction; finish the active edit in Revit first.");
    }

    private static string SetupNames(Document doc)
    {
        var names = new FilteredElementCollector(doc).OfClass(typeof(ExportDWGSettings)).Select(e => e.Name).ToList();
        return names.Count == 0 ? "(none)" : string.Join(", ", names);
    }

    // Parsed by name at run time: the available members differ between Revit years.
    private static T ParseEnum<T>(string value, string what) where T : struct, Enum =>
        Enum.TryParse(value.Trim(), true, out T parsed) && Enum.IsDefined(typeof(T), parsed)
            ? parsed
            : throw new BridgeException($"Unknown {what} '{value}'. Valid: {string.Join(", ", Enum.GetNames(typeof(T)))}");
}
