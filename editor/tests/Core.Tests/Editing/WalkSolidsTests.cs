using System.Numerics;
using TerrainEditor.Editing;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// What stops a walker, found by place (WalkSolids): the highest surface under a point, and the triangles that come into a
/// box, wherever the squares they are sorted into lie.
/// </summary>
public class WalkSolidsTests
{
    [Fact]
    public void TheHighestSurfaceUnderAPointIsFound()
    {
        var solids = new WalkSolids([.. SolidBoxes.Floor(-10, -10, 10, 10), .. SolidBoxes.Floor(2, 2, 4, 4, top: 3)]);
        Assert.Equal(24, solids.Count);
        Assert.Equal(0f, solids.Under(new Vector3(-5, 1, -5)));
        // Over the upper floor, and between the two.
        Assert.Equal(3f, solids.Under(new Vector3(3, 5, 3)));
        Assert.Equal(0f, solids.Under(new Vector3(3, 1, 3)));
        // Beside everything, and under everything.
        Assert.Null(solids.Under(new Vector3(50, 5, 50)));
        Assert.Null(solids.Under(new Vector3(0, -3, 0)));
    }

    [Fact]
    public void ASlopeIsAsHighAsItIsUnderThePoint()
    {
        // From 0 at x 0 to 4 at x 8.
        var solids = new WalkSolids([new(0, 0, 0), new(8, 4, 0), new(8, 4, 8)]);
        Assert.Equal(3f, solids.Under(new Vector3(6, 10, 2))!.Value, 3);
        // In the same square, beside the triangle.
        Assert.Null(solids.Under(new Vector3(2, 10, 3)));
    }

    [Fact]
    public void OnlyTheTrianglesThatComeIntoABoxAreGiven()
    {
        Vector3[] near = [new(1, 0, 1), new(2, 0, 1), new(1, 0, 2)], over = [new(1, 9, 1), new(2, 9, 1), new(1, 9, 2)], far = [new(-31, 0, -31), new(-30, 0, -31), new(-31, 0, -30)];
        var solids = new WalkSolids([.. near, .. over, .. far]);
        Assert.Equal((near[0], near[1], near[2]), Assert.Single(solids.In(new Vector3(0, -1, 0), new Vector3(1.5f, 1, 1.5f)).Distinct()));
        Assert.Equal((far[0], far[1], far[2]), Assert.Single(solids.In(new Vector3(-31, -1, -31), new Vector3(-30.5f, 1, -30.5f)).Distinct()));
        Assert.Empty(solids.In(new Vector3(100, -1, 100), new Vector3(101, 1, 101)));
    }
}
