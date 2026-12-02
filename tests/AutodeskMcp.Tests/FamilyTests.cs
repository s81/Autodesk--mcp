using System;
using System.IO;
using System.Linq;
using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

/// <summary>Which family files may be loaded, and the copy-name heuristic of the family audit.</summary>
public sealed class FamilyTests : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "mcp-families-" + Guid.NewGuid().ToString("N"));
    private readonly string _root;
    private readonly string _other;

    public FamilyTests()
    {
        _root = Path.Combine(_base, "lib");
        _other = Path.Combine(_base, "other");
        Directory.CreateDirectory(Path.Combine(_root, "Doors"));
        Directory.CreateDirectory(_other);
        File.WriteAllText(Path.Combine(_root, "Doors", "Single.rfa"), "x");
        File.WriteAllText(Path.Combine(_root, "Doors", "Single.0001.rfa"), "x");
        File.WriteAllText(Path.Combine(_root, "Chair.rfa"), "x");
        File.WriteAllText(Path.Combine(_other, "Chair.rfa"), "x");
        File.WriteAllText(Path.Combine(_base, "Outside.rfa"), "x");
    }

    public void Dispose() => Directory.Delete(_base, true);

    private string[] Roots => new[] { _root, _other };

    [Theory]
    [InlineData("Doors/Single.rfa")]
    [InlineData("Doors\\Single.rfa")]
    public void A_name_relative_to_a_family_folder_resolves(string name) =>
        Assert.Equal(Path.Combine(_root, "Doors", "Single.rfa"), FamilyFiles.Resolve(Roots, name));

    [Theory]
    [InlineData("../Outside.rfa")]
    [InlineData("Doors/../../Outside.rfa")]
    [InlineData("Doors/.. /../Outside.rfa")]
    [InlineData("/etc/x.rfa")]
    [InlineData("\\\\server\\share\\x.rfa")]
    [InlineData("C:\\x.rfa")]
    [InlineData("C:x.rfa")]
    [InlineData("Chair.rfa:stream.rfa")]
    [InlineData("Chair.txt")]
    [InlineData("")]
    public void Paths_outside_the_folders_and_other_files_are_refused(string name)
    {
        var ex = Assert.Throws<BridgeException>(() => FamilyFiles.Resolve(Roots, name));
        Assert.Contains("is not allowed", ex.Message);
    }

    [Fact]
    public void A_name_in_two_folders_needs_the_folder()
    {
        Assert.Contains("several", Assert.Throws<BridgeException>(() => FamilyFiles.Resolve(Roots, "Chair.rfa")).Message);
        Assert.Equal(Path.Combine(_other, "Chair.rfa"), FamilyFiles.Resolve(Roots, "Chair.rfa", _other));
        Assert.Contains("not an allowed",
            Assert.Throws<BridgeException>(() => FamilyFiles.Resolve(Roots, "Outside.rfa", _base)).Message);
        Assert.Contains("not found", Assert.Throws<BridgeException>(() => FamilyFiles.Resolve(Roots, "Table.rfa")).Message);
    }

    [Fact]
    public void Configured_folders_replace_the_defaults_and_must_be_full_paths()
    {
        Assert.Equal(new[] { _root }, FamilyFiles.Folders(new BridgeConfig(), new[] { _root, "", "relative" }));
        var config = new BridgeConfig { FamilyFolders = $" {_other} ; {_other}{Path.DirectorySeparatorChar};" };
        Assert.Equal(new[] { _other }, FamilyFiles.Folders(config, new[] { _root }));
        Assert.Throws<BridgeException>(() => FamilyFiles.Folders(new BridgeConfig { FamilyFolders = "families" }, new[] { _root }));
    }

    [Fact]
    public void Config_file_setting_is_read()
    {
        var config = BridgeJson.Deserialize<BridgeConfig>("{\"familyFolders\":\"/a;/b\"}");
        Assert.Equal("/a;/b", config!.FamilyFolders);
    }

    [Fact]
    public void Listing_finds_nested_families_and_skips_backups()
    {
        var files = FamilyFiles.Find(new[] { _root, Path.Combine(_base, "missing") }, null);
        Assert.Equal(new[] { "Chair.rfa", Path.Combine("Doors", "Single.rfa") }, files.Select(f => f.File));
        Assert.Single(FamilyFiles.Find(new[] { _root }, "doors"));
    }

    [Theory]
    [InlineData("Door 2", "Door")]
    [InlineData("Door1", "Door")]
    [InlineData("Door copy 3", "Door")]
    [InlineData("Copy of Window", "Window")]
    [InlineData("Door", null)]
    [InlineData("Type 2", null)]
    [InlineData("900", null)]
    public void Copy_names_are_recognised(string name, string? original) =>
        Assert.Equal(original, FamilyFiles.CopyOf(name, new[] { "Door", name }));
}
