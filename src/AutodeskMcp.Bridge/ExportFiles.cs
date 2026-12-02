using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif

namespace AutodeskMcp.Bridge;

/// <summary>
/// Where export tools may write. The caller supplies only a file name (no path), every file lands in
/// <see cref="BridgeConfig.ExportFolder"/>, and nothing that already exists is ever overwritten.
/// </summary>
public static class ExportFiles
{
    private const int MaxNameLength = 120;
    private static readonly char[] Forbidden = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AutodeskMcp Exports");

    public static string ResolveFolder(BridgeConfig config)
    {
        string configured = config.ExportFolder?.Trim() ?? "";
        if (configured.Length == 0) return DefaultFolder;
        configured = Environment.ExpandEnvironmentVariables(configured);
        if (!IsFullPath(configured))
            throw new BridgeException($"exportFolder in {BridgeConfig.FilePath} must be a full path, not '{configured}'.");
        return configured;
    }

    // Path.IsPathRooted also accepts "\folder" and "C:folder", which depend on the host's current directory.
    internal static bool IsFullPath(string path)
    {
        if (Path.DirectorySeparatorChar == '/') return path.StartsWith("/", StringComparison.Ordinal);
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
        return path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
    }

    /// <summary>
    /// The base name (no extension) for an export. A name the caller asked for is rejected if it is a path or
    /// not a valid file name; the fallback (a document or view title) is cleaned up instead.
    /// </summary>
    public static string BaseName(string? requested, string fallback, string extension)
    {
        string wanted = requested?.Trim() ?? "";
        if (wanted.Length > 0)
        {
            string name = StripExtension(wanted, extension);
            if (name.Length == 0 || name != Clean(name))
                throw new BridgeException(
                    $"'{requested}' is not a valid file name. Pass a plain name without folders or any of {string.Join(" ", Forbidden)}.");
            return name;
        }

        string cleaned = Clean(StripExtension(fallback, extension));
        return cleaned.Length > 0 ? cleaned : "export";
    }

    private static string StripExtension(string name, string extension) =>
        name.EndsWith("." + extension, StringComparison.OrdinalIgnoreCase)
            ? name.Substring(0, name.Length - extension.Length - 1)
            : name;

    private static string Clean(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name) sb.Append(c < 32 || Array.IndexOf(Forbidden, c) >= 0 ? '_' : c);
        string s = sb.ToString();
        if (s.Length > MaxNameLength) s = s.Substring(0, MaxNameLength);
        s = s.Trim().TrimStart('.').TrimEnd('.', ' ');
        return IsReserved(s) ? "_" + s : s;
    }

    /// <summary>Windows device names, which cannot be used as file names even with an extension.</summary>
    private static bool IsReserved(string name)
    {
        string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL") return true;
        return stem.Length == 4 && char.IsDigit(stem[3]) &&
               (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal));
    }

    /// <summary>
    /// Runs <paramref name="export"/> into an empty staging folder, then publishes what it wrote: a single file
    /// goes straight into the export folder; several files go into a new sub-folder named after the export, so
    /// that references between them (e.g. DWG xrefs) keep working. Taken names get " (2)", " (3)", ...
    /// </summary>
    /// <returns>{ "folder": ..., "files": [ { "path": ..., "bytes": ... } ] }</returns>
    public static JsonObject Write(BridgeConfig config, string baseName, Action<string> export)
    {
        string root = ResolveFolder(config);
        Directory.CreateDirectory(root);
        string staging = Path.Combine(root, ".staging-" + Compat.RandomHex(6));
        Directory.CreateDirectory(staging);
        try
        {
            export(staging);

            var produced = Directory.GetFiles(staging, "*", SearchOption.AllDirectories)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            if (produced.Count == 0) throw new BridgeException("The export finished but wrote no files.");

            string folder;
            var published = new List<string>();
            if (produced.Count == 1)
            {
                folder = root;
                string target = Unused(root, Path.GetFileNameWithoutExtension(produced[0]), Path.GetExtension(produced[0]));
                File.Move(produced[0], target);
                published.Add(target);
            }
            else
            {
                folder = Unused(root, baseName, "");
                Directory.Move(staging, folder);
                published.AddRange(produced.Select(f => folder + f.Substring(staging.Length)));
            }

            var files = published
                .Select(f => (JsonNode?)new JsonObject { ["path"] = f, ["bytes"] = new FileInfo(f).Length })
                .ToArray();
            return new JsonObject { ["folder"] = folder, ["files"] = new JsonArray(files) };
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* leftovers are harmless */ }
        }
    }

    private static string Unused(string folder, string name, string extension)
    {
        string candidate = Path.Combine(folder, name + extension);
        for (int n = 2; File.Exists(candidate) || Directory.Exists(candidate); n++)
            candidate = Path.Combine(folder, $"{name} ({n}){extension}");
        return candidate;
    }
}
