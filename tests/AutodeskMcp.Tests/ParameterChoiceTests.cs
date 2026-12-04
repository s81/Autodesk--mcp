using AutodeskMcp.Bridge;
using Xunit;

namespace AutodeskMcp.Tests;

public sealed class ParameterChoiceTests
{
    [Theory]
    [InlineData(new[] { false }, 0)]
    [InlineData(new[] { true }, 0)]
    [InlineData(new[] { true, false }, 1)]
    [InlineData(new[] { true, true }, 0)]
    [InlineData(new[] { false, true, false }, -1)]
    public void Only_an_unambiguous_parameter_is_picked(bool[] readOnly, int expected) =>
        Assert.Equal(expected, ParameterChoice.Pick(readOnly));
}
