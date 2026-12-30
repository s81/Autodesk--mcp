using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using AutodeskMcp.Bridge;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;

namespace AutodeskMcp.Server;

/// <summary>Resolves the target host instance and forwards a call to its add-in.</summary>
public sealed class HostGateway(ILogger<HostGateway> logger)
{
    public const string Revit = "revit";
    public const string AutoCAD = "autocad";

    /// <summary>Upper bound for one round trip. The add-in itself cancels main-thread work after its own timeout.</summary>
    public static TimeSpan CallTimeout { get; set; } = CallTimeoutFor(BridgeConfig.Load().MainThreadTimeoutSeconds);

    // Longer than the busy wait by enough for the work itself, or an applied change is reported as unanswered.
    internal static TimeSpan CallTimeoutFor(int busySeconds) =>
        TimeSpan.FromSeconds(Math.Max(300, Math.Min(busySeconds, 86_400) + 180));

    /// <summary>
    /// For exports and batch creation, which can run far longer than ordinary calls. Giving up would lose the
    /// result, or report a failure for a change that was applied (and invite a duplicate retry).
    /// </summary>
    public static TimeSpan LongTimeout => CallTimeout > TimeSpan.FromMinutes(30) ? CallTimeout : TimeSpan.FromMinutes(30);

    public InstanceInfo Resolve(string product, string? instanceId)
    {
        try { return InstanceRegistry.Resolve(product, instanceId); }
        catch (BridgeException ex) { throw new McpException(ex.Message); }
    }

    public async Task<JsonNode?> CallNodeAsync(InstanceInfo instance, string method, JsonObject? parameters, CancellationToken ct,
        TimeSpan? timeout = null)
    {
        try
        {
            logger.LogInformation("{Product} {Instance} <- {Method}", instance.Product, instance.InstanceId, method);
            return await BridgeClient.CallAsync(instance, method, parameters, timeout ?? CallTimeout, ct);
        }
        catch (BridgeException ex)
        {
            // McpException messages are returned to the model as a tool error; others are masked by the SDK.
            throw new McpException(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException($"Pipe error talking to {instance.Product} ({instance.InstanceId}): {ex.Message}");
        }
    }

    public async Task<string> CallAsync(string product, string? instanceId, string method, object? parameters, CancellationToken ct,
        TimeSpan? timeout = null)
    {
        var instance = Resolve(product, instanceId);
        JsonObject? p = parameters switch
        {
            null => null,
            JsonObject o => o,
            _ => JsonSerializer.SerializeToNode(parameters, BridgeJson.Options) as JsonObject,
        };
        if (product == AutoCAD && DryRun.Requested(p) && !DryRun.SupportedBy(instance))
            throw new McpException("The AutoCAD add-in in this session is too old for previews and would make the change. " +
                                   "Nothing was changed. Update the add-in and restart AutoCAD, or ask the user to approve the edit without a preview.");
        var result = await CallNodeAsync(instance, method, p, ct, timeout);
        return ResponseShaper.Render(result);
    }
}

