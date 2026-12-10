using System;
using System.IO;

namespace AutodeskMcp.Bridge;

/// <summary>
/// Per-user policy read by the host add-in at startup from %LOCALAPPDATA%\AutodeskMcp\config.json.
/// The add-in enforces it, so an MCP client cannot bypass it.
/// </summary>
public sealed class BridgeConfig
{
    /// <summary>When false the add-in does not open the pipe at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>When false every tool that changes the model/drawing is rejected.</summary>
    public bool AllowModifications { get; set; } = true;

    /// <summary>When false the execute_csharp tools and autocad_send_command are rejected.</summary>
    public bool AllowCodeExecution { get; set; } = true;

    /// <summary>
    /// When true (the default) Revit shows a Yes/No dialog before revit_save_document and revit_sync_with_central
    /// act, and only a person at the machine can answer it.
    /// </summary>
    public bool ConfirmSaveAndSync { get; set; } = true;

    /// <summary>How long a request may wait for the host's main thread before it is cancelled (it then never runs).</summary>
    public int MainThreadTimeoutSeconds { get; set; } = 120;

    /// <summary>The only folder export tools write to. Empty: "AutodeskMcp Exports" under Documents.</summary>
    public string? ExportFolder { get; set; }

    /// <summary>
    /// The only folders Revit families may be loaded from, separated by ';'. Empty: "AutodeskMcp Families" under
    /// Documents plus Revit's own library paths.
    /// </summary>
    public string? FamilyFolders { get; set; }

    public static string FilePath => Path.Combine(InstanceRegistry.RootDirectory, "config.json");

    public static BridgeConfig Load(Action<string>? log = null)
    {
        try
        {
            if (!File.Exists(FilePath)) return new BridgeConfig();
            if (BridgeJson.Deserialize<BridgeConfig>(File.ReadAllText(FilePath)) is { } config) return config;
            log?.Invoke($"{FilePath} holds no settings; changes and scripts are off.");
        }
        catch (Exception ex)
        {
            log?.Invoke($"Could not read {FilePath}; changes and scripts are off. {ex.Message}");
        }
        // A policy that cannot be read must not allow changes or scripts.
        return new BridgeConfig { AllowModifications = false, AllowCodeExecution = false };
    }
}
