using System;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AutodeskMcp.Revit;

/// <summary>
/// Saving and synchronising change files outside Revit's Undo list, so a person at the machine confirms each one
/// in a Revit dialog (unless <c>confirmSaveAndSync</c> is false in config.json). The model cannot answer the dialog.
/// </summary>
internal static class RevitSave
{
    public static JsonNode Save(Document doc, BridgeConfig config, JsonObject p)
    {
        if (doc.IsModifiable) throw new BridgeException("The document has an open transaction; finish the active edit in Revit first.");
        if (doc.IsLinked) throw new BridgeException("The active document is a link.");
        if (string.IsNullOrEmpty(doc.PathName))
            throw new BridgeException("This document has no file yet (it was never saved, or it is a cloud model). Save it once in Revit; this tool only saves in place.");
        if (doc.IsReadOnlyFile)
            throw new BridgeException("The file is read-only, so it cannot be saved in place.");

        Confirm(config, "Save the document",
            $"An AI assistant asks to save \"{doc.Title}\" in place:\n{doc.PathName}\n\nThis overwrites the file on disk and cannot be undone with Ctrl+Z." +
            (doc.IsWorkshared ? "\n\nThe model is workshared: this saves your local file only; nothing is sent to the central model." : ""));

        doc.Save();
        var result = new JsonObject
        {
            ["saved"] = true,
            ["title"] = doc.Title,
            ["path"] = doc.PathName,
            ["isWorkshared"] = doc.IsWorkshared,
        };
        try { result["fileSizeBytes"] = new System.IO.FileInfo(doc.PathName).Length; } catch { /* a cloud or unavailable path has no size */ }
        return result;
    }

    public static JsonNode Sync(Document doc, BridgeConfig config, JsonObject p)
    {
        if (doc.IsModifiable) throw new BridgeException("The document has an open transaction; finish the active edit in Revit first.");
        if (doc.IsLinked) throw new BridgeException("The active document is a link.");
        if (!doc.IsWorkshared) throw new BridgeException("The document is not workshared, so there is no central model to synchronise with. Use revit_save_document.");
        if (doc.IsDetached) throw new BridgeException("The document is detached from its central model, so it cannot be synchronised.");

        string comment = p.Str("comment") ?? "";
        bool relinquishAll = p.Bool("relinquishAll", false);
        bool compact = p.Bool("compact", false);
        string central = "the central model";
        try { central = ModelPathUtils.ConvertModelPathToUserVisiblePath(doc.GetWorksharingCentralModelPath()); } catch { }

        Confirm(config, "Synchronise with central",
            $"An AI assistant asks to synchronise \"{doc.Title}\" with:\n{central}\n\n" +
            $"Comment: {(comment.Length == 0 ? "(none)" : comment)}\n" +
            $"Relinquish everything you have borrowed or own: {(relinquishAll ? "yes" : "no")}\n" +
            $"Compact the central file: {(compact ? "yes" : "no")}\n\n" +
            "Other users will see your changes, and this cannot be undone with Ctrl+Z.");

        var options = new SynchronizeWithCentralOptions { Comment = comment, Compact = compact, SaveLocalAfter = true };
        options.SetRelinquishOptions(new RelinquishOptions(relinquishAll));
        doc.SynchronizeWithCentral(new TransactWithCentralOptions(), options);

        return new JsonObject
        {
            ["synchronized"] = true,
            ["title"] = doc.Title,
            ["central"] = central,
            ["comment"] = comment,
            ["relinquishedAll"] = relinquishAll,
            ["compacted"] = compact,
        };
    }

    private static void Confirm(BridgeConfig config, string title, string text)
    {
        if (!config.ConfirmSaveAndSync) return;
        var dialog = new TaskDialog(title)
        {
            MainInstruction = title + "?",
            MainContent = text,
            CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
            DefaultButton = TaskDialogResult.No,
            TitleAutoPrefix = false,
            FooterText = "Autodesk MCP Bridge. Set \"confirmSaveAndSync\": false in config.json to stop asking.",
        };
        if (dialog.Show() != TaskDialogResult.Yes)
            throw new BridgeException("You declined in Revit, so nothing was done.");
    }
}
