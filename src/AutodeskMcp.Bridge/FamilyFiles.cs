using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AutodeskMcp.Bridge;

/// <summary>
/// Which family files may be loaded. The caller names a .rfa relative to one of the allowed folders
/// (<see cref="BridgeConfig.FamilyFolders"/>), never an absolute path.
/// </summary>
public static class FamilyFiles
{
    private const string Extension = ".rfa";
    private static readonly char[] Forbidden = { '<', '>', ':', '"', '|', '?', '*' };

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "AutodeskMcp Families");

    /// <summary>The configured folders; if none are configured, <paramref name="defaults"/>.</summary>
    public static IReadOnlyList<string> Folders(BridgeConfig config, IEnumerable<string> defaults)
    {
        var configured = (config.FamilyFolders ?? "").Split(';')
            .Select(f => Environment.ExpandEnvironmentVariables(f.Trim()))
            .Where(f => f.Length > 0).ToList();
        foreach (string folder in configured)
            if (!ExportFiles.IsFullPath(folder))
                throw new BridgeException($"familyFolders in {BridgeConfig.FilePath} must hold full paths, not '{folder}'.");

        return (configured.Count > 0 ? configured : defaults.Where(f => !string.IsNullOrWhiteSpace(f) && ExportFiles.IsFullPath(f)))
            .Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The full path of an existing family file named relative to an allowed folder.</summary>
    /// <param name="folder">Which allowed folder; needed only when the same name exists in several.</param>
    public static string Resolve(IReadOnlyList<string> folders, string file, string? folder = null)
    {
        string[] parts = (file ?? "").Trim().Split('/', '\\');
        bool invalid = parts.Any(p =>
            p.TrimEnd(' ', '.').Length == 0 || // empty (rooted or doubled separator), "." and ".."
            p.IndexOfAny(Forbidden) >= 0 || p.Any(c => c < 32));
        if (invalid || !parts[parts.Length - 1].EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            throw new BridgeException(
                $"'{file}' is not allowed. Pass a .rfa file name relative to a family folder (see revit_list_family_files), without '..' or drive letters.");

        IEnumerable<string> roots = folders;
        if (!string.IsNullOrWhiteSpace(folder))
        {
            string wanted = folder!.Trim().TrimEnd('/', '\\');
            roots = folders.Where(f => string.Equals(f.TrimEnd('/', '\\'), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (!roots.Any()) throw new BridgeException($"'{folder}' is not an allowed family folder. Allowed: {Describe(folders)}");
        }

        var found = new List<string>();
        foreach (string root in roots)
        {
            string full = Path.GetFullPath(parts.Aggregate(root, Path.Combine));
            if (!full.StartsWith(WithSeparator(Path.GetFullPath(root)), StringComparison.OrdinalIgnoreCase))
                throw new BridgeException($"'{file}' leaves the family folder.");
            if (File.Exists(full)) found.Add(full);
        }

        if (found.Count == 1) return found[0];
        throw new BridgeException(found.Count == 0
            ? $"'{file}' was not found in: {Describe(roots.ToList())}"
            : $"'{file}' exists in several family folders; pass 'folder' as well: {string.Join("; ", found)}");
    }

    public sealed class Entry
    {
        public string Folder = "";
        public string File = "";
        public long Bytes;
        public DateTime Modified;
    }

    /// <summary>All family files under the folders. Unreadable folders, links and Revit backups are skipped.</summary>
    public static List<Entry> Find(IReadOnlyList<string> folders, string? nameContains)
    {
        var result = new List<Entry>();
        foreach (string root in folders)
        {
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                try
                {
                    foreach (string sub in Directory.GetDirectories(directory))
                        if ((System.IO.File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) pending.Push(sub);

                    foreach (string path in Directory.GetFiles(directory))
                    {
                        if (!path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || IsBackup(path)) continue;
                        string relative = path.Substring(WithSeparator(root).Length);
                        if (!string.IsNullOrEmpty(nameContains) && !Compat.ContainsIgnoreCase(relative, nameContains!)) continue;
                        var info = new FileInfo(path);
                        result.Add(new Entry { Folder = root, File = relative, Bytes = info.Length, Modified = info.LastWriteTime });
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* skip this folder */ }
            }
        }
        return result.OrderBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.File, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The name <paramref name="name"/> looks like a copy of, among its siblings: "Door 2" or "Door1" next to
    /// "Door", or "Door copy". Null when it does not look like a copy.
    /// </summary>
    public static string? CopyOf(string name, ICollection<string> siblings)
    {
        if (name.StartsWith("Copy of ", StringComparison.OrdinalIgnoreCase)) return name.Substring(8);
        string stem = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd(' ', '_', '-');
        if (stem.EndsWith(" copy", StringComparison.OrdinalIgnoreCase)) return stem.Substring(0, stem.Length - 5);
        return stem.Length > 0 && stem.Length < name.Length && siblings.Contains(stem) ? stem : null;
    }

    // Revit backups are named like "Door.0001.rfa".
    private static bool IsBackup(string path)
    {
        string suffix = Path.GetExtension(Path.GetFileNameWithoutExtension(path));
        return suffix.Length == 5 && suffix.Skip(1).All(char.IsDigit);
    }

    private static string Normalize(string folder)
    {
        string full = Path.GetFullPath(folder);
        string trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 0 || trimmed.EndsWith(":", StringComparison.Ordinal) ? full : trimmed;
    }

    private static string WithSeparator(string path) =>
        path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ? path : path + Path.DirectorySeparatorChar;

    private static string Describe(IReadOnlyList<string> folders) =>
        folders.Count > 0 ? string.Join("; ", folders) : "(no family folders)";
}
