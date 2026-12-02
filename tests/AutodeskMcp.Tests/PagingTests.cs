using System;
using System.Linq;
#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using AutodeskMcp.Server;
using ModelContextProtocol;
#endif
using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

public sealed class PagingTests
{
    private static JsonObject Page(int count, int? limit = null, int offset = 0)
    {
        var p = new JsonObject { ["offset"] = offset };
        if (limit is int l) p["limit"] = l;
        var page = Paging.Page(Wire(p), "items", Enumerable.Range(0, count).ToList(), i => (JsonNode?)JsonValue.Create(i), 10);
        return Wire(page);
    }

    /// <summary>As it arrives over the pipe.</summary>
    private static JsonObject Wire(JsonObject o) =>
        BridgeJson.Deserialize<BridgeRequest>(BridgeJson.Serialize(new BridgeRequest { Params = o }))!.Params!;

    [Fact]
    public void Pages_say_where_the_next_one_starts_and_when_there_is_none()
    {
        var first = Page(25);
        Assert.Equal(25, Params.ReqLong(first, "total"));
        Assert.Equal(10, Params.ReqLong(first, "returned"));
        Assert.Equal(10, Params.ReqLong(first, "nextOffset"));
        var last = Page(25, offset: 20);
        Assert.Equal(5, Params.ReqLong(last, "returned"));
        Assert.Contains("\"nextOffset\":null", last.ToJsonString());
        Assert.Contains("\"nextOffset\":null", Page(25, offset: 99).ToJsonString());
        Assert.Equal(3, Params.ReqLong(Page(25, limit: 3), "nextOffset"));
    }
}

#if !NETFRAMEWORK
/// <summary>The server's reply size cap.</summary>
public sealed class ResponseShaperTests
{
    private static JsonArray Items(int count) =>
        new(Enumerable.Range(0, count).Select(i => (JsonNode?)new JsonObject { ["id"] = i, ["name"] = new string('x', 100) }).ToArray());

    private static JsonObject Shaped(JsonNode node, int max = 4000)
    {
        string text = ResponseShaper.Render(node, max);
        Assert.True(text.Length <= max, $"{text.Length} characters");
        return JsonNode.Parse(text)!.AsObject();
    }

    [Fact]
    public void A_small_reply_is_only_made_compact_and_keeps_non_latin_text() =>
        Assert.Equal("{\"name\":\"باب\",\"n\":1}", ResponseShaper.Render(new JsonObject { ["name"] = "باب", ["n"] = 1 }, 4000));

    [Fact]
    public void A_long_page_is_shortened_and_can_be_continued()
    {
        var page = new JsonObject { ["total"] = 500, ["offset"] = 100, ["returned"] = 200, ["nextOffset"] = 300, ["elements"] = Items(200) };
        var result = Shaped(page);
        int kept = result["elements"]!.AsArray().Count;
        Assert.InRange(kept, 1, 199);
        Assert.Equal(kept, result["returned"]!.GetValue<int>());
        Assert.Equal(100 + kept, result["nextOffset"]!.GetValue<int>());
        Assert.Equal(500, result["total"]!.GetValue<int>());
        Assert.Equal(200, result["truncated"]!["lists"]![0]!["of"]!.GetValue<int>());
    }

    [Fact]
    public void A_bare_list_and_a_write_report_are_shortened_not_failed()
    {
        Assert.NotEmpty(Shaped(Items(200))["items"]!.AsArray());
        var write = Shaped(new JsonObject { ["result"] = new JsonObject { ["createdIds"] = Items(200) }, ["warnings"] = new JsonArray("w") });
        Assert.Equal("result.createdIds", write["truncated"]!["lists"]![0]!["path"]!.GetValue<string>());
        Assert.Contains("do not repeat", write["truncated"]!["hint"]!.GetValue<string>());
        Assert.Equal("w", write["warnings"]![0]!.GetValue<string>());
    }

    [Fact]
    public void One_oversized_item_is_skipped_so_paging_still_advances()
    {
        var page = new JsonObject
        {
            ["total"] = 3, ["offset"] = 1, ["returned"] = 1, ["nextOffset"] = 2,
            ["elements"] = new JsonArray(new JsonObject { ["blob"] = new string('y', 9000) }),
        };
        var result = Shaped(page);
        Assert.Empty(result["elements"]!.AsArray());
        Assert.Equal(2, result["nextOffset"]!.GetValue<int>());
        Assert.Contains("too large", result["truncated"]!["lists"]![0]!["skipped"]!.GetValue<string>());
    }

    [Fact]
    public void Shortening_a_side_list_leaves_the_paging_fields_alone()
    {
        var page = new JsonObject { ["total"] = 2, ["offset"] = 0, ["returned"] = 2, ["nextOffset"] = null, ["folders"] = Items(200), ["files"] = new JsonArray(1, 2) };
        var result = Shaped(page);
        Assert.Equal(2, result["returned"]!.GetValue<int>());
        Assert.Null(result["nextOffset"]);
        Assert.Contains("\"nextOffset\":null", result.ToJsonString());
        Assert.Contains("\"nextOffset\":null", ResponseShaper.Render(new JsonObject { ["nextOffset"] = null }, 4000));
    }

