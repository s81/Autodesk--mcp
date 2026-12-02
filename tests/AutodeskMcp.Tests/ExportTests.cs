using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AutodeskMcp.Bridge;
using Xunit;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
using AutodeskMcp.Server;
#endif

namespace AutodeskMcp.Tests;

/// <summary>The export folder policy and the schedule file writers shared by the add-ins.</summary>
// Same collection as BridgeTests: some of these register fake hosts in the shared registry folder.
[Collection("bridge")]
public sealed class ExportTests : IDisposable
{
    [Fact]
    public async Task Started_work_outlives_the_busy_timeout()
    {
        var config = new BridgeConfig { MainThreadTimeoutSeconds = 1 };
        var slow = new BridgeCommand("slow", _ =>
        {
            Thread.Sleep(2500);
            return "done";
        });
        using var host = new FakeHost("revit", config, new[] { slow });

        Assert.Equal("done", (await host.Call("slow"))!.GetValue<string>());
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "amcp-export-" + Guid.NewGuid().ToString("N"));
    private BridgeConfig Config => new() { ExportFolder = _root };

    public ExportTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static string[] Paths(JsonObject result) =>
        result["files"]!.AsArray().Select(f => f!["path"]!.GetValue<string>()).ToArray();

    private JsonObject WriteOne(string text) =>
        ExportFiles.Write(Config, "plan", folder => File.WriteAllText(Path.Combine(folder, "plan.pdf"), text));

    [Fact]
    public void Single_file_lands_in_the_export_folder_and_nothing_is_overwritten()
    {
        string first = Paths(WriteOne("one"))[0];
        string second = Paths(WriteOne("two"))[0];

        Assert.Equal(Path.Combine(_root, "plan.pdf"), first);
        Assert.Equal(Path.Combine(_root, "plan (2).pdf"), second);
        Assert.Equal("one", File.ReadAllText(first));
        Assert.Equal("two", File.ReadAllText(second));
        Assert.Empty(Directory.GetDirectories(_root)); // staging removed
    }

    [Fact]
    public void Several_files_stay_together_in_a_new_folder()
    {
        JsonObject Export() => ExportFiles.Write(Config, "set", folder =>
        {
            File.WriteAllText(Path.Combine(folder, "a.dwg"), "a");
            File.WriteAllText(Path.Combine(folder, "b.dwg"), "bb");
        });

        var first = Export();
        var second = Export();

        Assert.Equal(new[] { Path.Combine(_root, "set", "a.dwg"), Path.Combine(_root, "set", "b.dwg") }, Paths(first));
        Assert.Equal(Path.Combine(_root, "set (2)"), second["folder"]!.GetValue<string>());
        Assert.All(Paths(second), p => Assert.True(File.Exists(p), p));
        Assert.Equal(2, Directory.GetDirectories(_root).Length);
    }

    [Fact]
    public void Failed_or_empty_export_leaves_nothing_behind()
    {
        Assert.Throws<InvalidOperationException>(() => ExportFiles.Write(Config, "x", folder =>
        {
            File.WriteAllText(Path.Combine(folder, "partial.ifc"), "half");
            throw new InvalidOperationException("boom");
        }));
        Assert.Throws<BridgeException>(() => ExportFiles.Write(Config, "x", _ => { }));
        Assert.Empty(Directory.GetFileSystemEntries(_root));
    }

    [Theory]
    [InlineData("..\\evil")]
    [InlineData("../evil")]
    [InlineData("C:\\Windows\\evil")]
    [InlineData("a:b")]
    [InlineData("..")]
    [InlineData("name.")]
    [InlineData("CON")]
    [InlineData("com1.csv")]
    [InlineData("what?")]
    [InlineData(".csv")]
    public void Requested_names_that_are_paths_or_invalid_are_rejected(string name) =>
        Assert.Throws<BridgeException>(() => ExportFiles.BaseName(name, "fallback", "csv"));

    [Fact]
    public void Names_are_taken_as_given_or_cleaned_from_the_title()
    {
        Assert.Equal("Door schedule", ExportFiles.BaseName("Door schedule.CSV", "x", "csv"));
        Assert.Equal("جدول الأبواب", ExportFiles.BaseName("جدول الأبواب", "x", "csv"));
        Assert.Equal("A_B_ 1_100", ExportFiles.BaseName(null, "A/B: 1?100", "pdf"));
        Assert.Equal("_NUL", ExportFiles.BaseName("  ", "NUL", "pdf"));
        Assert.Equal("export", ExportFiles.BaseName(null, "...", "pdf"));
    }

