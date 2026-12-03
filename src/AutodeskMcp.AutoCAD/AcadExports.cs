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
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcPlotType = Autodesk.AutoCAD.DatabaseServices.PlotType;

namespace AutodeskMcp.AutoCAD;

/// <summary>PDF plot and DWG copy of the active drawing. Neither saves or edits the drawing.</summary>
internal static class AcadExports
{
    private const string PdfDevice = "DWG To PDF.pc3";
    private const string FallbackMedia = "ISO_full_bleed_A3_(420.00_x_297.00_MM)";

    public static JsonNode Dwg(Document doc, BridgeConfig config, JsonObject p)
    {
        var version = ParseVersion(p.Str("version"));
        string name = ExportFiles.BaseName(p.Str("fileName"), DrawingName(doc), "dwg");
        AcadCommands.RequireQuiescent(doc);

        return ExportFiles.Write(config, name, folder =>
        {
            using (doc.LockDocument())
            // Saving a clone leaves the open drawing's file name and modified state alone.
            using (var copy = doc.Database.Wblock())
                copy.SaveAs(Path.Combine(folder, name + ".dwg"), version);
        });
    }

    private static DwgVersion ParseVersion(string? value)
    {
        string wanted = value?.Trim().ToUpperInvariant().TrimStart('R') ?? "";
        if (wanted.Length == 0) return DwgVersion.Current;
        string member = wanted switch
        {
            "2000" => "AC1015",
            "2004" => "AC1800",
            "2007" => "AC1021",
            "2010" => "AC1024",
            "2013" => "AC1027",
            "2018" => "AC1032",
            _ => "",
        };
        return Enum.TryParse(member, out DwgVersion parsed)
            ? parsed
            : throw new BridgeException($"Unsupported DWG version '{value}'. Use 2000, 2004, 2007, 2010, 2013 or 2018.");
    }

    public static JsonNode Pdf(Document doc, BridgeConfig config, JsonObject p)
    {
        string name = ExportFiles.BaseName(p.Str("fileName"), DrawingName(doc), "pdf");
        string paperSize = p.Str("paperSize")?.Trim() ?? "";
        var requested = p.Strings("layouts");
        AcadCommands.RequireQuiescent(doc);
        if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
            throw new BridgeException("AutoCAD is already plotting. Wait for it to finish, then retry.");

        var pages = new JsonArray();
        var result = ExportFiles.Write(config, name, folder =>
        {
            using (doc.LockDocument())
            {
                var manager = LayoutManager.Current;
                string original = manager.CurrentLayout;
                object background = AcApp.GetSystemVariable("BACKGROUNDPLOT");
                try
                {
                    // A background plot would return before the file exists.
                    AcApp.SetSystemVariable("BACKGROUNDPLOT", (short)0);
                    var layouts = requested.Count > 0 ? requested : new List<string> { original };
                    Plot(doc, layouts, paperSize, Path.Combine(folder, name + ".pdf"), pages);
                }
                finally
                {
                    AcApp.SetSystemVariable("BACKGROUNDPLOT", background);
                    if (manager.CurrentLayout != original) manager.CurrentLayout = original;
                }
            }
        });
        result["pages"] = pages;
        return result;
    }

    private static void Plot(Document doc, List<string> layouts, string paperSize, string path, JsonArray pages)
    {
        var db = doc.Database;
        var manager = LayoutManager.Current;
        // Fail on a bad name or combination before any plotting starts.
        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
        {
            var dictionary = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            var missing = layouts.Where(n => !dictionary.Contains(n)).ToList();
            if (missing.Count > 0) throw new BridgeException($"Unknown layout(s): {string.Join(", ", missing)}");
            var model = layouts.Select(n => ((Layout)tr.GetObject(dictionary.GetAt(n), OpenMode.ForRead)).ModelType).ToList();
            // One plot document cannot hold both: the second kind fails with eInvalidPlotInfo.
            if (model.Contains(true) && model.Contains(false))
                throw new BridgeException(
                    "'Model' cannot be combined with paper layouts in one PDF. Export 'Model' and the paper layouts separately.");
        }

        using var engine = PlotFactory.CreatePublishEngine();
        bool plotting = false, inDocument = false, inPage = false;
        try
        {
            engine.BeginPlot(null, null);
            plotting = true;
            for (int i = 0; i < layouts.Count; i++)
            {
                manager.CurrentLayout = layouts[i]; // plotting a layout that is not current fails
                using var tr = db.TransactionManager.StartTransaction();
                var layout = (Layout)tr.GetObject(manager.GetLayoutId(layouts[i]), OpenMode.ForRead);

                // A copy of the page setup: the drawing's own setup is not touched.
                using var settings = new PlotSettings(layout.ModelType);
                settings.CopyFrom(layout);
                string media = Configure(settings, layout, paperSize);

                using var info = new PlotInfo { Layout = layout.ObjectId, OverrideSettings = settings };
                using var validator = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                validator.Validate(info);

                if (i == 0)
                {
                    engine.BeginDocument(info, doc.Name, null, 1, true, path);
                    inDocument = true;
                }
                using (var page = new PlotPageInfo())
                    engine.BeginPage(page, info, i == layouts.Count - 1, null);
                inPage = true;
                engine.BeginGenerateGraphics(null);
                engine.EndGenerateGraphics(null);
                engine.EndPage(null);
                inPage = false;
                tr.Commit();
                pages.Add(new JsonObject { ["layout"] = layouts[i], ["paperSize"] = media });
            }
            engine.EndDocument(null);
            inDocument = false;
            engine.EndPlot(null);
            plotting = false;
        }
        finally
        {
            // A plot left open after a failure can crash AutoCAD on the next one.
            if (inPage) TryEnd(() => engine.EndPage(null));
            if (inDocument) TryEnd(() => engine.EndDocument(null));
            if (plotting) TryEnd(() => engine.EndPlot(null));
        }
    }

    private static void TryEnd(Action end)
    {
        // Cleanup runs while another error is on its way out; that one is the one to report.
        try { end(); }
        catch (Exception ex) { System.Diagnostics.Trace.WriteLine($"Plot cleanup failed: {ex.Message}"); }
    }

    private static string Configure(PlotSettings settings, Layout layout, string paperSize)
    {
        var validator = PlotSettingsValidator.Current;
        string own = layout.CanonicalMediaName;
        validator.SetPlotConfigurationName(settings, PdfDevice, null);
        validator.RefreshLists(settings);
        var available = validator.GetCanonicalMediaNameList(settings).Cast<string>().ToList();

        bool requested = paperSize.Length > 0;
        if (requested && !available.Contains(paperSize))
            throw new BridgeException($"{PdfDevice} has no paper size '{paperSize}'. Available: {string.Join(", ", available)}");
        bool keepsOwnPaper = !requested && available.Contains(own);
        string media = requested ? paperSize : keepsOwnPaper ? own : FallbackMedia;
        validator.SetCanonicalMediaName(settings, media);

        // A paper layout on its own paper plots as set up. Anything else is fitted to the page.
        if (layout.ModelType || !keepsOwnPaper)
        {
            validator.SetPlotType(settings, AcPlotType.Extents);
            validator.SetUseStandardScale(settings, true);
            validator.SetStdScaleType(settings, StdScaleType.ScaleToFit);
            validator.SetPlotCentered(settings, true);
        }
        else
        {
            validator.SetPlotType(settings, AcPlotType.Layout);
        }
        return media;
    }

    private static string DrawingName(Document doc) => Path.GetFileNameWithoutExtension(doc.Name);
}
