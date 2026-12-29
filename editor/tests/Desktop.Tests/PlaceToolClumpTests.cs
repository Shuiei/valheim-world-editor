using System.Numerics;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// Clumping: with none set all the objects are kept everywhere, with some set fewer in places and all in others.
/// </summary>
public class PlaceToolClumpTests
{
    [Fact]
    public void WithNoClumpingAllAreKept()
    {
        var (tool, s) = SharedPlaceTool.Tool();
        tool.Clump = 0;
        Assert.Equal(1, tool.ClumpShare(s.Scene, Vector2.Zero));
        Assert.Equal(1, tool.ClumpShare(s.Scene, new Vector2(70, 20)));
    }

    [Fact]
    public void ClumpingLeavesClearingsBetweenGroves()
    {
        var (tool, s) = SharedPlaceTool.Tool();
        tool.Clump = 60;
        tool.Patch = 5;
        var shares = Enumerable.Range(0, 128 * 128).Select(i => tool.ClumpShare(s.Scene, new Vector2(i % 128, i / 128))).ToList();
        Assert.All(shares, k => Assert.InRange(k, 0, 1));
        Assert.True(shares.Max() > 0.9f && shares.Min() < 0.1f, $"{shares.Min()} to {shares.Max()}");
    }
}