    [Fact]
    public void Text_without_lists_is_cut_to_an_excerpt()
    {
        var result = Shaped(new JsonObject { ["output"] = new string('"', 20000) });
        Assert.StartsWith("{", result["excerpt"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(null, ResponseShaper.DefaultMaxChars)]
    [InlineData("${user_config.max_response_chars}", ResponseShaper.DefaultMaxChars)]
    [InlineData("10", 4000)]
    [InlineData("120000", 120000)]
    public void The_cap_setting_is_read(string? value, int expected) => Assert.Equal(expected, ResponseShaper.ParseMax(value));
}

[Collection("bridge")]
public sealed class ToolsetTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("${user_config.toolsets}")]
    [InlineData("all")]
    [InlineData("nonsense")]
    public void Everything_is_offered_unless_a_known_set_is_named(string? setting) =>
        Assert.Equal(ToolsetManager.Sets.Count, ToolsetManager.Parse(setting, _ => { }).Count);

    [Fact]
    public void Names_and_shortcuts_select_sets_and_unknown_ones_are_reported()
    {
        var warnings = new List<string>();
        var sets = ToolsetManager.Parse("Revit-Core, export; typo", warnings.Add);
        Assert.Equal(new[] { "autocad-export", "common", "revit-core", "revit-export" }, sets.OrderBy(s => s, StringComparer.Ordinal));
        Assert.Contains("typo", Assert.Single(warnings));
        Assert.DoesNotContain(ToolsetManager.Parse("revit", _ => { }), s => s.StartsWith("autocad", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_lean_server_offers_fewer_tools_and_can_add_more()
    {
        using var all = await Server.Start(null);
        using var lean = await Server.Start("revit-core");

        var everything = await all.Tools();
        var offered = await lean.Tools();
        // Every tool is in exactly one set, and every name in a set is a real tool.
        var listed = ToolsetManager.Sets.Values.SelectMany(t => t).ToList();
        Assert.Equal(listed.OrderBy(t => t, StringComparer.Ordinal), everything.Names.OrderBy(t => t, StringComparer.Ordinal));

        Assert.Contains("revit_list_elements", offered.Names);
        Assert.Contains("enable_toolsets", offered.Names);
        Assert.DoesNotContain("autocad_create_table", offered.Names);
        Assert.DoesNotContain("revit_tag_elements", offered.Names);
        Assert.True(lean.Capabilities["tools"]!["listChanged"]!.GetValue<bool>());

        var enabled = await lean.Call("enable_toolsets", new JsonObject { ["names"] = new JsonArray("revit-docs") });
        Assert.Contains("revit_tag_elements", enabled);
        Assert.Contains("revit_tag_elements", (await lean.Tools()).Names);
        Assert.True(lean.SawListChanged, "no tools/list_changed notification");

        var revit = await Server.Start("revit");
        using (revit)
            Console.WriteLine($"tools/list size: all {everything.Names.Count} tools {everything.Chars} chars; " +
                              $"revit {(await revit.Tools()).Chars} chars; revit-core {offered.Names.Count} tools {offered.Chars} chars");
    }

    internal sealed class Server : IDisposable
    {
        private readonly Process _process;
        private int _id;
        public JsonObject Capabilities { get; private set; } = new();
        public bool SawListChanged { get; private set; }
        private Task<string> _errors = Task.FromResult("");

        private Server(Process process) => _process = process;

        public static async Task<Server> Start(string? toolsets)
        {
            var psi = new ProcessStartInfo("dotnet", $"\"{Path.Combine(AppContext.BaseDirectory, "AutodeskMcp.Server.dll")}\"")
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            };
            psi.Environment["AUTODESK_MCP_HOME"] = TestEnvironment.Home;
            psi.Environment[ToolsetManager.SettingVar] = toolsets ?? "";
            var process = Process.Start(psi)!;
            var server = new Server(process) { _errors = process.StandardError.ReadToEndAsync() };
            var init = await server.Rpc("initialize", new JsonObject
            {
                ["protocolVersion"] = "2025-06-18",
                ["capabilities"] = new JsonObject(),
                ["clientInfo"] = new JsonObject { ["name"] = "test", ["version"] = "1" },
            });
            server.Capabilities = init["result"]!["capabilities"]!.AsObject();
            await process.StandardInput.WriteLineAsync("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
            return server;
        }

        private async Task<JsonObject> Rpc(string method, JsonObject? p = null)
        {
            int id = ++_id;
            var message = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = p ?? new JsonObject() };
            await _process.StandardInput.WriteLineAsync(message.ToJsonString());
            await _process.StandardInput.FlushAsync();
            JsonObject? reply = null;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            while (reply is null) reply = Take(await _process.StandardOutput.ReadLineAsync(timeout.Token), id);
            return reply;
        }

        private JsonObject? Take(string? line, int id)
        {
            Assert.NotNull(line);
            var node = JsonNode.Parse(line!)!.AsObject();
            if (node["method"]?.GetValue<string>() == "notifications/tools/list_changed") SawListChanged = true;
            return node["id"]?.GetValue<int>() == id ? node : null;
        }

        public async Task<(HashSet<string> Names, int Chars)> Tools()
        {
            var list = (await Rpc("tools/list"))["result"]!;
            return (list["tools"]!.AsArray().Select(t => t!["name"]!.GetValue<string>()).ToHashSet(), list.ToJsonString().Length);
        }

        /// <summary>Stops the server and returns everything it logged.</summary>
        public Task<string> StopAndReadLog()
        {
            _process.Kill(true);
            return _errors;
        }

        public async Task<JsonArray> ToolList() => (await Rpc("tools/list"))["result"]!["tools"]!.AsArray();

        public async Task<string> Call(string tool, JsonObject arguments)
        {
            var reply = await Rpc("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments });
            return reply["result"]!["content"]![0]!["text"]!.GetValue<string>();
        }

        public void Dispose()
        {
            try { _process.Kill(true); } catch (InvalidOperationException) { }
            _process.Dispose();
        }
    }
}
#endif
