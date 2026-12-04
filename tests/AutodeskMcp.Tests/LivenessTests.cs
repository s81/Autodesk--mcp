using System.ComponentModel;
using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

public sealed class LivenessTests
{
    private const long Started = 638_000_000_000_000_000;

    [Fact]
    public void A_registration_is_dropped_only_when_its_process_is_clearly_gone()
    {
        Assert.True(InstanceRegistry.Liveness(Started, () => Started));
        Assert.True(InstanceRegistry.Liveness(0, () => 0));
        Assert.False(InstanceRegistry.Liveness(Started, () => null));
        Assert.False(InstanceRegistry.Liveness(Started, () => Started + TimeSpan.TicksPerMinute));
        Assert.False(InstanceRegistry.Liveness(Started, () => throw new ArgumentException("no such process")));
        Assert.False(InstanceRegistry.Liveness(Started, () => throw new InvalidOperationException("exited")));
        Assert.Null(InstanceRegistry.Liveness(Started, () => throw new Win32Exception(5)));
    }
}