    [Fact]
    public void Export_folder_must_be_a_full_path_and_has_a_default()
    {
        Assert.Equal(ExportFiles.DefaultFolder, ExportFiles.ResolveFolder(new BridgeConfig { ExportFolder = " " }));
        Assert.Throws<BridgeException>(() => ExportFiles.ResolveFolder(new BridgeConfig { ExportFolder = "relative" }));
        Assert.Equal(_root, ExportFiles.ResolveFolder(Config));
    }

    [Fact]
    public void Export_folder_is_read_from_config_json()
    {
        var config = BridgeJson.Deserialize<BridgeConfig>("{\"exportFolder\":\"D:\\\\Out\"}")!;
        Assert.Equal("D:\\Out", config.ExportFolder);
    }

    [Fact]
    public void Csv_quotes_fields_and_defuses_formulas()
    {
        string path = Path.Combine(_root, "t.csv");
        TableWriter.WriteCsv(path, new[]
        {
            new[] { "Mark", "Comment" },
            new[] { "a,b", "say \"hi\"" },
            new[] { "line1\nline2", "=1+1" },
            new[] { "-5 mm", "+cmd|' /C calc'!A0" },
            new[] { "مرحبا", "" },
        });

        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Equal(
            "Mark,Comment\r\n\"a,b\",\"say \"\"hi\"\"\"\r\n\"line1\nline2\",'=1+1\r\n-5 mm,'+cmd|' /C calc'!A0\r\nمرحبا,\r\n",
            Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    [Fact]
    public void Xlsx_is_a_readable_package_with_numbers_and_text()
    {
        string path = Path.Combine(_root, "t.xlsx");
        var wide = Enumerable.Range(0, 28).Select(i => "c" + i).ToArray();
        TableWriter.WriteXlsx(path, "Doors: [all]/<1> with a very long schedule name", new[]
        {
            new[] { "12.5", "007", "=1+1", "<a & b>\u0001", "-3", "1\n" },
            wide,
        });

        using var zip = new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read);
        XDocument Part(string name)
        {
            using var stream = zip.GetEntry(name)!.Open();
            return XDocument.Load(stream); // throws on malformed XML
        }
        foreach (var entry in zip.Entries) Part(entry.FullName);

        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        string sheetName = Part("xl/workbook.xml").Descendants(ns + "sheet").Single().Attribute("name")!.Value;
        Assert.Equal("Doors_ _all__<1> with a very lo", sheetName);

        var sheet = Part("xl/worksheets/sheet1.xml");
        var cells = sheet.Descendants(ns + "c").ToDictionary(c => c.Attribute("r")!.Value);
        Assert.Equal("12.5", cells["A1"].Element(ns + "v")!.Value);
        Assert.Equal("-3", cells["E1"].Element(ns + "v")!.Value);
        foreach (var (reference, text) in new[] { ("B1", "007"), ("C1", "=1+1"), ("D1", "<a & b>"), ("F1", "1\n") })
        {
            Assert.Equal("inlineStr", cells[reference].Attribute("t")!.Value);
            Assert.Equal(text, cells[reference].Value);
        }
        Assert.Equal("c27", cells["AB2"].Value);
        Assert.Empty(sheet.Descendants(ns + "f"));
    }

#if !NETFRAMEWORK
    [Fact]
    public void Extension_export_folder_setting_is_ignored_when_empty_or_unsubstituted()
    {
        Assert.Null(AddinSetup.ParseFolder(null));
        Assert.Null(AddinSetup.ParseFolder(""));
        Assert.Null(AddinSetup.ParseFolder("${user_config.export_folder}"));
        Assert.Equal("D:\\Out", AddinSetup.ParseFolder(" D:\\Out "));
    }

    [Fact]
    public async Task Exports_run_when_modifications_are_disabled()
    {
        var config = new BridgeConfig { AllowModifications = false, ExportFolder = _root };
        var export = new BridgeCommand("export_test", _ =>
            ExportFiles.Write(config, "r", folder => File.WriteAllText(Path.Combine(folder, "r.csv"), "x")));
        using var host = new FakeHost("revit", config, new[] { export });

        var result = (await host.Call("export_test"))!.AsObject();

        Assert.True(File.Exists(Paths(result)[0]));
    }
#endif
}
