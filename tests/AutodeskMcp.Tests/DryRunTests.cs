#if NETFRAMEWORK
using AutodeskMcp.Bridge.Json;
#else
using System.Text.Json.Nodes;
#endif
using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

public sealed class DryRunTests
{
    [Fact]
    public void A_dry_run_keeps_the_result_and_undoes_the_edit()
    {
        var log = new List<string>();
        var result = DryRun.Finish(new JsonObject { ["dryRun"] = true }, new JsonObject { ["modified"] = 3 },
            commit: () => log.Add("commit"), undo: () => log.Add("undo"));

        Assert.Equal(new[] { "undo" }, log);
        Assert.Equal(3, result["modified"]!.GetValue<int>());
        Assert.True(result["dryRun"]!.GetValue<bool>());
        Assert.Contains("nothing was changed", result["dryRunNote"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void Without_dry_run_the_edit_is_committed_and_the_reply_is_unchanged(bool? dryRun)
    {
        var log = new List<string>();
        var parameters = new JsonObject();
        if (dryRun is bool value) parameters["dryRun"] = value;
        var result = DryRun.Finish(parameters, new JsonObject { ["modified"] = 3 },
            commit: () => log.Add("commit"), undo: () => log.Add("undo"));

        Assert.Equal(new[] { "commit" }, log);
        Assert.Null(result["dryRun"]);
    }

    [Fact]
    public void A_dry_run_value_that_is_not_true_or_false_is_refused_instead_of_making_the_change()
    {
        var log = new List<string>();
        Assert.Throws<BridgeException>(() => DryRun.Finish(new JsonObject { ["dryRun"] = "true" }, new JsonObject(),
            commit: () => log.Add("commit"), undo: () => log.Add("undo")));
        Assert.Empty(log);
    }
}

#if !NETFRAMEWORK
[Collection("bridge")]
public sealed class DryRunGuardTests
{
    private static readonly JsonObject Delete = new() { ["handles"] = new JsonArray("2A"), ["delete"] = true, ["dryRun"] = true };

    private static async Task<(string Reply, int Calls)> Preview(string features)
    {
        int calls = 0;
        var modify = new BridgeCommand("modify_entities", _ => { calls++; return new JsonObject { ["modified"] = 1 }; }) { Modifies = true };
        using var host = new FakeHost("autocad", extra: new[] { modify }, features: features);
        using var server = await ToolsetTests.Server.Start(null);
        return (await server.Call("autocad_modify_entities", Delete.DeepClone().AsObject()), calls);
    }

    [Fact]
    public async Task An_older_add_in_that_would_ignore_dry_run_is_not_asked()
    {
        var (reply, calls) = await Preview("");
        Assert.Equal(0, calls);
        Assert.Contains("Nothing was changed", reply);
    }

    [Fact]
    public async Task An_add_in_that_supports_dry_run_is_asked()
    {
        var (reply, calls) = await Preview(DryRun.Feature);
        Assert.Equal(1, calls);
        Assert.Contains("modified", reply);
    }
}
#endif
